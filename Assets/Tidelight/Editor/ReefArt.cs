using UnityEditor;
using UnityEngine;
using System.IO;
using static UnityEngine.Mathf;

namespace Tidelight.Editor
{
    public static class ReefArt
    {
        const string Folder="Assets/Tidelight/Reef/Art";
        static readonly string[] AdultColors={"DB8072","A58CC0","DDA65E","61B6A2"};
        const int Size=128;
        static readonly string[] Colors={"FF807E","AF79EB","FFC54D","3FD6B8","786C5B"};
        static readonly string[] Names={"Pink","Purple","Yellow","Teal","Rock"};

        [MenuItem("Tidelight/Create missing reef assets")]
        public static void Bind()=>Bake(false);

        [MenuItem("Tidelight/Rebuild coral icons")]
        public static void Rebuild(){Bake(true);BakeStacks();}

        static void Bake(bool replace)
        {
            var game=Object.FindFirstObjectByType<IslandPlay>();
            if(!game||game.gameObject.scene.path!="Assets/Tidelight/MoonIsland.unity"||Application.isPlaying)return;
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Tidelight/Reef","Art");
            var shader=Shader.Find("Tidelight/LivingReef");
            var materials=new Material[Names.Length];
            for(int i=0;i<materials.Length;i++)
            {
                string path=Folder+"/"+Names[i]+".mat";
                if(!(materials[i]=AssetDatabase.LoadAssetAtPath<Material>(path)))
                {
                    ColorUtility.TryParseHtmlString("#"+Colors[i],out var tint);
                    materials[i]=new Material(shader);
                    materials[i].SetColor("_Pigment",tint);
                    AssetDatabase.CreateAsset(materials[i],path);
                }
            }
            var icons=new Sprite[48+ReefStack.Forms];
            for(int i=0;i<icons.Length;i++)
            {
                string name=i<48?(i<24?"Fragment":"Young")+(i%24/4)+"-"+Names[i%4]:"Reef-"+(Form)(i-48);
                string path=Folder+"/"+name+".png";
                if(replace&&File.Exists(path))
                {
                    File.WriteAllBytes(path,Render(game.reefMeshes,i));
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                }
                else if(!File.Exists(path))
                {
                    File.WriteAllBytes(path,Render(game.reefMeshes,i));
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType=TextureImporterType.Sprite;
                    importer.spriteImportMode=SpriteImportMode.Single;
                    importer.alphaIsTransparency=true;
                    importer.mipmapEnabled=false;
                    importer.textureCompression=TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                icons[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if(!icons[i])throw new System.InvalidOperationException(path);
            }
            Undo.RecordObject(game,"Bind coral art");
            game.reefMaterials=materials;
            game.coralIcons=icons;
            EditorUtility.SetDirty(game);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tidelight/Bake reef stack sprites")]
        public static void BakeStacks()
        {
            const string path="Assets/Tidelight/Reef/Resources/Tidelight/ReefStacks.png";
            var atlas=new Texture2D(Size*ReefStack.Forms,Size*15,TextureFormat.RGBA32,false);
            var tile=new Texture2D(Size,Size,TextureFormat.RGBA32,false);
            try
            {
                for(int mask=1;mask<=15;mask++)
                for(int f=0;f<ReefStack.Forms;f++)
                {
                    tile.LoadImage(Render(null,48+f,mask));
                    atlas.SetPixels32(f*Size,(mask-1)*Size,Size,Size,tile.GetPixels32());
                }
                File.WriteAllBytes(path,atlas.EncodeToPNG());
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.alphaIsTransparency=true;
                importer.mipmapEnabled=false;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.npotScale=TextureImporterNPOTScale.None;
            importer.maxTextureSize=2048;
                importer.SaveAndReimport();
            }
            finally{Object.DestroyImmediate(tile);Object.DestroyImmediate(atlas);}
        }

        // Orthographic, depth-tested sprite bake. Downsample with alpha coverage.
        static byte[] Render(Mesh[] meshes,int index,int mask=0)
        {
            const int N=Size*2;
            var canvas=new Color[N*N];
            var depth=new float[N*N];
            System.Array.Fill(depth,float.PositiveInfinity);
            var view=Quaternion.Euler(-18,12,0);
            var frame=new Bounds();
            ColonyPalette palette=default;
            var mazeTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Labyrinth.asset");
            void Stamp(int kind,int dye,int x,int y,int w,int h,Matrix4x4? local=null,Mesh adult=null)
            {
                var mesh=adult?adult:meshes[kind];
                var v=mesh.vertices;
                var n=mesh.normals;
                var triangles=mesh.triangles;
                var pigment=mesh.colors32;
                var relief=adult&&kind==(int)AdultShape.Maze&&mazeTexture?mesh.uv:null;
                var shade=new Color[v.Length];
                var rot=Quaternion.Euler(kind is 3 or 10?-41:kind is 1 or 8?-19:-9,6,kind>=7?-24:0);
                var model=local??Matrix4x4.Rotate(rot);
                var ramp=new Color[4];
                if(adult)for(int k=0;k<4;k++)ramp[k]=((Color)palette.Pigment(k)).gamma;
                var normalMatrix=model.inverse.transpose;
                var box=new Bounds(model.MultiplyPoint3x4(v[0]),Vector3.zero);
                for(int j=0;j<v.Length;j++){v[j]=model.MultiplyPoint3x4(v[j]);box.Encapsulate(v[j]);}
                if(local.HasValue)box=frame;
                float scale=2*Min(w/box.size.x,h/box.size.y);
                ColorUtility.TryParseHtmlString("#"+(adult?AdultColors:Colors)[dye],out var tint);
                Vector3 light=new Vector3(-.48f,.75f,-.56f).normalized;
                for(int j=0;j<v.Length;j++)
                {
                    float top=InverseLerp(box.min.y,box.max.y,v[j].y);
                    float edge=pigment[j].r/255f;
                    float diffuse=Clamp01(Vector3.Dot(normalMatrix.MultiplyVector(n[j]).normalized,light));
                    float value=.52f+.28f*top+.34f*diffuse;
                    if(kind is 2 or 9)value*=.64f+.48f*edge;
                    if(adult)
                    {
                        int site=Max(0,pigment[j].a-ColonyPalette.FirstSite);
                        int slot=site%Max(1,palette.count);
                        tint=Color.Lerp(ramp[slot],new Color(.66f,.53f,.40f),slot==0?.08f:.24f);
                        tint=Color.Lerp(tint,new Color(.46f,.335f,.26f),.24f*(1-pigment[j].b/255f));
                        value*=.48f+.54f*(pigment[j].g/255f);
                        if(relief!=null&&relief.Length==v.Length&&pigment[j].a>=ColonyPalette.FirstSite)
                            value*=1.24f-.55f*mazeTexture.GetPixelBilinear(relief[j].x,relief[j].y).r;
                    }
                    if(adult&&pigment[j].a<220)
                    {
                        tint=Color.Lerp(new Color(.39f,.27f,.28f),tint,pigment[j].a/255f);
                        edge*=.36f;
                    }
                    var c=Color.Lerp(tint*value,new Color(1,.95f,.80f),edge*.51f);
                    c.a=1;
                    shade[j]=c;
                    v[j]=(v[j]-box.center)*scale+new Vector3(2*x,2*y,0);
                }
                for(int j=0;j<triangles.Length;j+=3)
                {
                    int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
                    var o=v[a];var u=v[b]-o;var d=v[c]-o;
                    float det=u.x*d.y-u.y*d.x;
                    if(Abs(det)<.0001f)continue;
                    int x0=Max(0,FloorToInt(Min(o.x,Min(v[b].x,v[c].x))));
                    int y0=Max(0,FloorToInt(Min(o.y,Min(v[b].y,v[c].y))));
                    int x1=Min(N,CeilToInt(Max(o.x,Max(v[b].x,v[c].x))));
                    int y1=Min(N,CeilToInt(Max(o.y,Max(v[b].y,v[c].y))));
                    for(int py=y0;py<y1;py++)
                    for(int px=x0;px<x1;px++)
                    {
                        float dx=px+.5f-o.x,dy=py+.5f-o.y;
                        float s=(dx*d.y-dy*d.x)/det,t=(dy*u.x-dx*u.y)/det;
                        if(s<0||t<0||s+t>1)continue;
                        int k=py*N+px;
                        float z=o.z+u.z*s+d.z*t;
                        if(z>=depth[k])continue;
                        depth[k]=z;
                        canvas[k]=shade[a]*(1-s-t)+shade[b]*s+shade[c]*t;
                    }
                }
            }
            if(index<48)
            {
                int species=index%24/4;
                if(index<24)Stamp(7+species,index%4,64,64,88,89);
                else Stamp(species,index%4,64,64,116,111);
            }
            else
            {
                int form=index-48;
                var reef=new Reef{form=(Form)form,seed=26};
                int primary=form switch{1 or 9 or 12=>0,2 or 5 or 11=>2,3 or 4 or 8=>3,_=>1};
                foreach(int species in new[]{0,1,3,4})
                {
                    int color=form is 0 or 13?species%4:form>=7&&reef.stock.Count%2==1?(primary+1)%4:primary;
                    reef.stock.Add(species*4+color);
                }
                if(mask!=0)
                {
                    reef.stock.Clear();
                    for(int dye=0;dye<4;dye++)if((mask&(1<<dye))!=0)reef.stock.Add(dye);
                }
                var part=ColonyLayout.Compose(reef);
                palette=new ColonyPalette(reef);
                var model=Matrix4x4.Rotate(view)*Matrix4x4.TRS(Vector3.zero,part.rotation,part.size);
                frame=new Bounds(Vector3.zero,Vector3.zero);
                foreach(var v in part.Surface.vertices)frame.Encapsulate(model.MultiplyPoint3x4(v));
                Stamp((int)part.mesh,palette.Dye(0),64,64,119,115,model,part.Surface);
            }
            var pixels=new Color32[Size*Size];
            for(int y=0;y<Size;y++)
            for(int x=0;x<Size;x++)
            {
                int k=2*(y*N+x);
                var sum=canvas[k]+canvas[k+1]+canvas[k+N]+canvas[k+N+1];
                if(sum.a==0)continue;
                var c=sum/sum.a;
                c.a=sum.a*.25f;
                pixels[y*Size+x]=c;
            }
            var texture=new Texture2D(Size,Size,TextureFormat.RGBA32,false);
            texture.SetPixels32(pixels);
            var bytes=texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }
    }
}
