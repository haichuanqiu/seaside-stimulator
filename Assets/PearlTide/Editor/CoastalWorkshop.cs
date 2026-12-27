using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using PearlTide.Presentation;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PearlTide.Editor
{
    public static class CoastalWorkshop
    {
        const string Dir="Assets/PearlTide/Runtime/SpecialItems/CoastalWorkshop/";
        static T Asset<T>(T asset,string name) where T:Object
        {
            var path=Dir+name;
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(old is Mesh prior && asset is Mesh next)
            {
                // CopySerialized alone can leave the old GPU buffers bound until restart.
                prior.Clear(false);prior.vertices=next.vertices;prior.normals=next.normals;
                prior.colors=next.colors;
                var uv=new List<Vector3>();next.GetUVs(0,uv);prior.SetUVs(0,uv);
                var frames=new List<Vector4>();next.GetUVs(2,frames);
                if(frames.Count>0)prior.SetUVs(2,frames);
                prior.triangles=next.triangles;prior.bounds=next.bounds;
                prior.UploadMeshData(false);
                EditorUtility.SetDirty(old);Object.DestroyImmediate(asset);return old;
            }
            if(old){EditorUtility.CopySerialized(asset,old);EditorUtility.SetDirty(old);Object.DestroyImmediate(asset);return old;}
            AssetDatabase.CreateAsset(asset,path);
            return asset;
        }

        static void Set(Object target,string field,Object value)
        {
            var s=new SerializedObject(target);
            s.FindProperty(field).objectReferenceValue=value;
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Paint(string key,Color color)
        {
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=key,color=color};
            mat.SetFloat("_Smoothness",.25f);mat.SetFloat("_Cull",0);mat.doubleSidedGI=true;
            return Asset(mat,key+".mat");
        }

        static GameObject Save(GameObject go,string id)
        {
            try{return PrefabUtility.SaveAsPrefabAsset(go,Dir+id+".prefab");}
            finally{Object.DestroyImmediate(go);}
        }

        static void Size(BuildingItemDefinition def,float w,float d,float targetW,float targetD)
        {
            var so=new SerializedObject(def);
            so.FindProperty("prefabFootprint").vector2Value=new Vector2(w,d);
            so.FindProperty("defaultFootprint").vector2Value=new Vector2(targetW,targetD);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void RefreshIcons(){CoastalIcons.Bake();AssetDatabase.SaveAssets();}
        public static string Bake()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            var items=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var houses=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/HouseBlockCatalog.asset");
            var gallery=Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
            T Clone<T>(string from,string key) where T:BuildingDefinition
            {
                var cat=typeof(T)==typeof(HouseBlockDefinition)?houses:items;
                var source=(T)cat.items.First(d=>d.id==from);
                var clone=Object.Instantiate(source);
                clone.id=clone.name=key;clone.displayNameKey="item."+key;
                var entry=Asset(clone,key+".asset");
                if(!cat.items.Contains(entry))cat.items.Add(entry);
                foreach(var group in gallery.categories.Where(c=>c.islandItems.Contains(from)))
                {
                    if(!group.islandItems.Contains(key))group.islandItems=group.islandItems.Append(key).ToArray();
                    foreach(var f in group.filters.Where(f=>f.items.Contains(from) && !f.items.Contains(key) && !f.sunkenForms))
                        f.items=f.items.Append(key).ToArray();
                }
                return entry;
            }

            var plain=Clone<HouseBlockDefinition>("house-block-plain","house-block-veranda");
            plain.editableEaves=true;
            plain.wallHeight=3.4f;
            plain.width=8;plain.depth=6;
            var cone=Clone<HouseBlockDefinition>("house-block-cone","house-block-palapa");
            cone.openPavilion=true;cone.width=cone.depth=5;cone.pavilionRise=.55f;cone.wallHeight=3.2f;
            PavilionFinishes(houses,plain);
            foreach(var entry in items.items.OfType<BuildingItemDefinition>().Where(i=>i.id=="sea-platform" || i.id=="undersea-platform"))
            {
                var path=AssetDatabase.GetAssetPath(entry.prefab);
                using var contents=new PrefabUtility.EditPrefabContentsScope(path);
                var go=contents.prefabContentsRoot;
                if(!go.TryGetComponent<DeckFinishView>(out var view))view=go.AddComponent<DeckFinishView>();
                view.finishes=plain.finishes;
            }

            var stones=Clone<BoardwalkDefinition>("flagstone-path","garden-slabs");
            stones.heightMode=PathHeightMode.RaisedDeck;
            stones.steppingSlabs=true;
            foreach(var group in gallery.categories.Where(c=>c.islandItems.Contains(stones.id)))
                foreach(var filter in group.filters.Where(f=>f.items.Contains("boardwalk-open") || f.items.Contains("flagstone-path")))
                filter.items=filter.items.Union(new[]{"boardwalk-open","boardwalk",stones.id}).ToArray();
            FinishStone(stones);
            var tub=Clone<BuildingItemDefinition>("pool-basin","soaking-tub");
            FinishBath(tub);
            FinishCoffeeTable(items);
            var bed=Clone<BuildingItemDefinition>("hammock","palm-hammock");
            FinishHammock(bed);
            var tied=Clone<BuildingItemDefinition>("villa-window-curtain","tied-curtain");
            DressCurtain(tied,(BuildingItemDefinition)items.FindDefinition("villa-window-curtain"));

            foreach(var (id,species) in new[]{("climbing-monstera",VineSpecies.Monstera),("climbing-jade",VineSpecies.Jade),("flower-wall",VineSpecies.Garden)})
            {
                var pot=Clone<BuildingItemDefinition>("climbing-bougainvillea",id);
                var plant=Object.Instantiate(pot.prefab);
                plant.GetComponentInChildren<ClimbingVine>().species=species;
                pot.prefab=Save(plant,id);
            }
            for(int i=0;i<3;i++)
            {
                var bloom=Clone<BuildingItemDefinition>("blue-swim-ring",new[]{"water-lotus","water-plumeria","water-hibiscus"}[i]);
                bloom.itemType="floating-flower";
                bloom.tags=bloom.tags.Concat(new[]{"plant","lighting-and-plants"}).ToArray();
                bloom.prefab=Save(Flower(i,bloom.id),bloom.id);
                bloom.constructionPrice=25;
                Size(bloom,.5f,.5f,.5f,.5f);
            }
            foreach(var d in items.items.Concat(houses.items).Where(d=>AssetDatabase.GetAssetPath(d).StartsWith(Dir)))
                EditorUtility.SetDirty(d);
            EditorUtility.SetDirty(items);EditorUtility.SetDirty(houses);EditorUtility.SetDirty(gallery);
            CoastalIcons.Bake();
            AssetDatabase.SaveAssets();
            return "Added coastal workshop";
        }
        static void FinishStone(BoardwalkDefinition path)
        {
            var source=(BoardwalkDefinition)AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(
                "Assets/PearlTide/Data/BuildingItemCatalog.asset").FindDefinition("flagstone-path");
            const int resolution=256;
            var grain=new Texture2D(resolution,resolution,TextureFormat.RGBA32,true,true){name="Limestone flecks",wrapMode=TextureWrapMode.Repeat};
            var random=new System.Random(221);
            var pixels=new Color32[resolution*resolution];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%resolution)/(float)resolution,y=(i/resolution)/(float)resolution;
                float Noise(float freq)=>Mathf.Lerp(
                    Mathf.Lerp(Mathf.PerlinNoise(x*freq,y*freq),Mathf.PerlinNoise((x-1)*freq,y*freq),x),
                    Mathf.Lerp(Mathf.PerlinNoise(x*freq,(y-1)*freq),Mathf.PerlinNoise((x-1)*freq,(y-1)*freq),x),y);
                float v=.14f+.44f*Noise(5)+.35f*Noise(22)+(float)random.NextDouble()*.41f;
                if(random.NextDouble()<.024)v*=.56f;
                pixels[i]=new Color(v,v,v*.97f);
            }
            grain.SetPixels32(pixels);grain.Apply();
            var mat=new Material(source.flagstoneMaterial){name="Tumbled limestone"};
            mat.SetFloat("_VertexColorStrength",.54f);
            mat.SetColor("_BaseColor",new Color(.95f,.921f,.82f));
            mat.SetTexture("_BaseMap",Asset(grain,"Limestone flecks.asset"));
            path.flagstoneMaterial=Asset(mat,"Tumbled limestone.mat");
            EditorUtility.SetDirty(path);
        }

        static void FinishHammock(BuildingItemDefinition bed)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var source=(BuildingItemDefinition)catalog.FindDefinition("hammock");
            var sling=Object.Instantiate(source.prefab);
            sling.name=bed.id;
            var settings=new SerializedObject(sling.GetComponentInChildren<WalkHammock>());
            settings.FindProperty("ropeNet").boolValue=true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            bed.prefab=Save(sling,bed.id);
            bed.tags=source.tags.ToArray();
            EditorUtility.SetDirty(bed);
        }

        static void FinishCoffeeTable(BuildingItemCatalog items)
        {
            const string id="teak-coffee-table";
            var source=(BuildingItemDefinition)items.items.First(d=>d.id=="restaurant-table");
            var table=Object.Instantiate(source);
            table.name=table.id=id;
            table.displayNameKey="item."+id;
            var previous=items.items.FirstOrDefault(d=>d.id==id);
            if(previous)table.icon=previous.icon;
            table.itemType="coffee-table";
            table.tags=new[]{"indoor-furniture","outdoor-furniture"};
            table.shortcutTags=new[]{"room","terrace"};
            var obj=new GameObject(id);
            var top=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            top.name="Rim";
            top.transform.SetParent(obj.transform,false);
            top.transform.localScale=new Vector3(1.254f,.035f,1.254f);
            top.transform.localPosition=Vector3.up*.425f;
            Object.DestroyImmediate(top.GetComponent<Collider>());
            top.AddComponent<MeshCollider>().sharedMesh=top.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(top.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(top.GetComponent<MeshFilter>());
            ResortFurniture.FitCoffeeTable(obj);
            var leg=obj.AddComponent<CapsuleCollider>();
            leg.radius=.218f;
            leg.height=.44f;leg.center=Vector3.up*.22f;
            table.prefab=Save(obj,id);
            Size(table,1.254f,1.254f,1.25f,1.25f);
            var entry=Asset(table,id+".asset");
            if(!items.items.Contains(entry))items.items.Add(entry);
            EditorUtility.SetDirty(items);
        }

        public static void ConfigureBathOpening(GameObject go)
        {
            if(go.GetComponent<RuntimeNegativeSpace>())return;
            var cutter=go.AddComponent<RuntimeNegativeSpace>();
            cutter.floorOpening=cutter.cutSupportingDeck=true;
            var volume=new GameObject("Negative space trigger",typeof(BoxCollider));
            volume.layer=LayerMask.NameToLayer("Ignore Raycast");
            volume.transform.SetParent(go.transform,false);
            volume.transform.localRotation=Quaternion.Euler(90,0,0);
            cutter.volume=volume.GetComponent<BoxCollider>();
            cutter.volume.isTrigger=true;
            cutter.volume.center=new Vector3(0,0,-.299f);
            cutter.volume.size=new Vector3(2,1,.598f);
        }

        static void FinishBath(BuildingItemDefinition tub)
        {
            var go=new GameObject(tub.id,typeof(MeshRenderer),typeof(MeshFilter),typeof(MeshCollider),typeof(SoakingBath));
            var china=Paint("Glazed porcelain",new Color(.965f,.979f,.968f));
            china.SetFloat("_Smoothness",.47f);
            go.GetComponent<MeshRenderer>().sharedMaterials=new[]{china,Paint("Bath brass",new Color(.76f,.52f,.21f))};
            ConfigureBathOpening(go);
            tub.prefab=Save(go,tub.id);
            tub.itemType="bath";
            tub.tags=new[]{"indoor-furniture","pools-and-facilities"};
            var data=new SerializedObject(tub);
            var parts=data.FindProperty("initialParts");
            parts.arraySize=1;parts.GetArrayElementAtIndex(0).stringValue="bath";
            data.ApplyModifiedPropertiesWithoutUndo();
            Size(tub,2,1,2,1);
            Set(tub,"edgeProvider",null);
            EditorUtility.SetDirty(tub);
        }

        static Material Gauze()
        {
            var mat=Paint("Sea voile",new Color(.99f,.966f,.90f,1));
            mat.SetFloat("_Smoothness",.1f);
            mat.SetFloat("_Surface",0);
            mat.SetFloat("_ZWrite",1);
            mat.SetShaderPassEnabled("ShadowCaster",true);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void DressCurtain(BuildingItemDefinition tied,BuildingItemDefinition window)
        {
            var go=Object.Instantiate(window.prefab);
            go.name=tied.id;
            var linen=go.GetComponentInChildren<LinenWindowCurtains>();
            var so=new SerializedObject(linen);
            var filter=(MeshFilter)so.FindProperty("panels").objectReferenceValue;
            Mesh Sew(string label,int mode)
            {
                var cloth=new Mesh{name=label};
                Voile.Sew(cloth,4.27f,3.44f,mode,new Vector3(0,1.758f,-.305f));
                return Asset(cloth,label+".asset");
            }
            var open=Sew("Gathered curtain",2);
            Set(linen,"closedPanels",Sew("Loose curtain",3));
            Set(linen,"openPanels",open);
            filter.sharedMesh=open;
            filter.GetComponent<MeshCollider>().sharedMesh=open;
            filter.GetComponent<MeshRenderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(Dir+"Sea voile.mat")};
            tied.prefab=Save(go,tied.id);
            EditorUtility.SetDirty(tied);
        }

        static void PavilionFinishes(BuildingItemCatalog houses,HouseBlockDefinition plain)
        {
            houses.items.RemoveAll(d=>d.id=="house-block-cabana");
            Gauze();
            var ridge=(HouseBlockDefinition)houses.items.First(d=>d.id=="house-block-pavilion");
            var roofs=ridge.roofMaterials.Where(o=>o.id!="canvas"&&o.id!="trellis").ToList();
            var cloth=Paint("Canvas ivory",new Color(.99f,.937f,.79f));
            cloth.SetFloat("_Cull",2);
            var sail=new RoofMaterialOption{id="canvas",displayNameKey="finish.canvas",material=cloth,generatorId="canvas"};
            var slats=new RoofMaterialOption{id="trellis",displayNameKey="finish.trellis",material=roofs.First(o=>o.id=="wood").material,generatorId="trellis"};
            foreach(var d in houses.items.OfType<HouseBlockDefinition>().Where(d=>d.openPavilion))
            {
                d.finishes=plain.finishes;
                var list=roofs.ToList();
                if(d.pavilionRise==0)list.Insert(0,slats);
                if(d.roofShape==PearlTide.Presentation.BuildingGeometry.BuildingPartKind.AdjustableRidgeRoof)
                    list.Insert(0,sail);
                d.roofMaterials=list.Where(d.SupportsRoof).OrderByDescending(o=>o.id==(d.id=="house-block-pergola"?"wood":"thatch")).ToArray();
                EditorUtility.SetDirty(d);
            }
            EditorUtility.SetDirty(houses);

        }

        public static void RefreshFinishes()
        {
            var items=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var houses=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/HouseBlockCatalog.asset");
            FinishStone((BoardwalkDefinition)items.FindDefinition("garden-slabs"));
            FinishHammock((BuildingItemDefinition)items.FindDefinition("palm-hammock"));
            FinishBath((BuildingItemDefinition)items.FindDefinition("soaking-tub"));
            FinishCoffeeTable(items);
            PavilionFinishes(houses,(HouseBlockDefinition)houses.FindDefinition("house-block-plain"));
            DressCurtain((BuildingItemDefinition)items.FindDefinition("tied-curtain"),(BuildingItemDefinition)items.FindDefinition("villa-window-curtain"));
            int i=0;
            foreach(var id in new[]{"water-lotus","water-plumeria","water-hibiscus"})
            {
                var bloom=(BuildingItemDefinition)items.FindDefinition(id);
                bloom.prefab=Save(Flower(i++,id),id);
                EditorUtility.SetDirty(bloom);
            }
            PearlAuthoring.RefreshColonies();
            AssetDatabase.SaveAssets();
        }

        static GameObject Flower(int variant,string key)
        {
            var root=new GameObject(key);
            var go=new GameObject("Bloom",typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider));
            go.transform.SetParent(root.transform,false);
            var mesh=Asset(new WaterBloomMesh().Create(variant,key),key+"-mesh.asset");
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PearlTide/Prefabs/frangipani.prefab").GetComponent<MeshRenderer>().sharedMaterial;
            var box=go.GetComponent<BoxCollider>();box.size=mesh.bounds.size;box.center=mesh.bounds.center;
            var prop=root.AddComponent<WalkFloatingProp>();prop.hull=renderer;prop.submergedFraction=.085f;
            return root;
        }
    }
}
