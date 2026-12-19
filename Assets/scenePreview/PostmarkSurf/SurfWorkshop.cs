#if UNITY_EDITOR
using System.Collections.Generic;
using GoodWater;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CoralBayNext.Presentation;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    public static class SurfWorkshop
    {
        const string Folder = "Assets/scenePreview/PostmarkSurf/";
        static T Asset<T>(T source,string name) where T : Object
        {
            string path=Folder+name;
            T saved=AssetDatabase.LoadAssetAtPath<T>(path);
            source.name=System.IO.Path.GetFileNameWithoutExtension(path);
            if(!saved){AssetDatabase.CreateAsset(source,path);return source;}
            EditorUtility.CopySerialized(source,saved);
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssetIfDirty(saved);
            Object.DestroyImmediate(source);
            return saved;
        }

        // Stations measured along the undisturbed surface. Two branches return
        // below the outer lip before reaching the concave riding face.
        static readonly float[] Q={-22,-15,-10,-6,-3,-1,0,.8f,1.5f,2,2.45f,3.15f,4,5,6,7,8,9.5f,12,17,22};
        static readonly float[] Throw={-22,-14,-8,-4,-1.75f,.28f,1.62f,2.92f,3.71f,3.99f,3.79f,3.13f,2.31f,1.26f,.86f,1.28f,2.5f,4.5f,8,15,22};
        static readonly float[] Rise={0,.09f,.58f,1.48f,2.9f,3.78f,4.02f,3.77f,3.17f,2.28f,2.16f,2.85f,3.26f,2.86f,1.79f,.58f,-.22f,-.53f,-.39f,-.06f,0};
        static float Curve(float[] values,int i,float t)
        {
            float a=values[Max(i-1,0)],b=values[i],c=values[i+1],d=values[Min(i+2,values.Length-1)];
            return b+.5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a)));
        }
        static float Gate(float a,float b,float x)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static float Bell(float x,float width)=>Exp(-x*x/(width*width));
        static Color Section(float q,float age)
        {
            int i=0;while(i<Q.Length-2 && q>Q[i+1])i++;
            float t=InverseLerp(Q[i],Q[i+1],q);
            // Folding a tube and a graph by a single linear blend makes a
            // loop. Turn the shoulder over while Y is ordered, THEN lower the
            // lip. On impact close the pocket before releasing the Z fold.
            float shoal=Gate(-16,-6,age);
            float fold=Gate(-10,-4.5f,age);
            float curl=Gate(-4.9f,-.4f,age);
            float plunge=Gate(.25f,5.65f,age);
            float close=Gate(4.6f,6.6f,age);
            float roll=Gate(6.45f,9.85f,age);
            float spent=Gate(8.35f,11.8f,age);
            float jet=Bell(q-2.15f,1.32f);
            float wall=q + (1.9f*shoal-.43f*q)*Bell(q,7);
            float sheet=Curve(Throw,i,t)+plunge*.70f*jet;
            float broken=q+(3.35f-.29f*q)*Bell(q-1,7);
            float z=Lerp(Lerp(wall,sheet,fold),broken,roll);
            float swell=Bell(q,6.7f-2.5f*shoal)*Lerp(1.28f,3.45f,shoal)-.49f*Bell(q-8,5.5f);
            float shoulder=3.96f*Bell(q,5.85f)-.60f*Bell(q-8,3.1f);
            float barrel=Curve(Rise,i,t)-plunge*1.97f*jet;
            float impact=2.05f*Bell(q+.3f,4.95f)-.18f*Bell(q-9,3);
            float bore=(1.6f*Bell(q-3.4f,3.8f)+.44f*Bell(q+3,6)-.18f*Bell(q-9,3))*Lerp(1,.45f,Gate(9,18,age));
            float y=Lerp(Lerp(swell,shoulder,fold),barrel,curl);
            y=Lerp(Lerp(y,impact,close),bore,spent);

            // A displaced cushion in front of the lip turns into the leading edge
            // of the roller. Keep it on the lower branch of the section.
            float splash=Gate(3.3f,5.94f,age)*(1-Gate(6.26f,9.4f,age));
            y+=splash*.91f*Bell(q-10.38f,1.38f);
            float feather=Gate(-10,-2,age)*(.29f*Bell(q+.32f,1.65f)+.74f*Bell(q-2.2f,.57f));
            float aeration=Gate(1.8f,5.4f,age)*(.77f*Bell(q-1.8f,3.2f)+.33f*Bell(q+2,6));
            float foam=Lerp(feather+aeration,1.04f*Bell(q-4,3.8f)+.54f*Bell(q+2,7),roll);
            foam+=splash*1.1f*Bell(q-9.83f,2.34f);
            float edge=Gate(22,16,Abs(q));
            return new Color((z-q)*edge,y*edge,Clamp01(foam)*edge,
                Gate(-10,-2,age)*(1-close)*Bell(q-2,4.4f));
        }
        [MenuItem("Tools/Postmark Surf/Bake wave profiles")]
        public static void Profiles()
        {
            const int w=768,h=144;
            var tex=new Texture2D(w,h,TextureFormat.RGBAHalf,false,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[w*h];
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
                pixels[i+j*w]=Section(((i+.5f)/w-.5f)*44,(j+.5f)/h*34-16);
            tex.SetPixels(pixels);tex.Apply(false,false);
            Asset(tex,"Wave sections.asset");
        }

        // Regression check on the actual half-float texture. Sweep strength
        // as well as age: the old profiles only crossed on parts of the reef.
        [MenuItem("Tools/Postmark Surf/Check wave sections")]
        public static void CheckSections()
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Wave sections.asset");
            var path=new Vector2[117];
            var samples=new Color[path.Length];
            int checkedCount=0;
            for(int row=0;row<=220;row++)
            {
                float age=-11+row*.1f;
                float start=-2.25f+.03125f*(row%4);
                for(int i=0;i<path.Length;i++)
                    samples[i]=tex.GetPixelBilinear(.5f+(start+i*.125f)/44,(age+16)/34);
                for(int strength=1;strength<=40;strength++) for(int wind=-1;wind<=1;wind++)
                {
                    float w=strength*.025f;
                    float chop=wind*.21f*w*Gate(.79f,.99f,w)*Gate(-3,-.5f,age)*Gate(5.6f,3.8f,age);
                    for(int i=0;i<path.Length;i++)
                    {
                        float q=start+i*.125f;
                        path[i]=SurfLine.Offset(samples[i],q,age,w)+new Vector2(q,chop*samples[i].a);
                    }
                    CheckCrossings(path,age,w);
                    checkedCount++;
                }
            }
            Debug.Log($"Postmark Surf: {checkedCount} sampled wave sections without intersections.");
        }

        static void CheckCrossings(Vector2[] path,float age,float strength)
        {
            static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-b.x*a.y;
            for(int i=1;i<path.Length;i++)
            {
                var lo=Vector2.Min(path[i-1],path[i]);
                var hi=Vector2.Max(path[i-1],path[i]);
                for(int j=i+2;j<path.Length;j++)
                {
                    Vector2 a=path[j-1],b=path[j];
                    if((a.x<lo.x && b.x<lo.x)||(a.x>hi.x && b.x>hi.x)||
                       (a.y<lo.y && b.y<lo.y)||(a.y>hi.y && b.y>hi.y))continue;
                    var d=path[i]-path[i-1];
                    if(Cross(d,a-path[i-1])*Cross(d,b-path[i-1])<0 &&
                       Cross(b-a,path[i-1]-a)*Cross(b-a,path[i]-a)<0)
                        throw new System.InvalidOperationException($"Folded wave at age {age}, strength {strength}, segments {i} and {j}.");
                }
            }
        }

        static Mesh Shortboard()
        {
            var verts=new List<Vector3>(); var strip=new List<int>[] {new(),new(),new(),new()};
            const int steps=48,sides=40;
            for(int i=0;i<=steps;i++)
            {
                float u=(float)i/steps, z=2.34f*(u-.5f);
                float r=.342f*Pow(Max(.0001f,1-Pow(Abs(2*u-1),2.25f)),.55f);
                float rocker=.19f*Pow(u,5)+.066f*Pow(1-u,4);
                for(int j=0;j<sides;j++)
                {
                    float theta=2*PI*j/sides;
                    verts.Add(new Vector3(r*Sin(theta),rocker+.052f*Cos(theta),z));
                    if(i==0)continue;
                    int a=i*sides+j,b=i*sides+(j+1)%sides;
                    bool deck=Cos(theta)>.3f;
                    int mat=!deck ? 1 : i<13 ? 3 : i==35 || i==37 || i>=44 ? 2 : (j==0||j==sides-1) ? 1 : 0;
                    strip[mat].AddRange(new[]{a-sides,a,b,b,b-sides,a-sides});
                }
            }
            var mesh=new Mesh{vertices=verts.ToArray(),subMeshCount=4};
            for(int i=0;i<4;i++)mesh.SetTriangles(strip[i],i);
            mesh.RecalculateNormals();return Asset(mesh,"Reef runner.asset");
        }

        static Material Paint(string name,string color)
        {
            ColorUtility.TryParseHtmlString(color,out var tint);
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=tint};
            mat.SetFloat("_Smoothness",.49f);
            return Asset(mat,name+".mat");
        }

        [MenuItem("Tools/Postmark Surf/Rebuild preview scene")]
        public static void Create()
        {
            if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new System.InvalidOperationException("Save the current scene and exit Play first.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            GameObject Prefab(string path) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var island=Prefab("Assets/CoralBayNext/Prefabs/Environments/PostmarkEnvironment.prefab");
            var sky=island.GetComponent<GoodWaterDayNight>();
            var setup=new SerializedObject(sky);
            setup.FindProperty("standaloneClock").boolValue=true;
            setup.ApplyModifiedPropertiesWithoutUndo();
            var clock=island.GetComponentInChildren<IslandDayNightManager>(true);
            RenderSettings.skybox=clock.skyMaterial;
            RenderSettings.sun=clock.sunLight;
            clock.hour=14.25f;clock.advanceTime=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(clock);
            var ocean=island.GetComponentInChildren<GoodWaterSurface>();
            var sea=ocean.GetComponent<MeshRenderer>();
            Profiles();
            var sheet=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Wave sections.asset");
            var water=new Material(sea.sharedMaterial){shader=Shader.Find("Postmark/Surf lagoon")};
            water.SetTexture("_BreakSections",sheet);
            var foam=Asset(FoamTile.Bake(),"Sea lace.asset");
            water.SetTexture("_Whitewater",foam);
            water.SetFloat("_DetailStrength",.39f);
            water.SetFloat("_FoamStrength",1.27f);
            water.SetFloat("_FoamWidth",.69f);
            water.SetFloat("_ClarityDistanceScale",1.65f);
            sea.sharedMaterial=Asset(water,"Opal surf.mat");
            var filter=sea.GetComponent<MeshFilter>();
            filter.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Shelf.surfgrid");
            if(!filter.sharedMesh)throw new System.InvalidOperationException("Import Shelf.surfgrid before building the preview.");
            ocean.followCamera=false;
            ocean.terrainDrivenShore=true;
            ocean.causticView=GoodWaterSurface.CausticView.CloseOrFirstPerson;
            ocean.closePrecision=GoodWaterSurface.ClosePrecision.Fast;
            ocean.reflectionResolution=768;
            var cam=new GameObject("Surf camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            cam.tag="MainCamera";cam.nearClipPlane=.05f;cam.farClipPlane=3200;cam.fieldOfView=56;
            cam.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.FastApproximateAntialiasing;
            ocean.firstPersonCamera=cam;
            foreach(var part in new Component[]{sea,filter,ocean}) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            var rig=new GameObject("Postmark • Point break").AddComponent<SurfSession>();
            var board=new GameObject("Reef runner",typeof(MeshFilter),typeof(MeshRenderer));
            board.transform.SetParent(rig.transform,false);
            board.GetComponent<MeshFilter>().sharedMesh=Shortboard();
            board.GetComponent<MeshRenderer>().sharedMaterials=new[]{Paint("Porcelain","#FFF9E8"),Paint("Jade","#008692"),Paint("Guava","#FF5739"),Paint("Grip","#15343F")};
            var person=Prefab("Assets/CoralBayNext/Art/AssetStore/PolyPeople_Swimwear_Lite/Prefabs/Female_YoungAdult/Swimwear_Female_YoungAdult_ColorA.prefab");
            person.transform.SetParent(board.transform,false);
            person.transform.localScale*=1.13f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(person.transform);
            rig.model=person.transform;
            rig.avatar=person.GetComponentInChildren<Animator>();
            rig.avatar.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig.avatar);
            rig.view=cam;rig.board=board.transform;rig.sea=sea;rig.sections=sheet;
            var airborne=new GameObject("Breaker spray",typeof(MeshFilter),typeof(MeshRenderer));
            airborne.transform.SetParent(rig.transform,false);
            var seeds=airborne.GetComponent<MeshFilter>();
            foreach(var item in AssetDatabase.LoadAllAssetsAtPath(Folder+"Shelf.surfgrid"))
                if(item is Mesh m && m.name==SurfSheetImporter.SprayMesh)seeds.sharedMesh=m;
            if(!seeds.sharedMesh)throw new System.InvalidOperationException("Reimport Shelf.surfgrid for the spray mesh.");
            var mist=new Material(Shader.Find("Postmark/Breaker spray"));
            mist.SetTexture("_BreakSections",sheet);
            mist.SetTexture("_Whitewater",foam);
            mist.SetFloat("_SeaLevel",SurfLine.Sea);
            rig.airborne=airborne.GetComponent<MeshRenderer>();
            rig.airborne.sharedMaterial=Asset(mist,"Breaker spray.mat");
            rig.airborne.shadowCastingMode=ShadowCastingMode.Off;
            rig.airborne.receiveShadows=false;
            rig.airborne.allowOcclusionWhenDynamic=false;
            var spray=new Material(Shader.Find("Postmark/Spindrift"));
            spray.SetTexture("_Whitewater",foam);
            rig.sprayMaterial=Asset(spray,"Spindrift.mat");
            rig.spray=rig.gameObject.AddComponent<ParticleSystem>();
            rig.spray.GetComponent<ParticleSystemRenderer>().sharedMaterial=rig.sprayMaterial;
            var emission=rig.spray.emission;
            emission.enabled=false;
            var main=rig.spray.main;
            main.playOnAwake=false;
            rig.PlacePreview();
            var preview=new RiderPose(rig.avatar,rig.board,rig.model);
            rig.neutralPose=preview.Rest;
            preview.Pose(0,0,0);
            foreach(var bone in person.GetComponentsInChildren<Transform>(true))
                PrefabUtility.RecordPrefabInstancePropertyModifications(bone);
            EditorSceneManager.SaveScene(scene,"Assets/scenePreview/PostmarkSurf.unity");
            Selection.activeGameObject=rig.gameObject;
            SceneView.lastActiveSceneView?.LookAt(new Vector3(-24,1,-29),Quaternion.Euler(12,148,0),14);
        }
    }
}
#endif
