using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace PearlTide.Editor
{
    // Offline mesh authoring for the resort hero and its curved skinning chains.
    public sealed class IslanderArt
    {
        const string Folder="Assets/PearlTide/Art/Islander";
        const string Source="Assets/PearlTide/Resort/casual_Female_K.prefab";
        const string Session="Assets/PearlTide/Resort/Resources/PearlResort/ShoreSession.prefab";
        const float Tau=PI*2;
        const string Skin="FFD29E", Cream="FFEFCA", Teal="226664", Hair="854328", Jeans="395368";
        readonly List<Vector3> vertices=new();
        readonly List<int> triangles=new();
        readonly List<Vector2> uv=new();
        readonly List<BoneWeight> weights=new();
        readonly Dictionary<string,int> swatches=new();
        Transform[] bones;
        int bone;
        Quaternion tilt=Quaternion.identity;
        Vector3 pivot;
        static Color Paint(string code)
        {
            ColorUtility.TryParseHtmlString("#"+code,out var c);
            return c;
        }

        Vector2 Ink(string color)
        {
            if(!swatches.TryGetValue(color,out int i))swatches.Add(color,i=swatches.Count);
            return new Vector2((i%32+.5f)/32f,(32+i/32+.5f)/64f);
        }

        // The lower square of the atlas holds a repeating, two-colour hibiscus print.
        Texture2D Print()
        {
            var tex=new Texture2D(512,1024,TextureFormat.RGBA32,true);
            var pixels=Enumerable.Repeat(Paint("85C6B6"),512*1024).ToArray();
            foreach(var p in swatches)
                for(int y=0;y<16;y++)for(int x=0;x<16;x++)
                    pixels[(512+16*(p.Value/32)+y)*512+16*(p.Value%32)+x]=Paint(p.Key);
            void Mark(float x,float y,float w,float h,float a,string color,float taper=0)
            {
                int r=CeilToInt(Max(w,h))+1;
                var c=Paint(color);
                float cs=Cos(a),sn=Sin(a);
                for(int i=-r;i<=r;i++)for(int j=-r;j<=r;j++)
                {
                    float u=(cs*i+sn*j)/w,v=(cs*j-sn*i)/h;
                    if(u*u+v*v+taper*Abs(u*v)>1)continue;
                    pixels[((RoundToInt(y)+j)&511)*512+((RoundToInt(x)+i)&511)]=c;
                }
            }
            for(int row=0;row<4;row++)for(int col=0;col<4;col++)
            {
                float x=col*128+36+row%2*64,y=row*128+57+12*Sin(col*5+row);
                float a=col*5.3f+row*2.2f;
                for(int k=0;k<5;k++)
                {
                    float t=k*Tau/5+a;
                    Mark(x+Cos(t)*19,y+Sin(t)*19,22,14,t,(row+col)%3==0?"FF9462":"FFF5CC");
                    Mark(x+Cos(t)*10,y+Sin(t)*10,12,3,t,"FFC45E");
                }
                Mark(x,y,8,8,0,"A75128");
                for(int k=-1;k<=1;k++)
                {
                    float t=k*.85f+a;
                    Mark(x+63+Cos(t)*18,y+46+Sin(t)*18,23,10,t,k==0?"2F8E79":"195F5B",1.4f);
                    Mark(x+63+Cos(t)*14,y+46+Sin(t)*14,18,1.5f,t,"9BD291");
                }
                Mark(x+61,y-20,5,5,0,"FFF0A7");
            }
            // Flat face print, packed above the cloth and palette. No eye geometry.
            var skin=Paint(Skin);
            var eye=Paint("211A18");
            for(int y=576;y<1024;y++)for(int x=0;x<512;x++)
            {
                float u=(Abs(x+.5f-256)-70f)/26f;
                float v=(y+.5f-786)/47f;
                pixels[y*512+x]=Color.Lerp(eye,skin,SmoothStep(0,1,InverseLerp(.96f,1.04f,u*u+v*v)));
            }
            tex.SetPixels(pixels);tex.Apply();
            return tex;
        }

        void Vertex(Vector3 v,Vector2 paint)
        {
            vertices.Add(pivot+tilt*(v-pivot)); uv.Add(paint);
            weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
        }
        // Split only the palette boundaries so adjacent bands cannot sample unrelated swatches.
        readonly Dictionary<(int,Vector2),int> splits=new();
        int WithInk(int i,Vector2 c)
        {
            if(uv[i]==c)return i;
            if(splits.TryGetValue((i,c),out int j))return j;
            j=vertices.Count;
            vertices.Add(vertices[i]);weights.Add(weights[i]);uv.Add(c);
            splits.Add((i,c),j);
            return j;
        }
        void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
        void Lathe(int n,int rows,Func<int,float,Vector3> at,Func<int,float,Vector2> color,bool seam=false)
        {
            int stride=seam?n+1:n;
            for(int i=0;i<rows;i++)
            {
                int start=vertices.Count;
                for(int k=0;k<stride;k++)
                {
                    float t=(float)k/n;
                    Vertex(at(i,t*Tau),color(i,t));
                    if(i==0||k==n)continue;
                    int a=start+k,b=start+(k+1)%stride;
                    Tri(a-stride,b-stride,a); Tri(b-stride,b,a);
                }
            }
            if(seam)for(int i=0;i<rows;i++)seams.Add((vertices.Count-stride*(i+1),n));
        }
        readonly List<(int start,int count)> seams=new();
        static Vector3 Ring(float a,float x,float z)=>new Vector3(Sin(a)*x,0,Cos(a)*z);
        void Oval(Vector3 center,float w,float h,float d,string color,int n=16,int rows=10,float roll=0)
        {
            var rot=Quaternion.Euler(0,0,roll);
            Lathe(n,rows+1,(i,a)=>{
                float p=PI*(i/(float)rows-.5f);
                return center+rot*(Ring(a,w,d)*Cos(p)+Vector3.up*(h*Sin(p)));
            },(i,t)=>Ink(color));
        }
        void Profile(Vector3 origin,int n,params (float y,float x,float z,string paint)[] bands)
        {
            Lathe(n,bands.Length,(i,a)=>origin+Vector3.up*bands[i].y+Ring(a,bands[i].x,bands[i].z),
                (i,t)=>Ink(bands[i].paint));
        }
        // Cross sections perpendicular to a limb or tapered hair lock.
        void Tube(Vector3 p,Vector3 q,int n,params (float u,float r,string paint)[] rings)
        {
            var rot=Quaternion.FromToRotation(Vector3.up,q-p);
            Lathe(n,rings.Length,(i,a)=>Vector3.LerpUnclamped(p,q,rings[i].u)+rot*Ring(a,rings[i].r,rings[i].r),
                (i,t)=>Ink(rings[i].paint));
        }
        void Patch(string color,params Vector3[] points)
        {
            int b=vertices.Count;
            foreach(var p in points)Vertex(p,Ink(color));
            for(int k=2;k<points.Length;k++)
            {
                if(Vector3.Cross(points[k-1]-points[0],points[k]-points[0]).z>0)Tri(b,b+k-1,b+k);else Tri(b,b+k,b+k-1);
            }
        }
        Vector3 Joint(int id)=>bones[id].localToWorldMatrix.GetColumn(3);
        // Each circular section has one driver, avoiding the pinching that comes
        // from interpolating the two rigid bones at an elbow or knee.
        void Limb(int joint,int sides,params (float t,float radius,string color)[] bands)
        {
            // The two cuff edges coincide on the bare wrist. Keep its normals smooth.
            bands=bands.Distinct().ToArray();
            var parent=new GameObject((joint<3?"Leg ":"Arm ")+(joint%2==1?"L":"R")).transform;
            parent.SetParent(bones[0].GetComponentInParent<Animator>().transform,false);
            var ts=bands.Select(row=>row.t).Where(t=>t<=1).Distinct().OrderBy(t=>t).ToArray();
            var rings=ts.Select((t,i)=>{
                var tr=new GameObject("Ring "+i).transform;
                tr.SetParent(parent,false);
                return tr;
            }).ToArray();
            parent.gameObject.AddComponent<PearlTide.Presentation.RubberLimb>()
                .Bind(bones[joint],bones[joint+2],bones[joint+4],rings,ts);
            int offset=bones.Length;
            bones=bones.Concat(rings).ToArray();
            var indices=bands.Select(row=>row.t>1?joint+4:offset+Array.IndexOf(ts,row.t)).ToArray();
            int first=vertices.Count;
            bool cloth=bands[0].color==null;
            Lathe(sides,bands.Length,(i,a)=>{
                var row=bands[i];
                var rim=Ring(a,row.radius,row.radius);
                if(row.t>1)return Joint(joint+4)+Vector3.down*(row.t-1)+rings[^1].rotation*rim;
                return bones[indices[i]].TransformPoint(rim);
            },(i,u)=>bands[i].color==null?Cotton(u*.55f,i*.105f):Ink(bands[i].color),cloth);
            int stride=cloth?sides+1:sides;
            for(int i=first;i<vertices.Count;i++)
                weights[i]=new BoneWeight{boneIndex0=indices[(i-first)/stride],weight0=1};
        }
        Vector2 Cotton(float u,float v)=>new Vector2(u,(.015f+.97f*v)*512/1024);
        void Outfit()
        {
            bone=0;
            Oval(new Vector3(0,.885f,-.014f),.241f,.151f,.184f,Jeans,24);
            for(int s=-1;s<=1;s+=2)
            {
                int thigh=s<0?1:2, shin=thigh+2, foot=shin+2;
                var ankle=Joint(foot);
                Limb(thigh,24,(0,.106f,Jeans),(.12f,.143f,Jeans),(.20f,.142f,Jeans),
                    (.28f,.139f,Jeans),(.35f,.136f,Jeans),(.355f,.14f,"668899"),
                    (.39f,.14f,"658599"),(.39f,.093f,"243B4B"),
                    (.43f,.095f,Skin),(.47f,.097f,Skin),(.51f,.099f,Skin),
                    (.55f,.101f,Skin),(.60f,.104f,Skin),(.66f,.108f,Skin),
                    (.73f,.113f,Skin),(.81f,.118f,Skin),(.90f,.122f,Skin),
                    (1,.125f,Skin),(1.038f,.126f,Skin),(1.069f,.122f,Skin));
                bone=foot;
                // Low slip-on. The back follows the heel, only the toe projects.
                var shoe=new (float y,float width,float depth,float forward)[]
                {
                    (-.135f,0,0,.037f),(-.134f,.108f,.146f,.037f),
                    (-.123f,.126f,.163f,.037f),(-.103f,.131f,.171f,.041f),
                    (-.082f,.131f,.171f,.041f),(-.064f,.13f,.158f,.029f),
                    (-.049f,.128f,.133f,.006f),(-.045f,.121f,.121f,0),(-.045f,0,0,0)
                };
                Lathe(24,shoe.Length,(i,a)=>ankle+new Vector3(0,shoe[i].y,shoe[i].forward)
                    +Ring(a,shoe[i].width,shoe[i].depth),(i,t)=>Ink(i<3?"D79A58":Cream));
                int arm=s<0?13:14,elbow=arm+2,hand=arm+4;
                var upper=Joint(arm);var mid=Joint(elbow);var palm=Joint(hand);
                bone=arm;
                Oval(upper,.119f,.105f,.114f,"68B7A6");
                Limb(arm,20,(-.04f,.112f,null),(.07f,.117f,null),(.18f,.122f,null),
                    (.29f,.127f,null),(.39f,.131f,null),(.43f,.133f,Teal),
                    (.45f,.132f,"B6E0BC"),(.45f,.076f,Teal),
                    (.49f,.077f,Skin),(.53f,.078f,Skin),(.58f,.078f,Skin),(.64f,.077f,Skin),
                    (.71f,.075f,Skin),(.78f,.073f,Skin),(.81f,.072f,Skin),
                    (.81f,s==1?.078f:.072f,s==1?Teal:Skin),(.865f,s==1?.078f:.071f,s==1?Teal:Skin),
                    (.88f,s==1?.08f:.070f,s==1?"E59940":Skin),(.905f,s==1?.079f:.069f,s==1?"F9BE5A":Skin),
                    (.905f,.069f,Skin),(1,.066f,Skin));
                bone=hand;
                var fist=palm+(palm-mid).normalized*.048f;
                Oval(fist,.111f,.099f,.101f,Skin);
                Oval(fist+new Vector3(-s*.025f,-.006f,.078f),.041f,.043f,.039f,Skin,12,8);
            }
            bone=8;
            Oval(new Vector3(0,1.435f,0),.115f,.13f,.11f,Skin);
            var waist=new[]{(.895f,.268f,.238f),(.95f,.261f,.221f),(1.12f,.226f,.174f),(1.33f,.217f,.158f),(1.41f,.179f,.123f),(1.46f,.092f,.096f)};
            Lathe(32,waist.Length,(i,a)=>{
                var (y,w,d)=waist[i];return Ring(a+PI,w,d)+new Vector3(0,y-.015f*Cos(a*2),-.01f);
            },(i,t)=>Cotton(t,(waist[i].Item1-.91f)*1.05f),true);
            Oval(new Vector3(0,.889f,-.01f),.269f,.026f,.238f,"449686",24,6);
            for(int i=0;i<3;i++)
            {
                float y=.975f+i*.126f,z=i==0?.211f:i==1?.170f:.159f;
                Oval(new Vector3(.004f,y,z),.019f,.019f,.012f,"824121",10,6);
                Oval(new Vector3(.004f,y+.003f,z+.008f),.012f,.012f,.007f,"FFE5A1",10,6);
            }
            Tube(new Vector3(0,.889f,.229f),new Vector3(0,1.39f,.14f),10,(0,.012f,Teal),(1,.012f,Teal));
            foreach(int s in new[]{-1,1})
            {
                Patch("266965",new Vector3(0,1.272f,.166f),new Vector3(.165f*s,1.346f,.138f),new Vector3(.098f*s,1.459f,.087f));
                Patch("E4F2C6",new Vector3(.01f*s,1.297f,.17f),new Vector3(.139f*s,1.352f,.147f),new Vector3(.085f*s,1.447f,.106f));
            }
        }
        void Head()
        {
            bone=10;
            int scalp=vertices.Count;
            var center=new Vector3(0,1.765f,.055f);
            Lathe(40,25,(i,a)=>{
                float p=PI*(i/24f-.5f);
                // A broad cheek line and a shallow, softly squared chin.
                float radius=Pow(Max(0,Cos(p)),.72f);
                return center+Ring(a-PI,.452f*radius,.349f*Cos(p))+Vector3.up*(.288f*Sin(p));
            },(i,t)=>new Vector2(.5f+Clamp((t-.5f)*2.4f,-.48f,.48f),
                (800f+214f*Sin(PI*(i/24f-.5f)))/1024f),true);
            for(int s=-1;s<=1;s+=2)
                Oval(new Vector3(s*.433f,1.733f,.061f),.066f,.074f,.07f,Skin);
            Oval(new Vector3(0,1.907f,-.099f),.481f,.382f,.412f,"65311F",28,14);
            // Curved, tapered locks. Overlap the crown to keep a layered silhouette from behind.
            void Lock(float degrees,float y,float length,float drift,float flare,float width,string color)
            {
                float start=degrees*Deg2Rad;
                Lathe(9,7,(i,a)=>{
                    float t=1-i/6f,ang=start+drift*t;
                    float r=.359f+.046f*Sin(t*PI)+flare*t*t*t;
                    float size=Pow(1-t, .65f)*(1+.42f*Sin(t*PI));
                    return Quaternion.Euler(0,ang*Rad2Deg,0)*new Vector3(width*Sin(a)*size,y-length*t,r+.106f*Cos(a)*size+(Cos(start)<0?.078f:0));
                },(i,t)=>Ink(color));
            }
            var shades=new[]{"914827","6D351E","A65729","803C20","934B29"};
            for(int j=0;j<13;j++)
                Lock(64+j*19.3f,2.022f,.465f+.064f*Cos(j*2.6f),.12f*Sin(j*2),.17f+.05f*Cos(j),.15f,shades[(j+1)%5]);
            for(int j=0;j<12;j++)
                Lock(72+j*19.7f,2.106f,.39f+.05f*Sin(j*3.6f),-.32f,.266f+.035f*Sin(j*2),.164f,shades[j%5]);
            for(int s=-1;s<=1;s+=2)
            {
                Lock(53*s,2.05f,.423f,.15f*s,.07f,.129f,Hair);
                Lock(47*s,2.08f,.315f,.45f*s,.208f,.15f,"A6592E");
                Lock(30*s,2.104f,.276f,.36f*s,.101f,.155f,"914523");
            }
            Lock(12,2.09f,.209f,.42f,.078f,.156f,"9E5029");
            Lock(8,2.105f,.25f,-.45f,.084f,.153f,"B5602D");
            Lock(-15,2.09f,.214f,-.55f,.091f,.158f,"8B4120");
            pivot=new Vector3(0,2.04f,-.025f);
            tilt=Quaternion.Euler(-7,0,4);
            for(int i=scalp;i<vertices.Count;i++)
            {
                var local=Quaternion.Inverse(tilt)*(vertices[i]-pivot);
                var flat=new Vector2(local.x,local.z);
                float width=Lerp(.65f,.39f,SmoothStep(0,1,InverseLerp(-.24f,-.028f,local.y)));
                flat=Vector2.ClampMagnitude(flat,width);
                vertices[i]=pivot+tilt*new Vector3(flat.x,local.y,flat.y);
            }
            var brim=new[]{(.28f,-.016f),(.5f,-.029f),(.66f,-.058f),(.754f,-.069f),(.768f,-.056f),(.764f,-.038f),(.748f,-.03f),(.69f,-.025f),(.54f,.001f),(.315f,.02f)};
            Lathe(54,brim.Length,(i,a)=>{
                var (r,h)=brim[i];
                return pivot+Ring(a,r,r*.94f)+Vector3.up*(h+.026f*Sin(3*a+.4f)*r*r);
            },(i,t)=>Ink(i<3?"D5984C":i<5?"F1B65D":"FFDA86"));
            Profile(pivot,40,(-.028f,.478f,.443f,"C58947"),(.082f,.464f,.444f,"F6BE66"),(.226f,.427f,.401f,"FFD886"),
                (.287f,.397f,.375f,"FFDA90"),(.322f,.341f,.322f,"FFE4A2"),(.337f,.244f,.221f,"FFD88B"),(.324f,0,0,"F8C97A"));
            Profile(pivot,40,(.008f,.487f,.462f,"995C31"),(.068f,.479f,.454f,"B37540"));
        }

        static T Save<T>(T obj,string path) where T:Object
        {
            path=Folder+"/"+path;
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!existing){AssetDatabase.CreateAsset(obj,path);return obj;}
            EditorUtility.CopySerialized(obj,existing);Object.DestroyImmediate(obj);EditorUtility.SetDirty(existing);
            return existing;
        }

        void Bake(GameObject root,GameObject rig)
        {
            rig.name="Shore Rig";
            var anim=rig.GetComponent<Animator>();
            anim.Rebind();
            bones=Enumerable.Range(0,19).Select(i=>anim.GetBoneTransform((HumanBodyBones)i)).ToArray();
            foreach(var old in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))Object.DestroyImmediate(old.gameObject);
            Outfit();
            int firstHeadVertex=vertices.Count;
            Head();
            // Resize the whole head around the neck joint, then restore sole-to-hat height.
            const float headRatio=.54f;
            Vector3 neckJoint=Joint((int)HumanBodyBones.Head);
            float sole=vertices.Min(v=>v.y);
            float initialHeight=vertices.Max(v=>v.y)-sole;
            for(int i=firstHeadVertex;i<vertices.Count;i++)
                vertices[i]=neckJoint+(vertices[i]-neckJoint)*headRatio;
            float rigScale=.71f*initialHeight/(vertices.Max(v=>v.y)-sole);
            const string meshPath=Folder+"/Islander.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh)mesh=new Mesh{name="Islander"};
            else mesh.Clear(false);
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);
            mesh.boneWeights=weights.ToArray();
            mesh.bindposes=bones.Select(t=>t.worldToLocalMatrix).ToArray();
            mesh.RecalculateNormals();
            var normal=mesh.normals;
            foreach(var (i,count) in seams)
            {
                int end=i+count;
                normal[i]=normal[end]=(normal[i]+normal[end]).normalized;
            }
            for(int i=0;i<triangles.Count;i+=3)
            {
                var c=uv[triangles[i+2]];
                if(c.y<512f/1024 || c.y>=576f/1024)continue;
                triangles[i]=WithInk(triangles[i],c);
                triangles[i+1]=WithInk(triangles[i+1],c);
            }
            mesh.Clear(false);
            Array.Resize(ref normal,vertices.Count);
            foreach(var pair in splits)normal[pair.Value]=normal[pair.Key.Item1];
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);
            mesh.bindposes=bones.Select(t=>t.worldToLocalMatrix).ToArray();
            mesh.boneWeights=weights.ToArray();mesh.normals=normal;mesh.RecalculateTangents();mesh.RecalculateBounds();
            if(!AssetDatabase.Contains(mesh))AssetDatabase.CreateAsset(mesh,meshPath);
            EditorUtility.SetDirty(mesh);
            var atlas=Print();atlas.name="Hibiscus";
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Islander"};
            mat.SetTexture("_BaseMap",Save(atlas,"Hibiscus.asset"));
            mat.SetFloat("_Smoothness",.11f);
            var skin=new GameObject("Sunhat & Hibiscus").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(rig.transform,false);
            skin.bones=bones;skin.sharedMesh=mesh;skin.rootBone=bones[0];skin.sharedMaterial=Save(mat,"Islander.mat");
            skin.localBounds=new Bounds(Vector3.zero,Vector3.one*3.65f);
            rig.transform.SetParent(root.transform,false);rig.transform.localScale=Vector3.one*rigScale;
        }

        public static string Build()
        {
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/PearlTide/Art","Islander");
            var source=PrefabUtility.LoadPrefabContents(Source);
            var scene=source.scene;
            try
            {
                var root=new GameObject("Islander");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                var art=new IslanderArt();
                art.Bake(root,source);
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Islander.prefab");
                AssetDatabase.SaveAssets();
                return art.vertices.Count+" vertices, "+art.triangles.Count/3+" triangles";
            }
            finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
        }

        public static void Equip()
        {
            var hero=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Islander.prefab");
            if(!hero)throw new InvalidOperationException("Bake the islander first.");
            using var edit=new PrefabUtility.EditPrefabContentsScope(Session);
            var play=edit.prefabContentsRoot.GetComponentsInChildren<MonoBehaviour>(true).Single(c=>c && c.GetType().FullName=="PearlResort.IslandPlay");
            var data=new SerializedObject(play);
            data.FindProperty("player").objectReferenceValue=hero;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
