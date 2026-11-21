using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Parameter source and overlapping edit previews. Final geometry belongs to the building pipeline.
    public sealed class HouseBlockView : MonoBehaviour
    {
        public bool fixedGeometry, terrace, flatRoof, openPavilion, openTop;
        public bool SupportsUpperFloor=>terrace||flatRoof&&!openTop;
        public float UpperSurfaceOffset=>terrace?.23f:0f;
        [System.NonSerialized] public int floorIndex;
        public float width=9, depth=7.8f, wallHeight=4.95f, wallBase=.26f, wallThickness=.1f, roofHeight=1.8f, sideEave=.5f;
        public Material wallMaterial, roofMaterial, timberMaterial, ropeMaterial;

        internal string DefinitionId { get; set; }
        internal HouseBlockDefinition Definition { get; set; }
        internal RoofMaterialOption SelectedRoofMaterial { get; private set; }
        internal float BalconyExtension { get; private set; }
        internal float RidgeFrontInset { get; private set; }
        internal float RidgeBackInset { get; private set; }
        internal float ConeHeightMultiplier { get; private set; }=3f;
        Transform walls;

        void Awake()
        {
            GetHorizontalSurface("Room Floor");
            GetHorizontalSurface("Room Ceiling");
        }

        internal RuntimeCutSurface GetHorizontalSurface(string objectName)
        {
            var target = transform.Find(objectName);
            if (!target || !target.GetComponent<BoxCollider>() ||
                !target.GetComponent<MeshFilter>() || !target.GetComponent<MeshRenderer>()) return null;
            if (!target.TryGetComponent<RuntimeCutSurface>(out var surface))
            {
                surface = target.gameObject.AddComponent<RuntimeCutSurface>();
                surface.axis = CutAxis.Y;
            }
            return surface;
        }
        public Vector3 Handle(int side,HouseBlockNode node)
        {
            if(DefinitionId=="house-block-cone")return new Vector3(0,wallBase+wallHeight+roofHeight*node.coneHeightMultiplier,0);
            if(DefinitionId=="house-block-ridge")return new Vector3(0,wallBase+wallHeight+roofHeight,side*(depth*.5f+sideEave-(side>0?node.frontEave:node.backEave)));
            var balcony=DefinitionId=="house-block-balcony";
            var house=balcony?GetComponentInParent<HouseRoomConnectivity>():null;
            float outer=house?house.wallThickness/Mathf.Max(.0001f,transform.lossyScale.z):0;
            return new Vector3(0,wallBase+wallHeight+(balcony?.1f/Mathf.Max(.0001f,Mathf.Abs(transform.lossyScale.y)):0),side*(depth*.5f+outer+(side>0?node.frontEave:node.backEave)));
        }
        internal void BuildCore(HouseBlockDefinition template)
        {

            width = template.width;
            depth = template.depth;
            wallHeight = template.wallHeight;
            wallBase = template.wallBase;
            wallThickness = .1f;
            wallMaterial = Resources.Load<Material>("Materials/HouseWall");
            timberMaterial = Resources.Load<Material>("Materials/HouseTimber");
            roofMaterial = Resources.Load<Material>("Materials/ConeThatchRoof");
            flatRoof = template.flatRoof; openTop = false; openPavilion = false;
            EnsureWalls();

            const float slab = .12f;
            var size = new Vector3(width + wallThickness, slab, depth + wallThickness);
            var floor = Box(transform, "Room Floor", Vector3.up * (wallBase + .1f - slab * .5f), size, wallMaterial);
            floor.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            var ceiling = Box(transform, "Room Ceiling", Vector3.up * (wallBase + wallHeight - .2f + slab * .5f), size, wallMaterial);
            ceiling.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            ceiling.AddComponent<HouseVisualPart>().kind = HouseVisualPartKind.Roof;

        }

        public void EnsureWalls()
        {
            if(fixedGeometry)return;
            if(!walls)
            {
                walls=Child("Walls");
                if(openPavilion)
                {
                    foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})
                    {
                        var post=Box(walls,"Pavilion post",new Vector3(sx*(width*.5f-.12f),wallBase+wallHeight*.5f,sz*(depth*.5f-.12f)),new Vector3(.24f,wallHeight,.24f),timberMaterial);
                        post.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Support;
                    }
                }
                else
                {
                Wall("West",new Vector3(-width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("East",new Vector3(width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("North",new Vector3(0,wallBase+wallHeight/2,depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);
                Wall("South",new Vector3(0,wallBase+wallHeight/2,-depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);
                }
            }
        }
        public void Sync(HouseBlockNode node)
        {
            SelectedRoofMaterial=Definition?Definition.RoofMaterial(node.roofMaterialId):null;
            BalconyExtension=node.frontEave;
            ConeHeightMultiplier=node.coneHeightMultiplier;
            RidgeFrontInset=node.frontEave;RidgeBackInset=node.backEave;
            EnsureWalls();
            float inverseY=1f/Mathf.Max(.0001f,Mathf.Abs(transform.lossyScale.y));
            var floor=transform.Find("Room Floor");var ceiling=transform.Find("Room Ceiling");
            if(floor)floor.localPosition=Vector3.up*(wallBase+.1f*inverseY-floor.localScale.y*.5f);
            if(ceiling)ceiling.localPosition=Vector3.up*(wallBase+wallHeight-.2f*inverseY+ceiling.localScale.y*.5f);
        }
        Transform Child(string label){var t=new GameObject(label).transform;t.SetParent(transform,false);return t;}
        void Wall(string label,Vector3 position,Vector3 size,CutAxis axis){var go=Box(walls,label,position,size,wallMaterial);go.AddComponent<RuntimeCutSurface>().axis=axis;var part=go.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Wall;part.outwardNormal=axis==CutAxis.X?Vector3.right*Mathf.Sign(position.x):Vector3.forward*Mathf.Sign(position.z);}
        static GameObject Box(Transform parent,string label,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
    }
}


