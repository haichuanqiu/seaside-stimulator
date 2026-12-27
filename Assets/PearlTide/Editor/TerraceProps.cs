using System;
using static PearlTide.Editor.FurnitureMesh;
using PearlTide.Presentation;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace PearlTide.Editor
{
    // Bake once. Placed instances share meshes, materials and simple colliders.
    public static class TerraceProps
    {
        const string Root="Assets/PearlTide/";
        const string Items=Root+"Runtime/SpecialItems/";
        const string Pot=Items+"IndoorPlant/", Shade=Items+"SunUmbrella/";
        static readonly Vector3 Up=Vector3.up;

        static Mesh Planter()
        {
            var m=new FurnitureMesh();
            const int ecru=0xffebc8, shade=0xb69974, clay=0xb15936, glaze=0x256a62;
            m.Lathe(48,(0,0,shade),(.165f,0,shade),(.169f,.012f,shade),(.169f,.039f,clay),
                (.181f,.043f,clay),(.189f,.055f,clay),(.192f,.066f,ecru),(.203f,.115f,ecru),
                (.235f,.392f,ecru),(.239f,.414f,ecru),(.2395f,.418f,glaze),(.24f,.434f,glaze),
                (.241f,.437f,ecru),(.241f,.445f,ecru),(.242f,.448f,glaze),(.242f,.454f,glaze),
                (.242f,.457f,ecru),(.243f,.476f,ecru),(.248f,.482f,shade),(.251f,.49f,ecru),
                (.25f,.502f,ecru),(.244f,.508f,ecru),(.225f,.508f,ecru),(.221f,.502f,shade),
                (.22f,.465f,shade));
            m.Lathe(40,(.223f,.474f,0x472920),(.156f,.487f,0x784733),(0,.49f,0x41291c));
            for(int i=0;i<20;i++)
            {
                var p=Radial(i*2.4f)*(.055f+.136f*((i*7)%20)/20f);
                p.y=.486f-p.magnitude*.04f;
                m.Rod(p,p+Up*.013f,.012f,.0001f,i%3==0?0xcb9663:0x925431,5);
            }
            return m.Finish();
        }

        static Mesh Parasol()
        {
            var m=new FurnitureMesh();
            const int teak=0x995529,honey=0xd48d47,brass=0xc88642,bronze=0x613926;
            const int ivory=0xffefd0,linen=0xead4ab,teal=0x16766f,sea=0x309b8b;
            m.Lathe(40,(0,0,bronze),(.302f,0,bronze),(.312f,.013f,0x746d5b),(.312f,.049f,0xb5a789),
                (.301f,.067f,0xefe0c3),(.24f,.077f,0xfff0cf),(.095f,.092f,linen),(0,.092f,linen));
            m.Lathe(24,(.084f,.088f,bronze),(.084f,.109f,brass),(.06f,.128f,bronze),
                (.055f,.263f,bronze),(.059f,.265f,honey),(.059f,.284f,brass),(.038f,.288f,bronze));
            m.Lathe(16,(.039f,.27f,teak),(.037f,.52f,honey),(.034f,1.34f,teak),(.034f,2.1f,honey),(.034f,2.735f,teak));
            m.Lathe(16,(.035f,1.18f,bronze),(.04f,1.185f,brass),(.04f,1.225f,brass),(.034f,1.23f,bronze));
            m.Lathe(24,(.035f,2.004f,bronze),(.056f,2.018f,brass),(.061f,2.105f,teak),(.088f,2.121f,bronze),
                (.088f,2.153f,brass),(.051f,2.172f,teak),(.035f,2.185f,bronze));
            m.Lathe(24,(.035f,2.59f,bronze),(.087f,2.635f,teak),(.095f,2.674f,honey),(.052f,2.71f,brass));
            m.Lathe(24,(.082f,2.763f,bronze),(.082f,2.794f,brass),(.05f,2.801f,teak),
                (.042f,2.833f,honey),(.052f,2.864f,teak),(.037f,2.894f,honey),(0,2.91f,honey));
            // Each panel stretches between two ribs. The middle of the free edge
            // draws inward and the fabric bows between seams. A vent covers the hub.
            for(int i=0;i<8;i++)
            {
                Vector3 left=Radial(i*PI/4),right=Radial((i+1)*PI/4);
                Vector3 P(float u,float t,bool cap=false)
                {
                    float bow=Sin(PI*u);
                    var edge=Vector3.Lerp(left,right,u);
                    float y=cap?2.791f-.58f*t:2.707f-.29f*t-.352f*t*t;
                    return edge*(1.7f*t-.064f*bow*t*t*t)+Up*(y+bow*t*(.069f-.086f*t));
                }
                void Cloth(bool cap)
                {
                    float start=cap?.017f:.132f, end=cap?.218f:1;
                    for(int side=0;side<2;side++)
                    {
                        bool top=side==0;
                        m.Grid(8,cap?3:7,(u,v)=>P(u,Lerp(start,end,v),cap),
                            (u,v)=>!top?linen:u==0||u==1?0xe5cda5:ivory,top);
                    }
                    if(cap)m.Grid(8,1,(u,v)=>P(u,end,true)-Up*v*.018f,(u,v)=>teal,true);
                }
                Cloth(false);Cloth(true);
                var hems=new[]{0f,.016f,.025f,.031f,.105f,.111f,.131f,.137f};
                int[] dyes={linen,ivory,sea,ivory,ivory,teal,teal,sea};
                for(int side=0;side<2;side++)
                    m.Grid(8,hems.Length-1,(u,v)=>{
                        float drop=hems[RoundToInt(v*(hems.Length-1))];
                        return P(u,1)-Up*drop*(.66f+.45f*Sin(PI*u))+
                            Vector3.Lerp(left,right,u)*drop*(.074f+.04f*Sin(4*PI*u));
                    },(u,v)=>dyes[RoundToInt(v*(hems.Length-1))],side==0);
                Vector3 Rib(float t)=>P(0,t)-Up*.032f;
                for(int k=0;k<7;k++)
                {
                    float a=Lerp(.04f,1,k/7f),b=Lerp(.04f,1,(k+1)/7f);
                    m.Rod(Rib(a),Rib(b),Lerp(.023f,.013f,a),Lerp(.023f,.013f,b),teak);
                }
                m.Rod(Up*2.14f+left*.062f,Rib(.47f),.016f,.012f,honey);
                m.Rod(Rib(.448f),Rib(.492f),.022f,.021f,brass);
                m.Rod(Rib(.98f),Rib(1.011f),.017f,.016f,brass);
                m.Rod(Rib(1.011f),Rib(1.02f),.016f,.0001f,bronze);
                m.Rod(P(0,.03f,true)-Up*.012f,P(0,.218f,true)-Up*.012f,.012f,.009f,teak);
            }
            return m.Finish();
        }

        static MeshRenderer Part(GameObject root,string name,Mesh mesh,Material material)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root.transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=material;
            return r;
        }

        static void Build(string id,Material finish,bool plant)
        {
            var path=Root+"Prefabs/"+id+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                for(int i=root.transform.childCount-1;i>=0;i--)
                {
                    var child=root.transform.GetChild(i);
                    if(child.name is "Beam" or "Parasol" or "Leaves" or "Planter" or "Monstera" or "Monstera distant")
                        Object.DestroyImmediate(child.gameObject);
                }
                if(plant)
                {
                    var pot=Part(root,"Planter",Save(Planter(),Pot,"Sea glaze"),finish);
                    var body=pot.gameObject.AddComponent<BoxCollider>();
                    body.center=Up*.253f;
                    body.size=new Vector3(.425f,.506f,.425f);
                    var canopy=AssetDatabase.LoadAssetAtPath<Material>(Items+"ClimbingVine/Canopy.mat");
                    var near=Part(root,"Monstera",Save(PottedMonstera.Bake(false),Pot,"Split leaves"),canopy);
                    var far=Part(root,"Monstera distant",Save(PottedMonstera.Bake(true),Pot,"Distant leaves"),canopy);
                    if(!root.TryGetComponent<LODGroup>(out var group))group=root.AddComponent<LODGroup>();
                    group.SetLODs(new[]{new LOD(.16f,new Renderer[]{near}),new LOD(0,new Renderer[]{far})});
                    group.RecalculateBounds();
                    var leaves=pot.gameObject.AddComponent<SphereCollider>();
                    leaves.center=Up*.902f;leaves.radius=.418f;
                }
                else
                {
                    var shade=Part(root,"Parasol",Save(Parasol(),Shade,"Lagoon parasol"),finish);
                    var pole=shade.gameObject.AddComponent<CapsuleCollider>();
                    pole.center=Up*1.33f;pole.height=2.66f;pole.radius=.045f;
                    var basePlate=shade.gameObject.AddComponent<BoxCollider>();
                    basePlate.center=Up*.045f;basePlate.size=new Vector3(.53f,.09f,.53f);
                    var top=shade.gameObject.AddComponent<MeshCollider>();
                    var cover=new FurnitureMesh();
                    cover.Grid(8,3,(u,v)=>Radial(2*PI*u)*(1.7f*v)+Up*(2.707f-.29f*v-.352f*v*v),
                        (u,v)=>0,true,true);
                    top.sharedMesh=Save(cover.Finish(),Shade,"Canopy collider");
                    top.convex=false;
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem("PearlTide/Art/Rebuild terrace props")]
        public static void Bake()
        {
            const string path=Root+"Prefabs/Terrace finish.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                mat=new Material(Shader.Find("PearlTide/Seaside/Low Poly Seabed Vertex Color"));
                mat.SetFloat("_Smoothness",.23f);
                AssetDatabase.CreateAsset(mat,path);
            }
            Build("indoor-plant",mat,true);
            Build("sun-umbrella",mat,false);
            AssetDatabase.SaveAssets();
        }
    }
}
