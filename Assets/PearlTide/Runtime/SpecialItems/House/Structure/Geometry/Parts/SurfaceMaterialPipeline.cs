using System;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // Material generators consume already-clipped part surfaces and produce
    // presentation geometry. They never change the structural solver result.
    internal interface ISurfaceMaterialGenerator
    {
        string Id { get; }
        BuildingPartResult Generate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core);
    }

    internal sealed class SurfaceMaterialPipeline
    {
        sealed class Entry { public BuildingPartResult Source, Result; public string Generator; }
        readonly Dictionary<string,ISurfaceMaterialGenerator> generators=new Dictionary<string,ISurfaceMaterialGenerator>();
        readonly Dictionary<string,Entry> cache=new Dictionary<string,Entry>();
        public SurfaceMaterialPipeline()
        {
            Register(new ThatchSurfaceGenerator());
            Register(new PavilionCover(false));
            Register(new PavilionCover(true));
            Register(new LaidRoofCourses(LaidRoofCourses.Finish.Clay));
            Register(new LaidRoofCourses(LaidRoofCourses.Finish.SplitWood));
            Register(new LaidRoofCourses(LaidRoofCourses.Finish.Slate));
            Register(new LaidRoofCourses(LaidRoofCourses.Finish.StandingSeam));
            Register(new LaidRoofCourses(LaidRoofCourses.Finish.FlatClay));
        }
        public void Register(ISurfaceMaterialGenerator generator)
        { if(generator==null||string.IsNullOrEmpty(generator.Id)||generators.ContainsKey(generator.Id))throw new InvalidOperationException("Invalid surface generator.");generators.Add(generator.Id,generator); }
        public ISurfaceMaterialGenerator Resolve(string id) => string.IsNullOrEmpty(id) ? null :
            generators.TryGetValue(id,out var generator) ? generator : throw new InvalidOperationException("Unknown surface generator: "+id);
        internal static BuildingPartResult Decorate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core,ISurfaceMaterialGenerator generator)
        {
            var skin=generator?.Generate(source,part,core) ?? source;
            if(generator is PavilionCover)return skin;
            if(part.Kind is not (BuildingPartKind.ConeRoof or BuildingPartKind.AdjustableRidgeRoof or BuildingPartKind.GableCover))return skin;
            if(generator==null)skin=RoofCover.Plain(source,part);
            return TimberEaves.Build(source,skin,part,core);
        }

        public BuildingGeometryResult Apply(BuildingGeometryResult geometry,IReadOnlyDictionary<string,string> selection,IReadOnlyList<BuildingPart> partsInput,CoreOccupancyData core)
        {
            var parts=new List<BuildingPartResult>();var alive=new HashSet<string>();
            foreach(var source in geometry.Parts)
            {
                alive.Add(source.PartId);selection.TryGetValue(source.PartId,out var id);
                var generator=Resolve(id);
                BuildingPart part=null;foreach(var input in partsInput)if(input.Id==source.PartId){part=input;break;}
                if(part==null)throw new InvalidOperationException("Missing material generator geometry: "+source.PartId);
                if(!cache.TryGetValue(source.PartId,out var entry)||!ReferenceEquals(entry.Source,source)||entry.Generator!=id)
                    cache[source.PartId]=entry=new Entry{Source=source,Generator=id,Result=Decorate(source,part,core,generator)};
                parts.Add(entry.Result);
            }
            var removed=new List<string>();foreach(var key in cache.Keys)if(!alive.Contains(key))removed.Add(key);foreach(var key in removed)cache.Remove(key);
            return new BuildingGeometryResult(geometry.Walls,geometry.FloorCeiling,parts);
        }
    }

    // Plain finishes and straw need continuous coverage above the projecting wall trim.
    // Use the same vertical offset across pitches, including adjoining roof batches.
    internal static class RoofCover
    {
        internal static readonly Vector3 Lift=Vector3.up*.16f;

        internal static BuildingPartResult Plain(BuildingPartResult source,BuildingPart part)
            =>new BuildingPartResult(source.PartId,Build(source,part,null),source.FloorIndex,
                new List<GeneratedSegment>(source.Segments),new List<GeneratedObject>(source.Objects),source.RadialEaves,source.Roof);

        internal static List<PlanarSurface> Build(BuildingPartResult source,BuildingPart part,string decoration)
        {
            var output=new List<PlanarSurface>(source.Surfaces);
            string material="roof:"+part.Id;
            for(int index=0;index<source.Surfaces.Count;index++)
            {
                var top=source.Surfaces[index];
                var plane=top.Plane;
                if(top.Kind!=SurfaceKind.Roof || top.MaterialId!=material || plane.Normal.y<.1f || top.Region.IsEmpty)continue;
                var raised=new PlaneData(plane.Origin+Lift,plane.AxisU,plane.AxisV,plane.Normal);
                if(decoration==null)
                    output[index]=new PlanarSurface(raised,top.Region,material,top.GroupId,top.FloorIndex,top.Kind,top.VertexColor);
                else
                    output.Add(new PlanarSurface(raised,top.Region,material,decoration,top.FloorIndex,SurfaceKind.RoofDecoration));
                // Close only the exposed rim down to the original wooden soffit.
                foreach(var loop in top.Region.CopyPaths())
                for(int i=0;i<loop.Count;i++)
                {
                    var a=plane.Unproject(GeometryMath.Vector(loop[i]));
                    var b=plane.Unproject(GeometryMath.Vector(loop[(i+1)%loop.Count]));
                    if(source.Roof!=null && !source.Roof.OnEave((a+b)*.5f) && source.Roof.Removed.Count==0)continue;
                    var n=Vector3.Cross(Vector3.down,b-a);
                    if(n.sqrMagnitude<1e-8f)continue;
                    output.Add(GeometryMath.Patch(new[]{a,b,b+Lift,a+Lift},n.normalized,
                        material,decoration??"Roof edge "+source.PartId,top.FloorIndex,SurfaceKind.RoofDecoration));
                }
            }
            return output;
        }
    }

    internal sealed class ThatchSurfaceGenerator : ISurfaceMaterialGenerator
    {
        public string Id=>"thatch";
        static Vector3 BedLift=>RoofCover.Lift;
        static float Random01(int seed)
        { unchecked { uint h=(uint)seed;h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;return (h&0xffffffu)/16777215f; } }
        static BuildingPartResult GenerateCone(BuildingPartResult source,BuildingPart part,CoreOccupancyData core)
        {
            var surfaces=RoofCover.Build(source,part,"Thatch "+source.PartId);
            int firstBlade=surfaces.Count;
            var rim=source.RadialEaves;
            var ends=new float[rim.Length];
            float perimeter=0;
            for(int i=0;i<rim.Length;i++)
            {
                perimeter+=Vector3.Distance(rim[i],rim[(i+1)%rim.Length]);
                ends[i]=perimeter;
            }
            float radius=part.WallOutline==null ? Vector3.Distance(part.Center,rim[0]) : perimeter/(2*Mathf.PI);
            var peak=part.Center+part.AxisY*part.RidgeHeight;
            Vector3 OnCone(float around,float radial,float lift)
            {
                float distance=Mathf.Repeat(around,perimeter);
                int facet=Array.BinarySearch(ends,distance);
                if(facet<0)facet=~facet;
                float start=facet==0?0:ends[facet-1];
                var eave=Vector3.Lerp(rim[facet],rim[(facet+1)%rim.Length],(distance-start)/(ends[facet]-start));
                return Vector3.LerpUnclamped(peak,eave,radial)+part.AxisY*lift;
            }
            void Triangle(Vector3 a,Vector3 b,Vector3 c,float ta,float tb,float tc,float shade)
            {
                var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<1e-10f)return;n.Normalize();
                if(Vector3.Dot(n,part.AxisY)<0){var swap=b;b=c;c=swap;var swapT=tb;tb=tc;tc=swapT;n=-n;}
                var ab=b-a;var ac=c-a;var cross=Vector3.Cross(ab,ac);
                var gradient=((tb-ta)*Vector3.Cross(ac,cross)+(tc-ta)*Vector3.Cross(cross,ab))/cross.sqrMagnitude;
                Color BladeColor(Vector3 point)=>new Color(shade,Mathf.Clamp01(ta+Vector3.Dot(point-a,gradient)),1f,1f);
                var patch=GeometryMath.Patch(new[]{a,b,c},n,"roof:"+part.Id,"Thatch "+part.Id,part.FloorIndex+1,SurfaceKind.RoofDecoration);
                var paths=core!=null?Clipper.Difference(patch.Region.CopyPaths(),core.RoofSection(patch.Plane,part),FillRule.NonZero):patch.Region.CopyPaths();
                surfaces.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(paths),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind,BladeColor));
            }
            const int layers=5;const float layerStep=1f/layers;
            float thickness=Mathf.Clamp(radius*.035f,.045f,.18f);
            for(int layer=0;layer<layers;layer++)
            {
                float outer=(layer+1f)/layers;bool isEave=layer==layers-1;
                float inner=Mathf.Max(.008f,layer/(float)layers-.065f);
                int count=Mathf.Clamp(Mathf.RoundToInt(perimeter*outer/(isEave?.18f:.22f)),24,isEave?320:160);float step=perimeter/count;
                for(int j=0;j<count;j++)
                {
                    int seed=layer*7381+j*193+71;float r0=Random01(seed),r1=Random01(seed+17),r2=Random01(seed+43);
                    float center=(j+.5f+(layer%2)*.5f+(r0-.5f)*.38f)*step,width=step*Mathf.Lerp(.55f,.78f,r1);
                    float angle=center*(2*Mathf.PI/perimeter),rowWave=Mathf.Sin(angle*3f+layer*2.17f)*layerStep*.12f;
                    float start=Mathf.Max(.008f,inner+rowWave+layerStep*Mathf.Lerp(-.22f,.22f,Random01(seed+83)));
                    float end=outer+rowWave+layerStep*Mathf.Lerp(-.38f,.48f,r2);
                    if(isEave)
                    {
                        // A shadowed undercourse closes the spaces between the
                        // overhanging palm bundles. Share endpoints at the seam.
                        Vector3 Hem(int k,bool tip)
                        {
                            float arc=k*step,phase=arc*2*Mathf.PI/perimeter;
                            if(!tip)return OnCone(arc,1,.065f);
                            float wave=.032f*Mathf.Sin(11*phase)+.021f*Mathf.Sin(23*phase+.6f)+.043f*(Random01(k%count+79)-.5f);
                            return OnCone(arc+.035f*Mathf.Sin(8*phase),1+.078f/Mathf.Max(1,radius),-.166f+wave);
                        }
                        var p=Hem(j,false);var q=Hem(j+1,false);var r=Hem(j,true);var s=Hem(j+1,true);
                        var root=OnCone(j*step,1,-.012f);var next=OnCone((j+1)*step,1,-.012f);
                        Triangle(root,next,p,0,0,.4f,.18f);Triangle(next,q,p,0,.4f,.4f,.18f);
                        Triangle(p,q,r,.4f,.4f,.18f,.18f);Triangle(q,s,r,.4f,.18f,.18f,.18f);
                        width*=1.22f;
                        end=1f+Mathf.Lerp(.15f,.34f,r2)/Mathf.Max(radius,1f);
                    }
                    float lift=thickness*Mathf.Lerp(.30f,.85f,Random01(seed+97));
                    float taperStart=Mathf.Lerp(.38f,.72f,Random01(seed+211));
                    if(isEave)taperStart=Mathf.Lerp(.64f,.76f,Random01(seed+211));
                    float tipWidth=isEave ? Mathf.Lerp(.09f,.42f,Random01(seed+233)) : Mathf.Lerp(.12f,.36f,Random01(seed+233));
                    float lean=(Random01(seed+127)-.5f)*step*.65f,curl=Random01(seed+151),bendStart=Mathf.Lerp(.40f,.72f,Random01(seed+173));
                    float droop=isEave ? lift*(1+curl*.35f)+.20f+.048f*Mathf.Sin(angle*13)+.16f*(Random01(seed+191)-.5f) : thickness*Mathf.Lerp(.05f,.65f,Random01(seed+191));
                    if(isEave)lean+=step*(.68f*Mathf.Sin(16*angle)+.55f*(r2-.5f));
                    Vector3 Ribbon(float t,float side)
                    {
                        // Keep the fourth of six divisions on the lip, so the
                        // bent hem stays the same depth as the roof is scaled.
                        float radial=Mathf.Lerp(start,end,t);
                        if(isEave)radial=t<=2f/3 ? Mathf.Lerp(start,1,t*1.5f) : Mathf.Lerp(1,end,t*3-2);
                        else radial+=Mathf.Pow(t,6f)*.009f*Mathf.Sin(seed*.71f+side*2.3f);
                        float taper=Mathf.Lerp(1f,tipWidth,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(taperStart,1f,t)));
                        float arch=lift*Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t*2.4f));float bend=Mathf.Clamp01((t-bendStart)/(1f-bendStart));
                        float unsupported=isEave?Mathf.Clamp01((radial-1f)/Mathf.Max(.001f,end-1f)):bend;
                        float height=.018f+arch+lift*curl*t*.35f-droop*unsupported*unsupported;
                        if(isEave)height+=side*(r1-.5f)*.09f*unsupported;
                        float across=center+lean*t*t+side*width*taper;
                        height+=lift*.06f*(1f-Mathf.Abs(side))*Mathf.Sin(t*Mathf.PI);
                        if(isEave&&radial>1f)radial-=(radial-1f)*.3f*unsupported*unsupported;
                        return OnCone(across,radial,height)+BedLift*(isEave?1f-unsupported*unsupported:1f);
                    }
                    int segments=isEave?6:3;float shade=Random01(seed+257);
                    for(int segment=0;segment<segments;segment++)
                    {
                        float t0=segment/(float)segments,t1=(segment+1f)/segments;
                        var a=Ribbon(t0,-1);var b=Ribbon(t0,1);var c=Ribbon(t1,-1);var d=Ribbon(t1,1);
                        Triangle(a,b,c,t0,t0,t1,shade);Triangle(b,d,c,t0,t1,t1,shade);
                        if(isEave && segment==segments-1 && r0>.21f)
                        {
                            // A second split on the hanging end only. Keep the
                            // spine shared so a gust never detaches the tip.
                            var tip=Vector3.Lerp(c,d,r2)+part.AxisY*(.095f*(r0-.58f))
                                +(b-a)*(.48f+.5f*r1);
                            Triangle(Vector3.Lerp(a,b,.52f),b,tip,t0,t0,1,.26f+.4f*shade);
                        }
                    }
                }
            }
            source.Roof?.TrimFinish(surfaces,firstBlade);
            return new BuildingPartResult(source.PartId,surfaces,source.FloorIndex,new List<GeneratedSegment>(source.Segments),new List<GeneratedObject>(source.Objects),roof:source.Roof);
        }
        static float Noise(int x,int y,int face)
        { unchecked { uint h=(uint)(x*73856093 ^ y*19349663 ^ face*83492791);h^=h>>16;h*=0x7feb352d;h^=h>>15;return (h&0xffffff)/16777215f; } }
        public BuildingPartResult Generate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core)
        {
            if(part.Kind==BuildingPartKind.ConeRoof && source.RadialEaves!=null)return GenerateCone(source,part,core);
            var output=RoofCover.Build(source,part,"Thatch "+source.PartId);int face=0;
            int firstBlade=output.Count;
            var fringeEdges=new HashSet<string>();
            bool OnSegment(Vector3 point,Vector3 start,Vector3 end)
            {
                var delta=end-start;float lengthSquared=delta.sqrMagnitude;if(lengthSquared<1e-8f)return false;
                float t=Vector3.Dot(point-start,delta)/lengthSquared;
                return t>=-.001f&&t<=1.001f&&(point-(start+Mathf.Clamp01(t)*delta)).sqrMagnitude<.0004f;
            }
            Vector2[] customEaves=null;
            if(part.Kind==BuildingPartKind.AdjustableRidgeRoof && (part.SupportHeight>0 || part.RidgeFrontInset<0 || part.RidgeBackInset<0 || part.WallOutline!=null || part.FrontExtension!=0 || part.BackExtension!=0 || part.LeftExtension!=0 || part.RightExtension!=0))
                customEaves=HousePlanGeometry.RidgeEaves(HousePlanGeometry.Walls(part),(part.Width-part.WallWidth)*.5f,
                    (part.Length-part.WallLength)*.5f,part.RidgeBackInset,part.RidgeFrontInset,part.LeftExtension,part.RightExtension,part.FrontExtension,part.BackExtension);
            bool RoofEdge(Vector3 a,Vector3 b)
            {
                if(part.Kind!=BuildingPartKind.AdjustableRidgeRoof && part.Kind!=BuildingPartKind.GableCover)
                    return Mathf.Abs(a.y-part.Center.y)<.02f&&Mathf.Abs(b.y-part.Center.y)<.02f;
                if(customEaves!=null)
                {
                    a.y=b.y=part.Center.y;
                    for(int i=0;i<customEaves.Length;i++)
                    {
                        var start=HousePlanGeometry.World(part,customEaves[i]);
                        var end=HousePlanGeometry.World(part,customEaves[(i+1)%customEaves.Length]);
                        if(OnSegment(a,start,end) && OnSegment(b,start,end))return true;
                    }
                    return false;
                }
                float x=part.Width*.5f,z=part.Length*.5f;
                Vector3 P(float px,float py,float pz)=>part.Center+part.AxisX*px+part.AxisY*py+part.AxisZ*pz;
                var leftNear=P(-x,0,-z);var rightNear=P(x,0,-z);var leftFar=P(-x,0,z);var rightFar=P(x,0,z);
                var near=P(0,part.RidgeHeight,-z+Mathf.Min(part.RidgeBackInset,part.Length));
                var far=P(0,part.RidgeHeight,z-Mathf.Min(part.RidgeFrontInset,part.Length));
                foreach(var edge in new[]{new[]{leftNear,leftFar},new[]{rightNear,rightFar},new[]{leftNear,near},new[]{rightNear,near},new[]{leftFar,far},new[]{rightFar,far}})
                    if(OnSegment(a,edge[0],edge[1])&&OnSegment(b,edge[0],edge[1]))return true;
                return false;
            }
            foreach(var surface in source.Surfaces)
            {
                // Only exposed upper roof patches; never decorate end walls,
                // underside faces, edge caps or balcony structures.
                if(surface.Kind!=SurfaceKind.Roof||surface.MaterialId != "roof:" + part.Id||surface.Plane.Normal.y<.1f||surface.Region.IsEmpty)continue;
                var paths=surface.Region.CopyPaths();float minX=float.MaxValue,maxX=float.MinValue,minY=float.MaxValue,maxY=float.MinValue;
                foreach(var path in paths)foreach(var point in path){var p=GeometryMath.Vector(point);minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);}
                // Align rows to slope; a horizontal patch uses its local frame.
                var down=Vector3.ProjectOnPlane(Vector3.down,surface.Plane.Normal);
                var along=down.sqrMagnitude>.0001f?new Vector2(Vector3.Dot(down.normalized,surface.Plane.AxisU),Vector3.Dot(down.normalized,surface.Plane.AxisV)):Vector2.up;
                var across=new Vector2(along.y,-along.x);float u0=float.MaxValue,u1=float.MinValue,v0=float.MaxValue,v1=float.MinValue;
                foreach(var path in paths)foreach(var point in path){var p=GeometryMath.Vector(point);float u=Vector2.Dot(p,across),v=Vector2.Dot(p,along);u0=Mathf.Min(u0,u);u1=Mathf.Max(u1,u);v0=Mathf.Min(v0,v);v1=Mathf.Max(v1,v);}
                const float spacing=.19f,rowStep=.55f;
                int columns=Mathf.Min(256,Mathf.CeilToInt((u1-u0)/spacing)+1),rows=Mathf.Min(64,Mathf.CeilToInt((v1-v0)/rowStep)+1);
                for(int row=0;row<rows;row++)for(int col=0;col<columns;col++)
                {
                    float random=Noise(col,row,face),u=u0+(col+.5f+(row%2)*.5f)*spacing,v=v0+row*rowStep;
                    float half=spacing*Mathf.Lerp(.43f,.53f,random),length=rowStep*Mathf.Lerp(1.05f,1.35f,Noise(col+11,row,face));
                    Vector2 P(float du,float dv)=>across*(u+du)+along*(v+dv);
                    var ribbon=new Path64{GeometryMath.Point(P(-half,0)),GeometryMath.Point(P(half,0)),GeometryMath.Point(P(half*.25f,length)),GeometryMath.Point(P(-half*.25f,length))};
                    var clipped=Clipper.Intersect(new Paths64{ribbon},paths,FillRule.NonZero);if(clipped.Count==0)continue;
                    var plane=new PlaneData(surface.Plane.Origin+BedLift+surface.Plane.Normal*(.015f+random*.025f),surface.Plane.AxisU,surface.Plane.AxisV,surface.Plane.Normal);
                    Color ColorAt(Vector3 world){float t=Vector2.Dot(plane.Project(world),along);return new Color(random,Mathf.Clamp01((t-v)/length),1,1);}
                    output.Add(new PlanarSurface(plane,new PolygonSet2D(clipped),surface.MaterialId,"Thatch "+source.PartId,surface.FloorIndex,SurfaceKind.RoofDecoration,ColorAt));
                }
                // Add curved, tapered strands at the physical eave, using the
                // already-clipped boundary rather than roof-shape-specific boxes.
                foreach(var loop in paths)
                {
                    if(Clipper.Area(loop)<=0)continue;
                    for(int edge=0;edge<loop.Count;edge++)
                    {
                        var a=surface.Plane.Unproject(GeometryMath.Vector(loop[edge]));
                        var b=surface.Plane.Unproject(GeometryMath.Vector(loop[(edge+1)%loop.Count]));
                        if(!RoofEdge(a,b))continue;
                        var delta=b-a;float edgeLength=delta.magnitude;if(edgeLength<.08f)continue;
                        string A(Vector3 p)=>$"{Mathf.RoundToInt(p.x*1000)},{Mathf.RoundToInt(p.y*1000)},{Mathf.RoundToInt(p.z*1000)}";
                        string ka=A(a),kb=A(b),edgeKey=string.CompareOrdinal(ka,kb)<0?ka+"|"+kb:kb+"|"+ka;
                        if(!fringeEdges.Add(edgeKey))continue;
                        var tangent=delta/edgeLength;var downhill=Vector3.Cross(tangent,surface.Plane.Normal);
                        var outward=(a+b)*.5f-part.Center;
                        if(Vector3.Dot(downhill,outward)<0)downhill=-downhill;
                        downhill.Normalize();int count=Mathf.Clamp(Mathf.CeilToInt(edgeLength/.20f),1,160);
                        for(int i=0;i<count;i++)
                        {
                            int seed=face*100003+edge*7381+i*193+71;
                            float random=Random01(seed),width=edgeLength/count*Mathf.Lerp(.34f,.49f,Random01(seed+17));
                            var origin=Vector3.Lerp(a,b,(i+.5f+(random-.5f)*.3f)/count);
                            float length=Mathf.Lerp(.23f,.35f,Random01(seed+43));
                            float droop=length*Mathf.Lerp(.65f,1.05f,Random01(seed+191));
                            Vector3 Ribbon(float t,float side)
                            {
                                float taper=Mathf.Lerp(1.24f,.76f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,t)));
                                float sag=droop*t*t;float lift=.025f+.035f*Mathf.Sin(t*Mathf.PI);
                                if(t==0)lift=-.008f;
                                return origin+BedLift*(1f-t*t)+tangent*(side*width*taper)+downhill*(length*t*.65f)+Vector3.down*sag+surface.Plane.Normal*lift;
                            }
                            void Triangle(Vector3 p,Vector3 q,Vector3 r,float t0,float t1,float t2)
                            {
                                var normal=Vector3.Cross(q-p,r-p);if(normal.sqrMagnitude<1e-10f)return;normal.Normalize();
                                if(Vector3.Dot(normal,surface.Plane.Normal)<0){var swap=q;q=r;r=swap;var st=t1;t1=t2;t2=st;normal=-normal;}
                                var ab=q-p;var ac=r-p;var cross=Vector3.Cross(ab,ac);
                                var gradient=((t1-t0)*Vector3.Cross(ac,cross)+(t2-t0)*Vector3.Cross(cross,ab))/cross.sqrMagnitude;
                                Color BladeColor(Vector3 point)=>new Color(random,Mathf.Clamp01(t0+Vector3.Dot(point-p,gradient)),1,1);
                                var patch=GeometryMath.Patch(new[]{p,q,r},normal,surface.MaterialId,"Thatch "+source.PartId,surface.FloorIndex,SurfaceKind.RoofDecoration);
                                var region=core!=null?Clipper.Difference(patch.Region.CopyPaths(),core.RoofSection(patch.Plane,part),FillRule.NonZero):patch.Region.CopyPaths();
                                if(region.Count>0)output.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind,BladeColor));
                            }
                            const int steps=6;
                            for(int step=0;step<steps;step++)
                            {
                                float t0=step/(float)steps,t1=(step+1f)/steps;
                                var p=Ribbon(t0,-1);var q=Ribbon(t0,1);var r=Ribbon(t1,-1);var s=Ribbon(t1,1);
                                Triangle(p,q,r,t0,t0,t1);Triangle(q,s,r,t0,t1,t1);
                            }
                        }
                    }
                }
                face++;
            }
            source.Roof?.TrimFinish(output,firstBlade);
            return new BuildingPartResult(source.PartId,output,source.FloorIndex,new List<GeneratedSegment>(source.Segments),new List<GeneratedObject>(source.Objects),roof:source.Roof);
        }
    }
}
