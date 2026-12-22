using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using CoralBayNext.Presentation;
using CoralBayNext.Model.Buildings;
using GoodWater;

namespace Tidelight.Editor
{
    // Bake only visual pieces. Never load the arrival flow, resort save slot or island layout.
    public static class ResortArt
    {
        const string Source="Assets/CoralBayNext/";
        const string Output="Assets/Tidelight/Resources/Tidelight/";
        static GameObject Model(string name)=>AssetDatabase.LoadAssetAtPath<GameObject>(Source+"Prefabs/"+name+".prefab");
        static Material Finish(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Source+name+".mat");
        static Material Teak=>Finish("Runtime/SpecialItems/VillaFacade/Oiled teak");
        static Material Dark=>Finish("Runtime/SpecialItems/VillaFacade/Rebated teak");
        static Material Planks=>Model("SeaPlatform").GetComponentsInChildren<MeshRenderer>(true)
            .First(r=>r.name=="Deck").sharedMaterial;

        [MenuItem("Tidelight/Bake resort visuals")]
        public static void Bake()
        {
            if(Application.isPlaying)throw new System.InvalidOperationException("Exit play mode before baking.");
            if(!AssetDatabase.IsValidFolder(Output.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Tidelight/Resources","Tidelight");
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var stage=new GameObject("Visuals only");
                stage.SetActive(false);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage,scene);
                var world=Object.Instantiate(Model("Environments/CrescentEnvironment"),stage.transform,false);
                foreach(var c in world.GetComponents<MonoBehaviour>())
                    if(!(c is IslandEnvironmentManager || c is GoodWaterDayNight ||
                         c is BlueBayRenderQualityManager || c is Volume))Object.DestroyImmediate(c);
                var cycle=world.GetComponentInChildren<IslandDayNightManager>(true);
                cycle.advanceTime=false;
                var water=world.GetComponentInChildren<GoodWaterSurface>(true);
                for(int i=world.transform.childCount-1;i>=0;i--)
                {
                    var child=world.transform.GetChild(i);
                    if(child!=cycle.transform&&child!=water.transform&&child!=water.shorelineTerrain)Object.DestroyImmediate(child.gameObject);
                }
                Save(world,"CrescentLight");
                foreach(bool guest in new[]{false,true})Villa(stage.transform,guest);
                var hall=new BuildingStore(null,_=>true).Decode(System.IO.File.ReadAllText(Source+"Data/ReceptionCenterAssembly.json"));
                Lounge(stage.transform,hall);
                Deck(stage.transform,null);
                Deck(stage.transform,hall);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            // Drop the preview's cached render buffers before opening the island again.
            EditorUtility.UnloadUnusedAssetsImmediate();
        }

        static void Save(GameObject go,string name)
        {
            go.name=name;
            PrefabUtility.SaveAsPrefabAsset(go,Output+name+".prefab",out bool saved);
            if(!saved)throw new System.InvalidOperationException(name);
        }

        static Transform Part(Transform root,string name,Vector3 at,float yaw,float scale)
        {
            var t=Object.Instantiate(Model(name),root,false).transform;
            t.name=name;
            t.localPosition=at;t.localRotation=Quaternion.Euler(0,yaw,0);
            t.localScale*=scale;
            foreach(var c in t.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
                if(c&&!c.GetType().Namespace.StartsWith("UnityEngine."))Object.DestroyImmediate(c);
            foreach(var c in t.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            return t;
        }

        static Transform Beam(Transform root,string name,Vector3 center,Vector3 size,Material finish)
        {
            var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Object.DestroyImmediate(t.GetComponent<Collider>());
            t.name=name;t.SetParent(root,false);t.localPosition=center;t.localScale=size;
            t.GetComponent<Renderer>().sharedMaterial=finish;
            return t;
        }

        static Transform Group(Transform root,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(root,false);
            return t;
        }

        static void Villa(Transform stage,bool guest)
        {
            var t=Group(stage,guest?"GuestVilla":"IslandHome");
            // Keep the Moon Island deck socket, bed and door clearance in metres after the 0.49 plot scale.
            Beam(t,"Deck",new Vector3(0,.12f,0),new Vector3(16,.24f,12.44f),Planks);
            foreach(int x in new[]{-1,1})
                foreach(int z in new[]{-1,1})
                    Beam(t,"Stilt",new Vector3(x*7,-3.9f,z*5),new Vector3(.43f,8,.38f),Teak);
            if(!guest)Part(t,"Bed",new Vector3(-2.204f,.265f,.878f),0,1.4694f).name="Bed";
            Shell(t,null);
            t.gameObject.AddComponent<ResortLights>();
            Save(t.gameObject,t.name);
        }

        // Run CoralBayNext's structure editor in a disposable scene. The player only loads
        // its finished meshes, without the second project's economy, editor, or save data.
        static void Shell(Transform destination,BuildingDocument plan)
        {
            bool hall=plan!=null;
            var source=Object.Instantiate(Model("HouseContent"));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(source,destination.gameObject.scene);
            var handler=source.AddComponent<HouseBlockBuildingHandler>();
            handler.catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Source+"Data/HouseBlockCatalog.asset");
            var room=source.GetComponent<HouseRoomConnectivity>();
            room.generatedObjectCatalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Source+"Data/BuildingItemCatalog.asset");
            var doc=plan??new BuildingDocument();
            HouseBlockNode node;
            if(hall)node=doc.nodes.OfType<HouseBlockNode>().Single();
            else
            {
                var type=handler.Definition("house-block-cone");
                node=new HouseBlockNode{id=destination.name,definitionId=type.id,roofMaterialId="thatch",
                    frontEave=type.defaultEave,backEave=type.defaultEave};
                type.AddBlock(doc,node);
                node.SetMaterial(HouseBlockNode.WallSlot,"plaster");
                Openings(source.transform,destination);
            }
            var block=Group(source.transform,"Room").gameObject;
            block.transform.localPosition=node.transform.position;
            block.transform.localRotation=Quaternion.Euler(0,node.transform.yaw,0);
            handler.CreateView(node,block);
            handler.SyncView(node,block,doc,null);
            // The interactive editor queues destruction of drag previews at end of frame.
            // In an edit-mode bake release the temporary cutters' meshes synchronously.
            foreach(var cutter in block.GetComponentsInChildren<RuntimeCutSurface>(true))
            {
                var preview=cutter.GetComponent<MeshFilter>().sharedMesh;
                if(preview&&!EditorUtility.IsPersistent(preview))Object.DestroyImmediate(preview);
            }
            room.RefreshNow();

            var roof=Group(destination,"Canopy");
            var meshes=new BakedMeshes(destination.name);
            foreach(var r in source.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled||!room.OwnsGeneratedObject(r.gameObject)||r.name=="Wall shadow")continue;
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                var label=r.name.Split('/')[0];
                if(int.TryParse(label.Substring(label.LastIndexOf(' ')+1),out _))
                    label=label.Substring(0,label.LastIndexOf(' '));
                if(!mesh||mesh.vertexCount==0)continue;
                if(label.StartsWith("Floor"))continue; // The playable deck is the walking surface.
                if(hall&&label=="Pavilion posts")
                    meshes.Add(destination,label,mesh,r.sharedMaterial);
                else if(hall||r.name.Contains("/roof")||label.StartsWith("Ceiling"))
                    meshes.Add(roof,label,mesh,r.sharedMaterial,shadows:r.shadowCastingMode);
                else meshes.Wall(destination,label,mesh,r.sharedMaterial);
            }
            if(roof.childCount==0)throw new System.InvalidOperationException("Empty roof for "+destination.name);
            Object.DestroyImmediate(source);
        }

        static void Openings(Transform source,Transform destination)
        {
            var villa=AssetDatabase.LoadAssetAtPath<HouseDefinition>(Source+"Runtime/SpecialItems/SeaHouse/sea-house.asset");
            foreach(var fixture in HouseAssembly.Read(villa).parts)
            {
                var id=fixture.itemId;
                if(id=="sun-lounger"||id=="sun-umbrella"||id=="overwater-hammock")
                {
                    Part(destination,id,fixture.position,fixture.yaw,fixture.scale);
                    continue;
                }
                if(id=="villa-glass-door"&&destination.name=="GuestVilla")continue;
                if(id!="villa-window"&&id!="villa-glass-door"&&id!="villa-entry-door"&&id!="wall-lantern")continue;
                var at=fixture.position;
                var side=at.x>4?"East wall":at.x< -4?"West wall":at.z>0?"North wall":"South wall";
                float scale=fixture.scale;
                if(id=="villa-entry-door"){scale=1.72f;at.y=2.32f;}
                if(id=="wall-lantern"){scale=1.55f;at.z*=1.36f;at.y=3.04f;}
                else
                {
                    // Let the native negative-space components cut the shell before stripping scripts.
                    var cutter=Object.Instantiate(Model(id),source,false).transform;
                    cutter.localPosition=at;
                    cutter.localRotation=Quaternion.Euler(0,fixture.yaw,0);
                    cutter.localScale*=scale;
                }
                Part(destination,id,at,fixture.yaw,scale).name=side;
            }
        }

        // Stable subassets let rebakes update references shared by placed copies and previews.
        sealed class BakedMeshes
        {
            readonly string path;
            bool main=true;
            readonly System.Collections.Generic.Dictionary<string,Mesh> existing;
            public BakedMeshes(string name)
            {
                path="Assets/Tidelight/"+name+"Shell.asset";
                existing=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m=>m.name);
            }
            public Transform Add(Transform parent,string label,Mesh source,Material finish,int[] indices=null,ShadowCastingMode shadows=ShadowCastingMode.On)
            {
                if(!AssetDatabase.Contains(finish))throw new System.InvalidOperationException("Unsaved finish "+label+" "+finish);
                var copy=Object.Instantiate(source);
                copy.hideFlags=HideFlags.None;
                string key=main?System.IO.Path.GetFileNameWithoutExtension(path):label;
                main=false;
                copy.name=key;
                if(indices!=null){copy.triangles=indices;copy.RecalculateBounds();}
                if(!existing.TryGetValue(key,out var mesh))
                {
                    mesh=copy;
                    if(existing.Count==0)AssetDatabase.CreateAsset(mesh,path);
                    else AssetDatabase.AddObjectToAsset(mesh,path);
                    existing.Add(key,mesh);
                }
                else
                {
                    EditorUtility.CopySerialized(copy,mesh);
                    Object.DestroyImmediate(copy);
                }
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
                var t=Group(parent,label);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=finish;
                renderer.shadowCastingMode=shadows;
                return t;
            }

            // The editor joins the four elevations. Split only at triangle boundaries for
            // Moon Island's camera-facing cutaway, preserving the generated reveals and UVs.
            public void Wall(Transform parent,string label,Mesh source,Material finish)
            {
                var vertices=source.vertices;
                var triangles=source.triangles;
                var faces=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>>();
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var p=(vertices[triangles[i]]+vertices[triangles[i+1]]+vertices[triangles[i+2]])/3;
                    var side=Mathf.Abs(p.x)/4.5f>Mathf.Abs(p.z)/3.9f?
                        (p.x>0?"East wall":"West wall"):(p.z>0?"North wall":"South wall");
                    if(!faces.TryGetValue(side,out var list))faces.Add(side,list=new());
                    list.Add(triangles[i]);list.Add(triangles[i+1]);list.Add(triangles[i+2]);
                }
                foreach(var pair in faces)
                    Add(Group(parent,pair.Key),pair.Key+" "+label,source,finish,pair.Value.ToArray());
            }
        }

        static readonly Vector3 PavilionOrigin=new(-.46f,-.04f,-.10f);
        static readonly Vector3 PavilionScale=new(.745f,.75f,.7065f);

        // Use the same slats, wood variations, support piles and sagging ropes as the island editor.
        static void Boardwalk(Transform stage,FacilityCatalog catalog)
        {
            var kit=AssetDatabase.LoadAssetAtPath<BoardwalkDefinition>(Source+"Runtime/SpecialItems/Boardwalk/boardwalk.asset");
            var root=Group(stage,"Boardwalk");
            var pieces=new BakedMeshes("Boardwalk");
            void Piece(string label,float x,bool rail)
            {
                var def=rail?kit.placementRailing:kit.placementDeck;
                var node=new BoardwalkNode{id=label,definitionId=def.id};
                if(rail)node.curve=new OffsetBezierPath();
                else node.PathAdjustment=2;
                node.points=new(){BoardwalkPointData.Free(new Vector3(0,0,-3)),BoardwalkPointData.Free(new Vector3(0,0,3))};
                var plan=new BuildingDocument();
                plan.nodes.Add(node);
                var view=Object.Instantiate(kit.basePrefab,stage,false);
                view.Sync(node,def,plan,new PathAnchorResolver(plan,null,_=>def));
                var transient=view.GetComponent<MeshFilter>().sharedMesh;
                var materials=view.GetComponent<MeshRenderer>().sharedMaterials;
                var part=pieces.Add(root,label,transient,materials[0]);
                part.localPosition=new Vector3(x,rail?.14f:.14f-BoardwalkViewCurrent.DeckHeight,0);
                part.GetComponent<MeshRenderer>().sharedMaterials=materials;
                if(transient&&!EditorUtility.IsPersistent(transient))Object.DestroyImmediate(transient);
                Object.DestroyImmediate(view.gameObject);
            }
            Piece("Deck",0,false);
            Piece("Left rail",-.92f,true);
            Piece("Right rail",.92f,true);
            Save(root.gameObject,root.name);
            catalog.boardwalk=new Design{label="木栈道",width=1,depth=3,scale=1,cost=80,icon=kit.icon.texture,
                model=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"Boardwalk.prefab")};
        }

        static void Lounge(Transform stage,BuildingDocument hall)
        {
            var models=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Source+"Data/BuildingItemCatalog.asset");
            var catalog=AssetDatabase.LoadAssetAtPath<FacilityCatalog>("Assets/Tidelight/Resources/IslandFacilities/Catalog.asset");
            Boardwalk(stage,catalog);
            var items=catalog.items.Where(i=>i.kind<=Kind.Cushion).ToList();
            var layout=new System.Collections.Generic.List<FacilityCatalog.Decoration>();
            foreach(var node in hall.nodes.OfType<ItemNode>())
            {
                var (kind,title)=node.itemId switch
                {
                    "curved-slatted-table"=>(Kind.Counter,"木制前台"),
                    "ivory-sofa"=>(Kind.LoungeSofa,"弧形沙发"),
                    "sun-lounger"=>(Kind.LoungeRecliner,"日光躺椅"),
                    "restaurant-table"=>(Kind.LoungeTable,"休息区小桌"),
                    "restaurant-chair"=>(Kind.DeskChair,"接待椅"),
                    "reception-backdrop"=>(Kind.DeskScreen,"接待屏风"),
                    _=>(Kind.Shell,"")
                };
                if(kind==Kind.Shell)continue;
                var item=items.Find(i=>i.kind==kind);
                if(item==null||kind==Kind.Counter)
                {
                    var root=Group(stage,"Resort"+kind);
                    var t=Object.Instantiate(models.Find(node.itemId).prefab,root,false).transform;
                    t.localPosition=Vector3.zero;
                    t.localRotation=Quaternion.Euler(0,kind==Kind.Counter?49:0,0);
                    t.localScale=Vector3.Scale(t.localScale,node.dimensions)*node.transform.scale;
                    if(t.TryGetComponent<CurvedFurniture>(out var curve))
                    {
                        curve.ApplyItem(node);
                        var filter=t.GetComponent<MeshFilter>();
                        var copy=Object.Instantiate(filter.sharedMesh);
                        copy.name=root.name;
                        copy.hideFlags=HideFlags.None;
                        string path="Assets/Tidelight/"+root.name+".asset";
                        var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if(old)
                        {
                            EditorUtility.CopySerialized(copy,old);
                            Object.DestroyImmediate(copy);
                            EditorUtility.SetDirty(old);
                            AssetDatabase.SaveAssetIfDirty(old);
                        }
                        else AssetDatabase.CreateAsset(copy,path);
                        filter.sharedMesh=old?old:copy;
                    }
                    foreach(var c in t.GetComponentsInChildren<MonoBehaviour>(true).Reverse())if(c)Object.DestroyImmediate(c);
                    foreach(var c in t.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
                    var renderers=t.GetComponentsInChildren<MeshRenderer>(true);
                    Bounds b=renderers[0].bounds;
                    foreach(var r in renderers)b.Encapsulate(r.bounds);
                    t.localPosition=-new Vector3(b.center.x,b.min.y,b.center.z);
                    if(kind==Kind.Counter)
                    {
                        // Keep the interactive counter's five metre service edge and the guest approach clear.
                        var fit=new Vector3(5/b.size.x,1.12f/b.size.y,5/b.size.x);
                        t.localPosition=Vector3.Scale(t.localPosition,fit);
                        t.localScale=Vector3.Scale(t.localScale,fit);
                    }
                    else
                    {
                        float scale=kind==Kind.DeskScreen?.75f:.9f;
                        t.localPosition*=scale;
                        t.localScale*=scale;
                        item=new Furnishing{kind=kind,design=new Design{label=title,scale=1},
                            size=b.size*scale,tags=new[]{"Decoration.Lounge"}};
                        items.Add(item);
                    }
                    Save(root.gameObject,root.name);
                    item.design.model=AssetDatabase.LoadAssetAtPath<GameObject>(Output+root.name+".prefab");
                }
                if(kind==Kind.Counter)continue;
                var offset=PavilionOrigin+Vector3.Scale(PavilionScale,node.transform.position);
                float yaw=node.transform.yaw;
                // Align the work area with Moon Island's counter. Leave the centre aisle for arrivals.
                if(kind==Kind.DeskChair){offset=new Vector3(offset.x>0?1.1f:-1.1f,.14f,-1.25f);yaw=0;}
                if(kind==Kind.DeskScreen){offset=new Vector3(0,.14f,-2.55f);yaw=0;}
                if(kind==Kind.LoungeTable)offset=offset.x<0?new Vector3(-1.84f,.14f,4.22f):new Vector3(3.9f,.14f,4.45f);
                if(kind==Kind.LoungeRecliner)
                {
                    // Clear the 1.6, 3.6 departure waypoint and the central bridge entrance.
                    offset=new Vector3(1.69f,.14f,node.id=="lounger-1"?4.46f:5.46f);
                    yaw=90;
                }
                if(kind==Kind.LoungeSofa)offset=new Vector3(-2.08f,.14f,4.71f);
                layout.Add(new FacilityCatalog.Decoration{kind=kind,offset=offset,yaw=yaw});
            }
            catalog.items=items.ToArray();
            catalog.lounge=layout.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        static void Deck(Transform stage,BuildingDocument plan)
        {
            bool hall=plan!=null;
            var t=new GameObject().transform;t.SetParent(stage,false);
            float x=hall?5:2,z=hall?6:3;
            Beam(t,"Deck",Vector3.zero,new Vector3(2*x,.28f,2*z),Planks);
            foreach(int a in new[]{-1,1})
            {
                Beam(t,"Fascia",new Vector3(0,-.09f,a*z),new Vector3(2*x,.24f,.11f),Dark);
                Beam(t,"Fascia",new Vector3(a*x,-.09f,0),new Vector3(.11f,.24f,2*z),Dark);
                if(!hall)
                {
                    var bridge=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"Boardwalk.prefab");
                    var rail=Object.Instantiate(bridge.transform.Find(a<0?"Left rail":"Right rail"),t,false);
                    rail.localPosition=new Vector3(a*(x-.22f),.14f,0);
                    rail.localScale=new Vector3(1,1,(z-.24f)/3);
                }
                foreach(int b in new[]{-1,1})
                {
                    float px=a*(x-(hall?.96f:.22f)),pz=b*(z-(hall?.96f:.24f));
                    float top=hall?.12f:1.05f;
                    Beam(t,"Piling",new Vector3(px,top/2-2,pz),new Vector3(.26f,top+4,.26f),Teak);
                    if(hall)continue;
                    foreach(float h in new[]{.29f,top-.17f,top-.08f})
                        Beam(t,"Binding",new Vector3(px,h,pz),new Vector3(.30f,.065f,.30f),Finish("Art/Materials/Boardwalk Rope"));
                    if(b>0)Part(t,"wall-lantern",new Vector3(px,.7f,pz+.14f),0,1.12f);
                }
            }
            if(hall)
            {
                var shell=Group(t,"WelcomePavilion");
                shell.localPosition=PavilionOrigin;
                shell.localScale=PavilionScale;
                Shell(shell,plan);
                var pendant=AssetDatabase.LoadAssetAtPath<GameObject>(Source+"Runtime/SpecialItems/WallLantern/rattan-pendant.prefab");
                foreach(var lamp in plan.nodes.OfType<ItemNode>().Where(n=>n.itemId=="rattan-pendant"))
                {
                    var shade=Object.Instantiate(pendant,shell.Find("Canopy"),false);
                    Object.DestroyImmediate(shade.GetComponent<RattanPendant>());
                    foreach(var collider in shade.GetComponentsInChildren<Collider>())Object.DestroyImmediate(collider);
                    // Lower the shade below the ridge truss while keeping the pendant tied to the beam.
                    shade.transform.localPosition=lamp.transform.position-Vector3.up*.48f;
                    var bulb=shade.GetComponent<Light>();
                    bulb.intensity=10.5f;
                    bulb.range=6.8f;
                    Beam(shell.Find("Canopy"),"Pendant cord",lamp.transform.position+Vector3.up*.54f,
                        new Vector3(.024f,.52f,.024f),Dark);
                    shade.transform.localRotation=Quaternion.Euler(0,lamp.transform.yaw,0);
                }
            }
            t.gameObject.AddComponent<ResortLights>();
            Save(t.gameObject,hall?"WelcomePavilion":"PassengerPier");
        }
    }
}
