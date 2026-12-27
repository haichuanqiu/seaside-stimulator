using UnityEditor;
using PearlTide.Presentation;
using PearlTide.Model.Buildings;
using UnityEngine;
using static UnityEngine.Mathf;
using static PearlTide.Editor.FurnitureMesh;

namespace PearlTide.Editor
{
    // All dimensions in the original prefab's local frame, including the
    // restaurant's 1.1 scale. Only the resulting mesh ships with the game.
    public static class ResortFurniture
    {
        const string Root="Assets/PearlTide/";
        const string Special=Root+"Runtime/SpecialItems/";
        const int Teak=0xab6031, Honey=0xcd874a, Endgrain=0x844327, Bronze=0x56362c;
        const int Cream=0xfff3dd, Linen=0xe5d0ad, Brass=0xe1a551, Lagoon=0x167e7d;
        static readonly Vector3 Up=Vector3.up;

        // A woven runner following a rounded edge, hanging loose past the rail.
        static void Runner(FurnitureMesh m,float half,float y,float z,float depth,float drop,int dye,int trim)
        {
            float[] stripes={0,.038f,.046f,.074f,.082f,.115f,.126f,.17f,.18f,.82f,.83f,.874f,.885f,.918f,.926f,.954f,.962f,1};
            int[] colors={trim,trim,Cream,Cream,dye,dye,trim,trim,dye,dye,trim,trim,dye,dye,Cream,Cream,trim,trim};
            Vector3 Point(float u,float v)
            {
                float s=u*2-1;
                float t=Abs(s);
                float d=stripes[RoundToInt(v*(stripes.Length-1))];
                float bend=Clamp01((t-.5f)*4);
                float fall=Clamp01((t-.75f)*4);
                float x=Min(1,t*2)*(half-.08f)+Sin(bend*PI*.5f)*.08f;
                x+=fall*(.02f+.013f*Sin(15*d+fall));
                float h=.08f*(1-Cos(bend*PI*.5f))+drop*fall;
                return new Vector3(Sign(s)*x,y-h+.006f*Cos(12*d+4*s),z+(d-.5f)*depth);
            }
            for(int i=0;i<2;i++)
                m.Grid(24,stripes.Length-1,Point,(u,v)=>colors[RoundToInt(v*(colors.Length-1))],i==0);
        }

        static Mesh Lounger()
        {
            var m=new FurnitureMesh();
            var tilt=Quaternion.Euler(-30,0,0);
            Vector3 Back(float x,float y,float z)=>new Vector3(0,.431f,.234f)+tilt*new Vector3(x,y,z);
            foreach(int s in new[]{-1,1})
            {
                float x=s*.399f;
                m.Pad(new(x,.303f,0),new(.09f,.114f,2.29f),.024f,Teak);
                m.Rail(new(x,0,-.975f),new(x,.275f,-.873f),.076f,.085f,Teak);
                m.Rail(new(x,.135f,.96f),new(x,.294f,.916f),.073f,.09f,Endgrain);
                m.Rail(Back(x,-.091f,0),Back(x,-.091f,1),.06f,.06f,Honey);
                m.Rail(new(x,.35f,.98f),Back(x,-.093f,.64f),.043f,.047f,Teak);
                // Recessed wheels and two brass fasteners on the reclining strut.
                var hub=new Vector3(.334f*s,.142f,.947f);
                Vector3 Side(float d)=>hub+Vector3.right*(s*d);
                m.Rod(Side(-.033f),Side(.033f),.142f,.142f,Bronze,24);
                foreach(int end in new[]{-1,1})
                {
                    m.Rod(Side(.033f*end),Side(.039f*end),.142f,.113f,Endgrain,24);
                    m.Rod(Side(.039f*end),Side(.04f*end),.113f,.03f,Honey,24);
                    m.Rod(Side(.04f*end),Side(.048f*end),.03f,0,Brass,12);
                }
                foreach(float d in new[]{.024f,.64f})
                    m.Rod(Back(x+s*.029f,-.091f,d),Back(x+s*.042f,-.091f,d),.021f,0,Brass,12);
            }
            for(int i=0;i<10;i++)
                m.Pad(new(0,.334f,-1.078f+i*.136f),new(.736f,.043f,.118f),.009f,i%2==0?Honey:Teak);
            for(int i=0;i<7;i++)
                m.Pad(Back(0,-.09f,.074f+i*.142f),new(.756f,.041f,.116f),.009f,i%2==0?Honey:Teak,tilt);
            m.Pad(new(0,.417f,-.471f),new(.876f,.131f,1.345f),.061f,Cream,default,Linen,.01f);
            m.Pad(Back(0,0,.492f),new(.872f,.132f,.987f),.067f,Cream,tilt,Linen,.011f);
            m.Pillow(Back(0,.118f,.81f),new(.677f,.131f,.246f),0x43ada2,tilt,Cream);
            Runner(m,.457f,.504f,-.77f,.345f,.176f,Lagoon,0x53b5aa);
            return m.Finish();
        }

        static Mesh Bed(bool blue)
        {
            var m=new FurnitureMesh();
            int frame=blue?0x234666:Teak, trim=blue?0x45728a:Honey;
            int dye=blue?0x237592:0x348176,light=blue?0x74c6d5:0x9bc69d;
            m.Pad(new(0,.223f,0),new(2.05f,.446f,2.48f),.105f,blue?0x182d41:Bronze);
            m.Pad(new(0,.467f,0),new(2.356f,.175f,2.75f),.085f,frame,default,trim);
            m.Pad(new(0,.563f,0),new(2.399f,.065f,2.795f),.089f,trim);
            // Two framed panels with alternating cane spindles.
            foreach(int s in new[]{-1,1})
            {
                m.Pad(new(s*1.148f,.755f,1.335f),new(.099f,1.51f,.119f),.024f,frame);
                for(int i=0;i<20;i++)
                {
                    float x=s*(.056f+i*.054f);
                    m.Rod(new(x,.56f,1.339f),new(x,1.48f,1.339f),.019f,.019f,i%3==0?Honey:0xe4b575,7);
                }
            }
            m.Pad(new(0,1.485f,1.335f),new(2.39f,.093f,.124f),.039f,frame);
            m.Pad(new(0,1.339f,1.338f),new(2.26f,.035f,.075f),.011f,trim);
            m.Pad(new(0,.978f,1.337f),new(.074f,.952f,.088f),.021f,frame);
            m.Pad(new(0,.725f,-.034f),new(2.265f,.271f,2.598f),.111f,Linen,default,Cream,.009f);
            m.Pad(new(0,.907f,-.438f),new(2.306f,.132f,1.841f),.119f,Cream,default,Linen,.031f);
            m.Pad(new(0,1.011f,.324f),new(2.31f,.08f,.339f),.09f,0xf6e8cf,default,0xe6c59c,.026f);
            foreach(int s in new[]{-1,1})
            {
                m.Pillow(new(s*.557f,1.042f,.958f),new(1.051f,.321f,.636f),Cream,
                    Quaternion.Euler(-23,s*3,0),Linen);
                m.Pillow(new(s*.53f,1.104f,.642f),new(.579f,.223f,.327f),s>0?light:dye,
                    Quaternion.Euler(-51,-s*6,0),Cream);
            }
            Runner(m,1.208f,1.018f,-.935f,.512f,.275f,dye,light);
            return m.Finish();
        }

        static Mesh DiningChair()
        {
            var m=new FurnitureMesh();
            foreach(int s in new[]{-1,1})
            {
                foreach(int d in new[]{-1,1})
                {
                    var foot=new Vector3(.273f*s,0,.246f*d);
                    var seat=new Vector3(.225f*s,.389f,.196f*d);
                    m.Rod(foot,seat,.023f,.038f,Teak,10);
                    m.Rod(foot,Vector3.Lerp(foot,seat,.11f),.024f,.026f,Brass,10);
                }
                m.Rod(new(.245f*s,.197f,-.222f),new(.245f*s,.197f,.222f),.016f,.016f,Honey);
                m.Rod(new(.225f*s,.325f,-.185f),new(.26f*s,.827f,-.21f),.029f,.028f,Teak,10);
            }
            m.Pad(new(0,.356f,0),new(.592f,.07f,.536f),.093f,Teak);
            m.Pad(new(0,.423f,.016f),new(.586f,.076f,.511f),.108f,0x63b9a6,default,Cream,.011f);
            // The curved crest and the cane fan share the same bow.
            Vector3 Bow(float t,float y)=>new(.304f*t,y,-.301f+.126f*t*t);
            for(int i=-6;i<=6;i++)
            {
                float t=i/7f;
                m.Rod(new(.221f*t,.385f,-.24f+.064f*t*t),Bow(t,.842f),.009f,.014f,i%3==0?Teak:Honey,8);
            }
            m.Grid(12,12,(u,v)=>{
                float t=2*u-1,a=2*PI*v;
                return Bow(t,.857f-.046f*t*t)+new Vector3(0,.091f*Cos(a),.03f*Sin(a));
            },(u,v)=>v<.1f||v>.9f?Honey:Teak,true);
            foreach(int s in new[]{-1,1})
                m.Grid(12,1,(u,v)=>Bow(s,.811f)+new Vector3(.006f*v*s,.091f*Cos(2*PI*u)*(1-v),
                    .03f*Sin(2*PI*u)*(1-v)),(u,v)=>Endgrain,s<0,true);
            return m.Finish();
        }

        static Mesh DiningTable()
        {
            var m=new FurnitureMesh();
            m.Lathe(36,(0,0,Bronze),(.356f,0,Bronze),(.365f,.021f,Bronze),(.358f,.041f,Brass),
                (.297f,.05f,Teak),(.177f,.095f,Endgrain),(.138f,.12f,Bronze),(.138f,.59f,Bronze),
                (.155f,.62f,Brass),(.31f,.686f,Teak),(.312f,.722f,Endgrain),(0,.722f,Endgrain));
            for(int i=0;i<20;i++)
            {
                var p=Radial(i*PI*.1f)*.139f;
                m.Rod(p+Up*.101f,p+Up*.614f,.019f,.019f,i%2==0?Teak:Honey,8);
            }
            m.Pad(new(0,.748f,0),new(1.22f,.095f,.88f),.129f,Teak,default,Brass);
            m.Pad(new(0,.795f,0),new(1.185f,.023f,.845f),.117f,Honey);
            m.Pad(new(0,.804f,0),new(1.091f,.014f,.751f),.088f,0xf0d4a8);
            return m.Finish();
        }

        static Mesh SlattedTable()
        {
            var m=new FurnitureMesh();
            foreach(int s in new[]{-1,1})
            {
                m.Pad(new(.635f*s,.639f,0),new(.065f,.116f,.648f),.009f,Endgrain);
                m.Pad(new(0,.639f,.303f*s),new(1.286f,.115f,.054f),.009f,Teak);
                m.Pad(new(.636f*s,.227f,0),new(.057f,.067f,.626f),.009f,Honey);
                foreach(int d in new[]{-1,1})
                {
                    m.Rail(new(.661f*s,0,.33f*d),new(.624f*s,.717f,.295f*d),.088f,.094f,Teak);
                    m.Rod(new(.625f*s,.642f,.33f*d),new(.625f*s,.642f,.352f*d),.015f,0,Brass,12);
                }
            }
            m.Pad(new(0,.241f,0),new(1.296f,.056f,.054f),.01f,Endgrain);
            int[] colors={0xbd7643,0xd18c54,0xc77f42,0xcb8853,0xb96f3f,0xd18a47};
            for(int i=0;i<6;i++)
                m.Pad(new(0,.738f,(i-2.5f)*.143f),new(1.54f,.061f,.133f),.014f,colors[i]);
            return m.Finish();
        }

        static Mesh CoffeeTable()
        {
            var m=new FurnitureMesh();
            m.Lathe(48,(0,0,Bronze),(.294f,0,Bronze),(.308f,.013f,Teak),(.304f,.044f,Teak),(.274f,.051f,Brass),
                (.205f,.053f,Endgrain),(.187f,.313f,Bronze),(.42f,.34f,Endgrain),(.48f,.377f,Teak),
                (.608f,.391f,Endgrain),(.624f,.405f,Teak),(.627f,.444f,Honey),(.617f,.459f,Honey),
                (.57f,.459f,Honey),(.563f,.451f,Endgrain),(.552f,.451f,Brass),(.544f,.455f,Honey),
                (.184f,.454f,Honey),(.175f,.456f,Endgrain),(.159f,.458f,Brass),(0,.458f,Teak));
            for(int i=0;i<28;i++)
            {
                var axis=Radial(2*PI*i/28);
                m.Rod(axis*.243f+Up*.045f,axis*.293f+Up*.339f,.021f,.025f,i%2==0?Teak:Honey,8);
            }
            // Sunburst marquetry inside the raised rim.
            for(int i=0;i<24;i++)
            {
                float a=i*(PI/12);
                m.Grid(2,1,(u,v)=>Radial(a+(u-.5f)*.258f)*Lerp(.186f,.541f,v)+Up*.456f,
                    (u,v)=>i%2==0?0xbd6c37:0xd68c4c,true);
            }
            return m.Finish();
        }

        static void Fit(GameObject root,Mesh shape,string label,string child=null)
        {
            var host=child==null?root.transform:root.transform.Find(child);
            var mesh=Save(shape,Root+"Prefabs/",label);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Root+"Prefabs/Terrace finish.mat");
            if(!mat)throw new System.InvalidOperationException("Missing terrace finish");
            if(!host.TryGetComponent<MeshFilter>(out var filter))filter=host.gameObject.AddComponent<MeshFilter>();
            if(!host.TryGetComponent<MeshRenderer>(out var renderer))renderer=host.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh=mesh;
            renderer.sharedMaterials=new[]{mat};
        }

        internal static void FitCoffeeTable(GameObject obj)=>Fit(obj,CoffeeTable(),"Sunburst table");

        static void UpdatePrefab(string path,System.Action<GameObject> build)
        {
            var obj=PrefabUtility.LoadPrefabContents(path);
            try
            {
                build(obj);
                PrefabUtility.SaveAsPrefabAsset(obj,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(obj); }
        }

        [MenuItem("PearlTide/Art/Rebuild resort furniture")]
        public static void Bake()
        {
            UpdatePrefab(Root+"Prefabs/sun-lounger.prefab",o=>Fit(o,Lounger(),"Reclining teak chaise"));
            foreach(bool blue in new[]{false,true})
                UpdatePrefab(Root+"Prefabs/"+(blue?"BlueBed":"Bed")+".prefab",o=>{
                    Fit(o,Bed(blue),blue?"Ocean bed":"Cane bed");
                    var head=o.transform.Find("Headboard");
                    if(!head)
                    {
                        head=new GameObject("Headboard").transform;
                        head.SetParent(o.transform,false);
                        var box=head.gameObject.AddComponent<BoxCollider>();
                        box.center=new(0,1.275f,1.335f);
                        box.size=new(2.39f,.507f,.121f);
                    }
                });
            UpdatePrefab(Special+"UnderseaRestaurant/DiningChair.prefab",
                o=>Fit(o,DiningChair(),"Cane dining chair","Seat geometry"));
            UpdatePrefab(Special+"UnderseaRestaurant/DiningTable.prefab",
                o=>Fit(o,DiningTable(),"Fluted dining table","Table geometry"));
            UpdatePrefab(Root+"Prefabs/SlattedTable/slatted-wood-table.prefab",o=>Fit(o,SlattedTable(),"Trestle table"));
            UpdatePrefab(Special+"CoastalWorkshop/teak-coffee-table.prefab",FitCoffeeTable);
            // The unedited straight versions share baked meshes. Keep them in
            // sync with the builder used when the player bends the furniture.
            foreach(string id in new[]{"ivory-sofa","lagoon-sofa","curved-slatted-table"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Special+"CurvedFurniture/"+id+".prefab");
                var mesh=prefab.GetComponent<MeshFilter>().sharedMesh;
                prefab.GetComponent<CurvedFurniture>().WriteMesh(mesh,PlatformOutline.OpenPath(),FurniturePathPart.DefaultWidth);
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
