using System.Collections.Generic;
using System.Linq;
using PearlClipperLib;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Pool meshes and water queries share a footprint in prefab-local metres.
    public sealed class CurvedPool : MonoBehaviour
    {
        internal static readonly Vector3 OutlineSize=new Vector3(6,1,4.5f);
        internal static readonly Vector3 OutlineOrigin=Vector3.up*.1f;
        public Transform Frame {get;private set;}
        public List<Vector2> Opening {get;private set;}
        Paths64 basin,outerFootprint;
        Rect footprintBounds;
        static readonly HashSet<CurvedPool> active=new();
        internal static int SupportRevision {get;private set;}
        Matrix4x4 lastPose;
        ArrivalIslandWorld islandWorld;
        Renderer ocean;
        MaterialPropertyBlock oceanProperties;
        void BindOcean()
        {
            if(!waterRenderer)return;
            if(!islandWorld)islandWorld=GetComponentInParent<ArrivalIslandWorld>();
            if(!ocean && islandWorld && islandWorld.SeaSurface is Component sea)ocean=sea.GetComponent<Renderer>();
            if(!ocean || !ocean.sharedMaterial)return;
            if(waterRenderer.sharedMaterial!=ocean.sharedMaterial)
                waterRenderer.sharedMaterial=ocean.sharedMaterial;
            oceanProperties??=new MaterialPropertyBlock();
            ocean.GetPropertyBlock(oceanProperties);
            oceanProperties.SetFloat("_WaveScale",0);
            oceanProperties.SetFloat("_SeaLevel",WaterHandle.y);
            oceanProperties.SetFloat("_HasSandElevation",0);
            oceanProperties.SetInt("_GWCutCount",0);
            waterRenderer.SetPropertyBlock(oceanProperties);
        }
        BeachExcavation beach;
        internal Path64 SandOutline => last;
        internal float SandBase => Bottom;
        internal float SandLip => PoolAssembly.Rim;
        void OnEnable()
        {
            active.Add(this);
            SupportRevision++;
            beach=GetComponentInParent<BeachExcavation>();
            if(beach)beach.Register(this);
        }
        void OnDisable()
        {
            if(beach)beach.Remove(this);
            active.Remove(this);
            SupportRevision++;
        }
        void LateUpdate()
        {
            if(last!=null && PlanScale(transform.lossyScale)!=lastPlanScale)Apply(lastShape);
            BindOcean();
            var pose=transform.localToWorldMatrix;
            if(lastPose!=pose){lastPose=pose;SupportRevision++;}
        }

        // Use the entire post cross-section, including posts that only graze a curved wall.
        internal static float CapPost(Transform deck,Matrix4x4 rest,Bounds bounds,float top)
        {
            float cap=top;
            foreach(var pool in active)
            {
                if(pool.gameObject.scene!=deck.gameObject.scene || pool.outerFootprint==null)continue;
                float underside=pool.transform.TransformPoint(Vector3.up*Bottom).y;
                if(underside>=cap)continue;
                var ceiling=Mathf.Max(pool.cutter.volume.bounds.max.y,pool.transform.TransformPoint(Vector3.up*PoolAssembly.Rim).y);
                if(top>ceiling && (!pool.cutter.Target || pool.cutter.Target.transform!=deck))continue;
                var matrix=pool.transform.worldToLocalMatrix*rest;
                Vector2 Corner(float x,float z)
                {
                    var p=matrix.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z));
                    return new Vector2(p.x,p.z);
                }
                var a=Corner(bounds.min.x,bounds.min.z);var b=Corner(bounds.max.x,bounds.min.z);
                var c=Corner(bounds.max.x,bounds.max.z);var d=Corner(bounds.min.x,bounds.max.z);
                var lo=Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d));
                var hi=Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d));
                if(!pool.footprintBounds.Overlaps(Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y)))continue;
                var footprint=RuntimeCutSurface.Path(new List<Vector2>{a,b,c,d});
                if(Clipper.Intersect(pool.outerFootprint,new Paths64{footprint},FillRule.NonZero).Count>0)cap=underside;
            }
            return cap;
        }

        WalkWater walk;
        Vector2 handleXZ;
        MeshRenderer waterRenderer;
        internal float WaterLevel {get;private set;}=PoolAssembly.DefaultWaterLevel;
        internal Vector3 WaterHandle=>transform.TransformPoint(new Vector3(handleXZ.x,WaterLevel,handleXZ.y));
        internal void SetWaterLevel(float level)
        {
            EnsureParts();
            WaterLevel=Mathf.Clamp(level,PoolAssembly.Floor,PoolAssembly.Rim);
            water.transform.localPosition=Vector3.up*(WaterLevel-PoolAssembly.DefaultWaterLevel);
            waterRenderer.enabled=walk.enabled=WaterLevel>PoolAssembly.Floor;
            var anchor=walk.transform.localPosition;
            anchor.y=WaterLevel;walk.transform.localPosition=anchor;
            walk.depth=WaterLevel-PoolAssembly.Floor+.1f;
        }
        MeshFilter floor,wall,water,overflowWall;
        PlatformOutline lastShape;
        Path64 last;
        Vector2 lastPlanScale;
        RuntimeNegativeSpace cutter;
        Vector3 initialSize,initialCenter;
        readonly List<Mesh> meshes=new();
        void Awake()=>EnsureParts();
        void EnsureParts()
        {
            if(Frame)return;
            var frame=new GameObject("Pool outline");Frame=frame.transform;Frame.SetParent(transform,false);
            Frame.localScale=OutlineSize;Frame.localPosition=OutlineOrigin;
            cutter=GetComponent<RuntimeNegativeSpace>();initialCenter=cutter.volume.center; initialSize=cutter.volume.size;
            walk=GetComponentInChildren<WalkWater>();walk.pool=this;
            floor=Part("Pool floor",true); wall=Part("Pool wall",true);water=Part("Pool water",false);
            overflowWall=Part("Pool wall",true);
            waterRenderer=water.GetComponent<MeshRenderer>();
        }
        internal void FinishTargets(out MeshRenderer bottom,out MeshRenderer rim)
        {
            EnsureParts();
            bottom=floor.GetComponent<MeshRenderer>();
            rim=wall.GetComponent<MeshRenderer>();
        }
        MeshFilter Part(string source,bool solid)
        {
            var preview=new GameObject("Curved "+source);preview.transform.SetParent(transform,false);
            var renderer=preview.AddComponent<MeshRenderer>();
            foreach(var filter in GetComponentsInChildren<MeshFilter>().Where(f=>f.name==source))
            {
                var original=filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterials=original.sharedMaterials;original.enabled=false;
                if(filter.TryGetComponent<Collider>(out var col)) col.enabled=false;
            }
            if(source=="Pool wall")
            {
                var face=renderer.sharedMaterial;
                renderer.sharedMaterials=new[]{face,face,face};
            }
            if(solid)preview.AddComponent<MeshCollider>();
            return preview.AddComponent<MeshFilter>();
        }
        const float Bottom=-1.325f, FloorTop=PoolAssembly.Floor;
        internal void Apply(PlatformOutline shape)
        {
            EnsureParts();
            var points=shape==null ? PlatformOutline.Rectangle().sides.Select(s=>s[0].point) : shape.Sample();
            var path=RuntimeCutSurface.Path(points.Select(p=>Vector2.Scale(p,new Vector2(6,4.5f))).ToList());
            var scale=PlanScale(transform.lossyScale);
            if(last!=null && scale==lastPlanScale && last.SequenceEqual(path) && PlatformOutline.SameShape(lastShape,shape))return;
            lastPlanScale=scale;
            lastShape=shape?.Copy();
            var outer=Clipper.Union(new Paths64{path},FillRule.NonZero);
            var metricOuter=ScalePaths(outer,scale);
            double rim=PoolAssembly.CopingWidth*100000d;
            var inset=Clipper.InflatePaths(metricOuter,-rim,JoinType.Miter,EndType.Polygon);
            while(inset.Count==0 && rim>1)
            {
                rim*=.5;
                inset=Clipper.InflatePaths(metricOuter,-rim,JoinType.Miter,EndType.Polygon);
            }
            basin=ScalePaths(inset,new Vector2(1f/scale.x,1f/scale.y));
            outerFootprint=outer;
            var bounds=Clipper.GetBounds(outer);
            footprintBounds=Rect.MinMaxRect(bounds.left/100000f,bounds.top/100000f,bounds.right/100000f,bounds.bottom/100000f);
            SupportRevision++;
            var ring=Clipper.Difference(outer,basin,FillRule.NonZero);
            ClearMeshes();
            // The floor meets the inside edge. Only the wall owns the pool's exterior faces.
            Set(floor,basin,Bottom,FloorTop);
            var overflowCuts=new Paths64();
            if(shape!=null)
                for(int side=0;side<shape.sides.Length;side++)
                    for(int span=0;span<shape.sides[side].Count;)
                    {
                        if(!shape.At(side,span).overflow){span++;continue;}
                        var line=new List<Vector2>();
                        do
                        {
                            for(int j=line.Count==0?0:1;j<=PlatformOutline.Samples;j++)
                                line.Add(Vector2.Scale(shape.Evaluate(side,span,j/(float)PlatformOutline.Samples),new Vector2(6*scale.x,4.5f*scale.y)));
                            span++;
                        }while(span<shape.sides[side].Count && shape.At(side,span).overflow);
                        // Leave a full coping tile at each end of the spillway.
                        void TrimEnd()
                        {
                            float remaining=.27f;
                            while(line.Count>1)
                            {
                                int k=line.Count-1;
                                float length=Vector2.Distance(line[k],line[k-1]);
                                if(length>remaining){line[k]=Vector2.MoveTowards(line[k],line[k-1],remaining);break;}
                                remaining-=length;line.RemoveAt(k);
                            }
                        }
                        TrimEnd();line.Reverse();TrimEnd();
                        if(line.Count>1)overflowCuts.AddRange(Clipper.InflatePaths(new Paths64{RuntimeCutSurface.Path(line)},31000,JoinType.Round,EndType.Butt));
                    }
            var lowRim=Clipper.Intersect(ring,ScalePaths(overflowCuts,new Vector2(1f/scale.x,1f/scale.y)),FillRule.NonZero);
            Set(wall,lowRim.Count==0?ring:Clipper.Difference(ring,lowRim,FillRule.NonZero),Bottom,PoolAssembly.Rim);
            Set(overflowWall,lowRim,Bottom,PoolAssembly.DefaultWaterLevel-.025f);

            Set(water,basin,.5f,PoolAssembly.DefaultWaterLevel);
            // Pick a top triangle inside the water even for concave outlines.
            var vertices=water.sharedMesh.vertices;
            var aim=footprintBounds.center+footprintBounds.size*.12f;
            float nearest=float.PositiveInfinity;
            for(int i=0;i+2<vertices.Length;i+=3)
            {
                if(vertices[i].y!=PoolAssembly.DefaultWaterLevel || vertices[i+1].y!=vertices[i].y || vertices[i+2].y!=vertices[i].y)continue;
                var center=(vertices[i]+vertices[i+1]+vertices[i+2])/3f;
                var point=new Vector2(center.x,center.z);
                float distance=(aim-point).sqrMagnitude;
                if(distance<nearest){nearest=distance;handleXZ=point;}
            }
            last=path;
            // End the cut 5 cm inside the outer rim, including around edited bends.
            var box=cutter.volume;
            var cut=DeckOpening(outer,path,scale);
            var toVolume=box.transform.worldToLocalMatrix*transform.localToWorldMatrix;
            Opening=cut.Select(p=>(Vector2)toVolume.MultiplyPoint3x4(
                new Vector3((float)(p.X/100000d),0,(float)(p.Y/100000d)))).ToList();
            var b=new Bounds(new Vector3(Opening[0].x,Opening[0].y,initialCenter.z),Vector3.zero);
            foreach(var v in Opening)b.Encapsulate(new Vector3(v.x,v.y,initialCenter.z));
            box.center=b.center;box.size=new Vector3(b.size.x,b.size.y,initialSize.z);
            cutter.RefreshTarget();
        }
        static Vector2 PlanScale(Vector3 scale) =>
            new Vector2(Mathf.Max(.001f,Mathf.Abs(scale.x)),Mathf.Max(.001f,Mathf.Abs(scale.z)));

        static Paths64 ScalePaths(Paths64 paths,Vector2 scale) => new Paths64(paths.Select(path=>
            new Path64(path.Select(p=>new Point64(p.X*(double)scale.x,p.Y*(double)scale.y)))));

        static Path64 DeckOpening(Paths64 outer,Path64 path,Vector2 scale)
        {
            var inset=Clipper.InflatePaths(ScalePaths(outer,scale),-5000,JoinType.Miter,EndType.Polygon);
            return inset.Count==1 ? ScalePaths(inset,new Vector2(1f/scale.x,1f/scale.y))[0] : path;
        }

        internal static IEnumerable<Vector2> DeckOpening(PlatformOutline shape,Vector3 scale)
        {
            var outline=(shape ?? PlatformOutline.Rectangle()).Sample();
            var path=RuntimeCutSurface.Path(outline.Select(p=>Vector2.Scale(p,new Vector2(OutlineSize.x,OutlineSize.z))).ToList());
            return DeckOpening(Clipper.Union(new Paths64{path},FillRule.NonZero),path,PlanScale(scale))
                .Select(p=>new Vector2((float)(p.X/100000d),(float)(p.Y/100000d)));
        }

        internal IEnumerable<Vector3> OpeningWorld()
        {
            foreach(var v in Opening)yield return cutter.volume.transform.TransformPoint(new Vector3(v.x,v.y,initialCenter.z));
        }
        void Set(MeshFilter filter,Paths64 path,float min,float max)
        {
            var mesh=RuntimeCutSurface.Extrude(path,min,max,CutAxis.Y,Vector3.up,filter.name,separateRingFaces:filter==wall || filter==overflowWall, sides:filter!=floor, innerBottom:filter==wall ? FloorTop : min);
            filter.sharedMesh=mesh;meshes.Add(mesh);
            if(filter.TryGetComponent<MeshCollider>(out var col)){col.sharedMesh=null;if(mesh.vertexCount>0)col.sharedMesh=mesh;}
        }
        internal bool Contains(Vector3 world)
        {
            var p=transform.InverseTransformPoint(world);
            return basin!=null && basin.Any(path=>Clipper.PointInPolygon(new Point64(p.x*100000.0,p.z*100000.0),path)!=PointInPolygonResult.IsOutside);
        }
        internal Vector3 Constrain(Vector3 origin,Vector3 target,float radius)
        {
            bool Fits(Vector3 p)=>Contains(p) && Contains(p+Vector3.right*radius) && Contains(p-Vector3.right*radius)
                && Contains(p+Vector3.forward*radius) && Contains(p-Vector3.forward*radius);
            if(Fits(target))return target;
            var a=origin;var b=target;
            for(int i=0;i<14;i++){var mid=(a+b)*.5f;if(Fits(mid))a=mid;else b=mid;}
            a.y=target.y;return a;
        }
        void ClearMeshes(){foreach(var mesh in meshes)Destroy(mesh);meshes.Clear();}
        void OnDestroy()=>ClearMeshes();
    }
}
