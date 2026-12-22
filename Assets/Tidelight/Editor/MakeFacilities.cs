using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Tidelight.Editor
{
    public static class MakeFacilities
    {
        const string Path="Assets/Tidelight/Resources/IslandFacilities/";
        static Material Paint(string hex)
        {
            var file=Path+hex+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(file);
            if(mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString("#"+hex,out var tint);
            mat.color=tint;mat.SetFloat("_Smoothness",.23f);
            AssetDatabase.CreateAsset(mat,file);return mat;
        }
        static GameObject Furniture(Kind k,Vector3 size)
        {
            var root=new GameObject(k.ToString());
            void Piece(float x,float y,float z,float w,float h,float d,string c,bool round=false)
            {
                var part=GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(root.transform,false);
                part.transform.localPosition=new Vector3(x,y,z);
                part.transform.localScale=new Vector3(w,round?h/2:h,d);
                part.GetComponent<Renderer>().sharedMaterial=Paint(c);
            }
            var oak="995C38";var ivory="FFE4B2";var jade="236660";var gold="E7AC56";
            float top=size.y;
            if(k==Kind.Counter||k==Kind.Marble)
            {
                bool stone=k==Kind.Marble;
                Piece(0,.51f,0,4.85f,.91f,.88f,stone?"768E92":oak);
                Piece(0,.08f,0,4.96f,.14f,.96f,jade);
                Piece(0,.96f,0,4.94f,.08f,.95f,gold);
                Piece(0,1.06f,0,5,.12f,1,stone?"EEE3D6":"C98856");
                for(int i=-9;i<=9;i++)Piece(i*.25f,.5f,0,.06f,.78f,.92f,stone?"BECBCD":"BC8051");
                Piece(0,.53f,0,1.2f,.55f,.96f,jade);
                Piece(0,.53f,0,.22f,.22f,1,gold);
                Piece(-1.7f,1.19f,0,.32f,.14f,.32f,gold,true);
                Piece(-1.7f,1.29f,0,.08f,.09f,.08f,ivory,true);
            }
            else if(k==Kind.Candle)
            {
                Piece(0,.025f,0,.34f,.05f,.34f,gold,true);
                Piece(0,.15f,0,.18f,.25f,.18f,ivory,true);
                Piece(0,.314f,0,.075f,.12f,.075f,"FF9128",true);
            }
            else if(k==Kind.Table||k==Kind.Dinner)
            {
                Piece(0,.37f,0,.21f,.74f,.21f,oak,true);
                Piece(0,.045f,0,.86f,.09f,.86f,jade,true);
                Piece(0,.72f,0,1.52f,.1f,1.52f,oak,true);
                Piece(0,.78f,0,1.55f,.035f,1.55f,ivory,true);
                Piece(0,.8f,0,.41f,.02f,1.49f,"DD775A");
                foreach(int i in new[]{-1,1})Piece(i*.48f,.815f,0,.34f,.035f,.34f,"FFF8E2",true);
                if(k==Kind.Dinner)
                {
                    Piece(0,.99f,0,.24f,.38f,.24f,gold,true);
                    foreach(int i in new[]{-1,1})Piece(1.25f*i,.48f,0,.6f,.1f,.6f,jade);
                }
            }
            else
            {
                var cloth=k==Kind.Rattan?"DA8550":jade;
                foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
                    Piece(i*.22f,(top-.08f)/2,j*.22f,.07f,top-.08f,.07f,oak);
                Piece(0,top-.06f,0,.62f,.12f,.62f,cloth);
                if(k!=Kind.Stool)
                {
                    foreach(int i in new[]{-1,1})Piece(.25f*i,.71f,-.27f,.07f,.58f,.07f,oak);
                    Piece(0,.95f,-.27f,.62f,.12f,.08f,cloth);
                    for(int i=-2;i<=2;i++)Piece(.09f*i,.76f,-.27f,.045f,.37f,.04f,gold);
                }
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Path+k+".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
        static Texture2D Icon(GameObject prefab)
        {
            var preview=new PreviewRenderUtility();
            try
            {
                preview.BeginStaticPreview(new Rect(0,0,192,192));
                var model=preview.InstantiatePrefabInScene(prefab);
                var bounds=new Bounds(Vector3.zero,Vector3.zero);
                foreach(var r in model.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
                var cam=preview.camera;
                cam.orthographic=true;cam.orthographicSize=bounds.extents.magnitude*.97f;
                cam.transform.position=bounds.center+new Vector3(3,5,8);
                cam.transform.LookAt(bounds.center);
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
                preview.lights[0].intensity=1.3f;preview.lights[0].transform.rotation=Quaternion.Euler(45,155,0);
                preview.lights[1].intensity=.65f;
                preview.Render(true);
                var tex=preview.EndStaticPreview();
                string file=Path+prefab.name+".png";
                System.IO.File.WriteAllBytes(file,tex.EncodeToPNG());Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(file);
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            finally{preview.Cleanup();}
        }
        [MenuItem("Tidelight/Link hotel furniture")]
        public static void Link()
        {
            var cat=AssetDatabase.LoadAssetAtPath<FacilityCatalog>(Path+"Catalog.asset");
            var items=new List<Furnishing>(cat.items);
            items.RemoveAll(f=>f.kind>Kind.Dinner);
            foreach(var item in items)item.modelScale=Vector3.one;
            cat.minDrop=.25f;cat.maxDrop=.35f;
            void Use(Kind k,string name,int cost,Vector3 size,Vector3 scale,string traits,
                Kind source=Kind.Home,string model=null,string icon=null,bool seat=false)
            {
                const string art="Assets/CoralBayNext/";
                var from=cat.Get(source)?.design;
                var prefab=from?.model??AssetDatabase.LoadAssetAtPath<GameObject>(art+"Prefabs/"+model+".prefab");
                var texture=from?.icon??AssetDatabase.LoadAssetAtPath<Texture2D>(art+"Art/UI/ItemThumbnails/"+icon+".png");
                if(!prefab||!texture)throw new InvalidOperationException(name);
                items.Add(new Furnishing{kind=k,size=size,modelScale=scale,tags=traits.Split(' '),sit=seat,
                    design=new Design{label=name,cost=cost,scale=1,model=prefab,icon=texture}});
            }
            Use(Kind.Bed,"海风床",180,new(1.73f,.75f,2.02f),Vector3.one*.72f,"Bed.Double Wood",model:"Bed",icon:"bed");
            Use(Kind.BlueBed,"蓝色双人床",210,new(1.73f,.75f,2.02f),Vector3.one*.72f,"Bed.Double Wood Blue",model:"BlueBed",icon:"bed-blue");
            Use(Kind.Lantern,"壁灯",40,new(.32f,.6f,.35f),Vector3.one*1.5f,"Light.Wall",model:"wall-lantern",icon:"wall-lantern");
            Use(Kind.Counter2,"短柜台 · 2 米",75,new(2,1.12f,1),new(.4f,1,1),"Table.Counter Wood",Kind.Counter);
            Use(Kind.Counter3,"长柜台 · 3 米",105,new(3,1.12f,1),new(.6f,1,1),"Table.Counter Stone",Kind.Marble);
            Use(Kind.LowTable,"矮餐桌",90,new(1.55f,.35f,1.55f),new(1,.4375f,1),"Table.Dining Wood",Kind.Table);
            Use(Kind.TallTable,"高餐桌",135,new(1.55f,1.05f,1.55f),new(1,1.3125f,1),"Table.Dining Wood",Kind.Table);
            Use(Kind.Cushion,"软坐垫",30,new(.62f,.05f,.62f),new(1,.067f,1),"Chair.Cushion Cloth",Kind.Stool,seat:true);
            cat.items=items.ToArray();
            cat.bed=new ItemRequirement{example=Kind.Bed,all=new[]{"Bed"},any=new string[0],none=new string[0]};
            cat.lamp=new ItemRequirement{example=Kind.Lantern,all=new[]{"Light.Wall"},any=new string[0],none=new string[0]};
            EditorUtility.SetDirty(cat);AssetDatabase.SaveAssetIfDirty(cat);
        }
        public static void Bake()
        {
            System.IO.Directory.CreateDirectory(Path);AssetDatabase.Refresh();
            var cat=ScriptableObject.CreateInstance<FacilityCatalog>();
            var items=new List<Furnishing>();
            void Add(Kind kind,string label,int cost,float x,float y,float z,string tags,bool sit=false)
            {
                var size=new Vector3(x,y,z);
                var model=Furniture(kind,size);
                items.Add(new Furnishing{kind=kind,size=size,tags=tags.Split(' '),sit=sit,
                    design=new Design{label=label,model=model,scale=1,cost=cost,icon=Icon(model)}});
            }
            Add(Kind.Counter,"木制前台",180,5,1.12f,1,"Table.Counter Wood.Oak");
            Add(Kind.Marble,"石制前台",220,5,1.12f,1,"Table.Counter Stone.Marble");
            Add(Kind.Table,"海风餐桌",120,1.55f,.8f,1.55f,"Table.Dining Wood");
            Add(Kind.Dining,"青木椅",50,.62f,.48f,.62f,"Chair.Dining Wood Color.Teal",true);
            Add(Kind.Rattan,"藤编椅",60,.62f,.5f,.62f,"Chair.Rattan Rattan Color.Amber",true);
            Add(Kind.Stool,"高脚凳",45,.62f,.75f,.62f,"Chair.Stool Wood",true);
            Add(Kind.Candle,"贝壳烛台",30,.34f,.38f,.34f,"Light.Candle",false);
            Add(Kind.Dinner,"晚餐蓝图",0,4,.1f,3,"Plan");
            cat.items=items.ToArray();
            ItemRequirement Rule(Kind k,string tag)=>new ItemRequirement{example=k,all=new[]{tag},any=new string[0],none=new string[0]};
            cat.reception=Rule(Kind.Counter,"Table");cat.reception.minLength=5;
            cat.reception.any=new[]{"Wood","Stone"};
            cat.table=Rule(Kind.Table,"Table.Dining");
            cat.seat=Rule(Kind.Dining,"Chair");cat.seat.sit=true;
            cat.candle=Rule(Kind.Candle,"Light");cat.candle.exact=true;
            var ghost=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ghost.SetFloat("_Surface",1);ghost.SetFloat("_SrcBlend",5);ghost.SetFloat("_DstBlend",10);
            ghost.SetFloat("_ZWrite",0);ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghost.renderQueue=3000;ghost.color=new Color(.4f,1,.94f,.34f);
            AssetDatabase.CreateAsset(ghost,Path+"Ghost.mat");cat.ghost=ghost;
            AssetDatabase.CreateAsset(cat,Path+"Catalog.asset");AssetDatabase.SaveAssets();Link();
        }
    }
}