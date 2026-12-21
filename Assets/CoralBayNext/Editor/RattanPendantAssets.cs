using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using CoralBayNext.Presentation;
using static UnityEngine.Mathf;

namespace CoralBayNext.Editor
{
    static class RattanPendantAssets
    {
        const string Id="rattan-pendant";
        const string Root="Assets/CoralBayNext/";
        const string Path=Root+"Runtime/SpecialItems/WallLantern/"+Id;
        static T Load<T>(string path) where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path);

        [MenuItem("Coral Bay Next/Art/Bake rattan pendant")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>[] {new(),new(),new()};
            Vector3 Radial(float angle)=>new Vector3(Cos(angle),0,Sin(angle));
            void Strip(int material,int rows,int columns,System.Func<float,float,Vector3> point)
            {
                var indices=triangles[material];
                for(int j=0;j<=rows;j++)
                for(int i=0;i<=columns;i++)
                {
                    float t=(float)j/rows,u=(float)i/columns;
                    int k=vertices.Count;
                    vertices.Add(point(t,u*2*PI));
                    uv.Add(new Vector2(u,t));
                    if(i==0||j==0)continue;
                    int a=k-columns-2;
                    indices.Add(a);indices.Add(k-1);indices.Add(k);
                    indices.Add(a);indices.Add(k);indices.Add(a+1);
                }
            }
            void Turn(int mat,params (float y,float r)[] profile)
            {
                Strip(mat,profile.Length-1,32,(t,a)=>{
                    var p=profile[RoundToInt(t*(profile.Length-1))];
                    return Vector3.up*p.y+Radial(a)*p.r;
                });
            }
            // Bronze ceiling rose, braided drop and socket.
            Turn(0,(.181f,0),(.185f,.061f),(.252f,.05f),(.26f,.014f),
                (RattanPendant.Drop-.045f,.012f),(RattanPendant.Drop-.03f,.075f),
                (RattanPendant.Drop,.075f),(RattanPendant.Drop+.01f,0));
            Turn(2,(-.17f,0),(-.155f,.089f),(-.122f,.127f),(-.054f,.153f),
                (.045f,.149f),(.14f,.108f),(.194f,.05f),(.195f,0));
            float Radius(float t)=>.255f-.19f*t+.122f*Sin(t*PI);
            float Height(float t)=>-.203f+t*.412f;
            // Two interlaced sets of split cane, with bound rims.
            for(int dir=-1;dir<=1;dir+=2)
            for(int strand=0;strand<18;strand++)
            {
                float start=2*PI*strand/18;
                Strip(1,10,4,(t,a)=>{
                    float angle=start+dir*t*.69f;
                    float r=Radius(t)+Cos(a)*.007f+dir*.004f*Cos(t*PI*4);
                    return Radial(angle)*r+Radial(angle+PI*.5f)*(.012f*Sin(a))+Vector3.up*Height(t);
                });
            }
            foreach(float t in new[]{0f,.045f,.34f,.73f,.94f,1f})
            {
                float r=Radius(t),y=Height(t);
                float band=t==0||t==1?.014f:.008f;
                Turn(1,(y-band,r-.011f),(y-band,r+.011f),(y,r+.016f),(y+band,r+.011f),(y+band,r-.011f),(y-band,r-.011f));
            }
            var mesh=Load<Mesh>(Path+".mesh.asset");
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Path+".mesh.asset");}
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount=3;
            for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            Material Make(string suffix,Color color,bool glow)
            {
                string file=Path+suffix+".mat";
                var mat=Load<Material>(file);
                if(!mat)
                {
                    mat=new Material(Shader.Find(glow?"Universal Render Pipeline/Unlit":"Resort/Room Lit"));
                    mat.SetColor("_BaseColor",color);
                    if(!glow)mat.SetFloat("_Smoothness",.17f);
                    mat.SetFloat("_Cull",0);
                    AssetDatabase.CreateAsset(mat,file);
                }
                if(glow)
                {
                    mat.shader=Shader.Find("Universal Render Pipeline/Unlit");
                    mat.SetColor("_BaseColor",new Color(1.65f,1.1f,.64f));
                    mat.DisableKeyword("_EMISSION");
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssetIfDirty(mat);
                }
                return mat;
            }
            var materials=new[]{Load<Material>(Root+"Art/Materials/Shared/Lantern Bronze.mat"),
                Make("-cane",new Color(.81f,.52f,.23f),false),Make("-silk",new Color(1,.85f,.55f),true)};
            var go=new GameObject(Id);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=materials;
                var collider=go.AddComponent<SphereCollider>();
                collider.radius=.265f;
                var light=go.AddComponent<Light>();
                light.type=LightType.Point;
                light.color=new Color(1,.79f,.53f);
                light.range=6;
                light.intensity=2.65f;
                light.shadows=LightShadows.None;
                go.AddComponent<RattanPendant>();
                var prefab=PrefabUtility.SaveAsPrefabAsset(go,Path+".prefab");
                var item=Load<BuildingItemDefinition>(Path+".asset");
                if(!item)
                {
                    item=ScriptableObject.CreateInstance<BuildingItemDefinition>();
                    item.id=Id;
                    item.displayNameKey="item."+Id;
                    item.itemType=Id;
                    item.constructionPrice=100;
                    item.tags=new[]{"lighting-and-plants","indoor-furniture","outdoor-furniture"};
                    item.shortcutTags=new[]{"interior","terrace","room","garden"};
                    AssetDatabase.CreateAsset(item,Path+".asset");
                }
                item.prefab=prefab;
                item.icon=ItemMeshThumbnail.Bake(Id,mesh,materials);
                EditorUtility.SetDirty(item);
                AssetDatabase.SaveAssetIfDirty(item);
                var catalog=Load<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
                catalog.Register(item);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
