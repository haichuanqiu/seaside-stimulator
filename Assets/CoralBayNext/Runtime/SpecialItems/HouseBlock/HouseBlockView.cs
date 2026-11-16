using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public enum HouseRoofShape { Hipped, Gable, Pyramid }
    // All generated geometry is disposable; only the two eave distances belong to the document.
    public sealed class HouseBlockView : MonoBehaviour
    {
        public bool fixedGeometry, terrace, flatRoof, openPavilion, openTop;
        public HouseRoofShape roofShape;
        public bool SupportsUpperFloor=>terrace||flatRoof&&!openTop;
        public float UpperSurfaceOffset=>terrace?.23f:0f;
        [System.NonSerialized] public int floorIndex;
        public float width=9, depth=7.8f, wallHeight=4.95f, wallBase=.26f, wallThickness=.16f, roofHeight=1.8f, sideEave=.5f;
        public Material wallMaterial, roofMaterial, timberMaterial, ropeMaterial;
        Transform walls, roof, fixedRoof;
        Vector3 fixedRoofScale;
        float parentBaseScaleY=1f;
        Mesh roofMesh;
        float front=float.NaN, back=float.NaN;
        void Awake(){if(!GetComponent<HouseRoomConnectivity>())gameObject.AddComponent<HouseRoomConnectivity>();if(fixedGeometry){fixedRoof=transform.Find("HouseRoof");if(fixedRoof)fixedRoofScale=fixedRoof.localScale;}}
        void LateUpdate()=>KeepRoofHeight();
        void KeepRoofHeight()
        {
            float factor=Mathf.Abs(transform.localScale.y);
            var parent=transform.parent;
            if(parent)factor*=Mathf.Abs(parent.localScale.y/Mathf.Max(.001f,parentBaseScaleY));
            float inverse=1f/Mathf.Max(.001f,factor);
            if(fixedRoof)fixedRoof.localScale=new Vector3(fixedRoofScale.x,fixedRoofScale.y*inverse,fixedRoofScale.z);
            if(roof){roof.localScale=new Vector3(1,inverse,1);roof.localPosition=new Vector3(0,(wallBase+wallHeight)*(1-inverse),0);}
        }
        public Vector3 Handle(int side,HouseBlockNode node) => new Vector3(0,wallBase+wallHeight,side*(depth*.5f+(side>0?node.frontEave:node.backEave)));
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
            if(transform.parent)parentBaseScaleY=Mathf.Max(.001f,Mathf.Abs(transform.parent.localScale.y));
            if(fixedGeometry){KeepRoofHeight();return;}
            EnsureWalls();
            if(front==node.frontEave&&back==node.backEave){KeepRoofHeight();return;}
            front=node.frontEave;back=node.backEave;
            if(roof){roof.gameObject.SetActive(false);Release(roof.gameObject);}if(roofMesh)Release(roofMesh);
            roof=Child(terrace?"Terrace":"Hipped roof");roof.gameObject.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Roof;
            float x=width/2+sideEave, near=-depth/2-back, far=depth/2+front, y=wallBase+wallHeight;
            if(flatRoof)
            {
                // The prefab's room ceiling closes the top; no additional roof or terrace is generated.
            }
            else if(terrace)
            {
                Box(roof,"Terrace slab",new Vector3(0,y+.1f,(near+far)/2),new Vector3(x*2,.2f,far-near),timberMaterial);
                // Separate planks and rails follow the extended perimeter, not the walls.
                for(float z=near;z<far-.001f;z+=.28f){float length=Mathf.Min(.27f,far-z);Box(roof,"Deck plank",new Vector3(0,y+.215f,z+length/2),new Vector3(x*2,.03f,length),timberMaterial);}
                Rail(new Vector3(-x,y+.23f,near),new Vector3(x,y+.23f,near));Rail(new Vector3(x,y+.23f,near),new Vector3(x,y+.23f,far));
                Rail(new Vector3(x,y+.23f,far),new Vector3(-x,y+.23f,far));Rail(new Vector3(-x,y+.23f,far),new Vector3(-x,y+.23f,near));
            }
            else
            {
                var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
                void Triangle(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);uv.Add(new Vector2(a.x,a.z));uv.Add(new Vector2(b.x,b.z));uv.Add(new Vector2(c.x,c.z));triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);}
                var a=new Vector3(-x,y,near);var b=new Vector3(-x,y,far);var c=new Vector3(x,y,far);var d=new Vector3(x,y,near);
                if(roofShape==HouseRoofShape.Gable)
                {
                    var nearPeak=new Vector3(0,y+roofHeight,near);var farPeak=new Vector3(0,y+roofHeight,far);
                    Triangle(a,b,farPeak);Triangle(a,farPeak,nearPeak);Triangle(d,nearPeak,farPeak);Triangle(d,farPeak,c);
                    Triangle(a,nearPeak,d);Triangle(b,c,farPeak);
                }
                else if(roofShape==HouseRoofShape.Pyramid)
                {
                    var peak=new Vector3(0,y+roofHeight,(near+far)*.5f);
                    Triangle(a,b,peak);Triangle(b,c,peak);Triangle(c,d,peak);Triangle(d,a,peak);
                }
                else
                {
                    float ridge=Mathf.Max(0,(width-depth)*.5f);var l=new Vector3(-ridge,y+roofHeight,0);var r=new Vector3(ridge,y+roofHeight,0);
                    Triangle(a,b,l);Triangle(b,c,r);Triangle(b,r,l);Triangle(c,d,r);Triangle(d,a,l);Triangle(d,l,r);
                }
                // Closed underside allows correct viewing and collision from inside.
                Triangle(a,d,c);Triangle(a,c,b);
                roofMesh=new Mesh{name="Derived house block roof"};roofMesh.SetVertices(vertices);roofMesh.SetUVs(0,uv);roofMesh.SetTriangles(triangles,0);roofMesh.RecalculateNormals();roofMesh.RecalculateBounds();
                roof.gameObject.AddComponent<MeshFilter>().sharedMesh=roofMesh;roof.gameObject.AddComponent<MeshRenderer>().sharedMaterial=roofMaterial;roof.gameObject.AddComponent<MeshCollider>().sharedMesh=roofMesh;
            }
            KeepRoofHeight();
        }
        Transform Child(string label){var t=new GameObject(label).transform;t.SetParent(transform,false);return t;}
        void Wall(string label,Vector3 position,Vector3 size,CutAxis axis){var go=Box(walls,label,position,size,wallMaterial);go.AddComponent<RuntimeCutSurface>().axis=axis;var part=go.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Wall;part.outwardNormal=axis==CutAxis.X?Vector3.right*Mathf.Sign(position.x):Vector3.forward*Mathf.Sign(position.z);}
        static GameObject Box(Transform parent,string label,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
        void Rail(Vector3 a,Vector3 b)
        {
            int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/1.5f));
            for(int i=0;i<=count;i++)
            {
                var p=Vector3.Lerp(a,b,(float)i/count);Box(roof,"Railing post",p+Vector3.up*.5f,new Vector3(.11f,1,.11f),timberMaterial);
                if(i==0)continue;var previous=Vector3.Lerp(a,b,(float)(i-1)/count);
                for(int row=0;row<2;row++)
                {
                    var go=new GameObject("Rope");go.transform.SetParent(roof,false);var line=go.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=ropeMaterial;line.widthMultiplier=.035f;line.positionCount=13;line.numCornerVertices=2;
                    for(int k=0;k<13;k++){float t=k/12f;line.SetPosition(k,Vector3.Lerp(previous,p,t)+Vector3.up*(.45f+row*.43f-.13f*4*t*(1-t)));}
                }
            }
        }
        static void Release(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
        void OnDestroy(){if(roofMesh)Release(roofMesh);}
    }
}


