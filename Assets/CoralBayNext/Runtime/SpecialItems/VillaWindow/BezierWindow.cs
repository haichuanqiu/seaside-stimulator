using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierWindow : MonoBehaviour, IBuildingItemViewPart
    {
        public Material glass,frame;
        static readonly PlatformOutline DefaultShape=PlatformOutline.Triangle();
        PlatformOutline current,committed;
        Vector2[] outline;
        Vector2[][] bands;
        Mesh pane;
        MeshCollider paneCollider;
        readonly List<Transform> rails=new();
        internal Vector2[] Outline=>outline ?? new[]{new Vector2(-1.6f,-1),new Vector2(1.6f,-1),new Vector2(0,1)};
        internal Vector2[][] Bands=>bands;
        void Awake()
        {
            pane=new Mesh{name="Bezier window glass"};
            gameObject.AddComponent<MeshFilter>().sharedMesh=pane;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=glass;
            paneCollider=gameObject.AddComponent<MeshCollider>();
            Apply(null);
        }
        public void ApplyItem(ItemNode item)=>Apply(item.platformOutline);
        internal void Apply(PlatformOutline shape,bool preview=false)
        {
            shape??=DefaultShape;
            if(!pane)return;
            if(PlatformOutline.SameShape(current,shape))
            {
                if(!preview && !PlatformOutline.SameShape(committed,shape))CommitGeometry(shape);
                return;
            }
            current=shape.Copy();
            var points=shape.WindowPoints();
            var outline=points.ToArray();
            var bands=HorizontalBands(points);
            var vertices=new List<Vector3>();var triangles=new List<int>();
            foreach(var band in bands)
            {
                int n=vertices.Count;
                foreach(var p in band)vertices.Add(p);
                if(band[0]!=band[1])triangles.AddRange(new[]{n,n+1,n+2});
                if(band[2]!=band[3])triangles.AddRange(new[]{n+1,n+3,n+2});
            }
            int frontCount=vertices.Count;
            vertices.AddRange(vertices.ToArray());
            var back=triangles.ToArray();
            for(int i=0;i<back.Length;i+=3)triangles.AddRange(new[]{frontCount+back[i+2],frontCount+back[i+1],frontCount+back[i]});
            paneCollider.sharedMesh=null;
            pane.Clear();pane.SetVertices(vertices);pane.SetTriangles(triangles,0);pane.RecalculateNormals();
            paneCollider.sharedMesh=pane;
            for(int i=0;i<outline.Length;i++)
            {
                if(i==rails.Count)
                {
                    var rail=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name="Window frame";rail.transform.SetParent(transform,false);
                    rail.GetComponent<MeshRenderer>().sharedMaterial=frame;
                    rails.Add(rail.transform);
                }
                Vector3 a=outline[i],b=outline[(i+1)%outline.Length];
                var bar=rails[i];bar.gameObject.SetActive(true);
                bar.localPosition=(a+b)*.5f;
                bar.localRotation=Quaternion.FromToRotation(Vector3.right,b-a);
                bar.localScale=new Vector3((b-a).magnitude+.055f,.095f,.22f);
            }
            for(int i=outline.Length;i<rails.Count;i++)rails[i].gameObject.SetActive(false);
            visualOutline=outline;
            visualBands=bands;
            if(!preview && !PlatformOutline.SameShape(committed,shape))CommitGeometry(shape);
        }
        Vector2[] visualOutline;
        Vector2[][] visualBands;
        void CommitGeometry(PlatformOutline shape)
        {
            committed=shape.Copy();
            outline=visualOutline;
            bands=visualBands;
            var cutter=GetComponent<RuntimeNegativeSpace>();
            var bounds=pane.bounds;
            cutter.volume.center=bounds.center;
            cutter.volume.size=new Vector3(bounds.size.x,bounds.size.y,cutter.volume.size.z);
            cutter.RefreshTarget();
            GetComponentInParent<HouseRoomConnectivity>()?.OpeningsChanged();
        }

        // Pair crossings in each horizontal strip so concave outlines can produce several panes per strip.
        static Vector2[][] HorizontalBands(List<Vector2> points)
        {
            var levels=points.Select(p=>p.y).Distinct().OrderBy(y=>y).ToArray();
            var result=new List<Vector2[]>();
            var crossings=new List<(float bottom,float top)>();
            for(int j=1;j<levels.Length;j++)
            {
                float low=levels[j-1],high=levels[j];
                crossings.Clear();
                for(int i=0;i<points.Count;i++)
                {
                    var a=points[i];var b=points[(i+1)%points.Count];
                    if(Mathf.Min(a.y,b.y)>low || Mathf.Max(a.y,b.y)<high)continue;
                    float X(float y)=>Mathf.Lerp(a.x,b.x,(y-a.y)/(b.y-a.y));
                    crossings.Add((X(low),X(high)));
                }
                crossings.Sort((a,b)=>(a.bottom+a.top).CompareTo(b.bottom+b.top));
                for(int i=1;i<crossings.Count;i+=2)
                {
                    var l=crossings[i-1];var r=crossings[i];
                    result.Add(new[]{new Vector2(l.bottom,low),new Vector2(r.bottom,low),new Vector2(l.top,high),new Vector2(r.top,high)});
                }
            }
            return result.ToArray();
        }
        void OnDestroy(){if(pane)Destroy(pane);}
    }
}
