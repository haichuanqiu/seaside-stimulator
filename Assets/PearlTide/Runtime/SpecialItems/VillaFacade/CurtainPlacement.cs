using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class CurtainPlacement
    {
        readonly BuildingSession session;
        readonly Func<string, BuildingDefinition> definitionFor;

        public CurtainPlacement(BuildingSession session, Func<string, BuildingDefinition> definitionFor)
        {
            this.session = session;
            this.definitionFor = definitionFor;
        }

        // A fitted curtain is always a normal floor item. Its rail can belong to
        // a window or to an opening between two pavilion posts.
        internal readonly struct Fit
        {
            public readonly string host,parent;
            public readonly int side;
            public readonly Vector3 position,size;
            public readonly float yaw;
            public Fit(string host,string parent,int side,Vector3 position,Vector3 size,float yaw)
            {
                this.host=host;this.parent=parent;this.side=side;
                this.position=position;this.size=size;this.yaw=Mathf.Repeat(yaw,360);
            }
            public void Apply(ItemNode item)
            {
                var attachment=item.RequirePart<CurtainPart>();
                attachment.windowId=host;
                attachment.baySide=side;
                item.parentId=parent;
                item.transform.position=position;
                item.transform.yaw=yaw;
                item.dimensions=size/item.transform.scale;
            }
        }

        static bool Matches(HouseBlockNode block,HouseFloorNode floor) =>
            floor!=null && block.parentId==floor.parentId &&
            block.floorIndex==Mathf.Max(0,floor.index);

        static int Bays(Vector2[] outline)=>outline?.Length??10;

        static bool Bay(CurtainFixtureDefinition fabric,HouseBlockDefinition d,HouseBlockNode block,
            Vector2[] outline,string parent,int side,out Fit fit,out Vector3 center,out Vector3 normal,out Vector2 half)
        {
            fit=default;center=normal=default;half=default;
            if(!d || !d.openPavilion || side<0 || side>=Bays(outline) ||
                !fabric || fabric.curtainRailWidth<=0 || fabric.curtainDrop<=0)return false;

            // Work between the actual posts, including the extra pair beneath
            // each projecting wing. Extensions are in unscaled house metres.
            var scale=block.dimensions;
            float width=d.width*scale.x,depth=d.depth*scale.z;
            Vector2 a,b;
            if(outline!=null)
            {
                var span=new Vector2(width,depth);
                Vector2 Point(int i)=>Vector2.Scale(span,outline[i%outline.Length]);
                bool HasPost(int i)=>BuildingGeometry.BuildingPartSolver.NeedsPost(
                    (Point(i)-Point(i+outline.Length-1)).normalized,(Point(i+1)-Point(i)).normalized);
                if(!HasPost(side))return false;
                int end=side+1;
                while(end<side+outline.Length && !HasPost(end))end++;
                a=Point(side);
                b=Point(end);
            }
            else if(side<4)
            {
                outline=HouseFootprint.Rectangle;
                int start=(6-side)%4;
                a=Vector2.Scale(new Vector2(width,depth),outline[start]);
                b=Vector2.Scale(new Vector2(width,depth),outline[(start+1)%4]);
            }
            else
            {
                if(d.pavilionRise<=0 || d.roofShape!=BuildingGeometry.BuildingPartKind.AdjustableRidgeRoof)return false;
                bool right=side>=7;
                float reach=BuildingGeometry.BuildingPartSolver.WingReach(block.ridgeOverhang+(right?block.rightExtension:block.leftExtension));
                if(reach<=0)return false;
                float x=(right?1:-1)*width*.5f;
                float outer=x+(right?reach:-reach);
                int section=(side-4)%3;
                float z=(section==2?-1:1)*depth*.5f;
                a=new Vector2(outer,z);
                b=section==0?new Vector2(outer,-z):new Vector2(x,z);
                if(right==(section!=1))(a,b)=(b,a);
            }

            float unit=block.transform.scale;
            float drop=(d.wallHeight*scale.y-BuildingGeometry.BuildingPartSolver.PavilionBeamBottom-.07f)*unit;
            float length=((b-a).magnitude-BuildingGeometry.BuildingPartSolver.PostWidth+.025f)*unit;
            if(drop<.3f || length<.3f)return false;
            var rot=Quaternion.Euler(0,block.transform.yaw,0);
            normal=rot*new Vector3(b.y-a.y,0,a.x-b.x).normalized;
            half=new Vector2(length,drop)*.5f;
            center=block.GroundPosition+rot*new Vector3(a.x+b.x,0,a.y+b.y)*(.5f*unit)+Vector3.up*(.07f*unit+half.y);
            var size=new Vector3(length/fabric.curtainRailWidth,drop/fabric.curtainDrop,unit);
            var rail=center+Vector3.up*half.y;
            float yaw=Mathf.Atan2(-normal.x,-normal.z)*Mathf.Rad2Deg;
            var position=rail-Quaternion.Euler(0,yaw,0)*Vector3.Scale(fabric.curtainRailCenter,size);
            fit=new Fit(block.id,parent,side,position,size,yaw);
            return true;
        }

        internal bool Aim(Ray ray,RaycastHit hit,BuildingDefinition definition,string scope,out Fit result)
        {
            result=default;
            if(definition is not CurtainFixtureDefinition fabric || !fabric.Includes<CurtainPart>())return false;
            var doc=session.Document;
            var floor=doc.Find(scope) as HouseFloorNode;
            var view=hit.collider?hit.collider.GetComponentInParent<NodeView>():null;
            float limit=hit.collider?hit.distance+.22f:2000;
            if(view && doc.Find(view.Id) is ItemNode window &&
                TryCurtainFit(fabric,definitionFor(window.itemId),window,out var pos,out var size))
            {
                result=new Fit(window.id,window.parentId,-1,pos,size,window.transform.yaw);
                limit=hit.distance;
            }
            float nearest=.48f;
            foreach(var node in doc.nodes)
            {
                if(node is not HouseBlockNode block || floor!=null && !Matches(block,floor) ||
                    definitionFor(block.definitionId) is not HouseBlockDefinition {openPavilion:true} d)continue;
                var level=doc.Children(block.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==block.floorIndex);
                if(level==null)continue;
                var outline=HouseFootprint.RoofOutline(block.footprint);
                for(int i=0;i<Bays(outline);i++)
                {
                    if(!Bay(fabric,d,block,outline,level.id,i,out var fit,out var center,out var normal,out var half))continue;
                    var plane=new Plane(normal,center);
                    var tangent=Vector3.Cross(Vector3.up,normal);
                    bool Across(Vector3 delta)=>Mathf.Abs(Vector3.Dot(delta,tangent))<=half.x+.13f;
                    if(plane.Raycast(ray,out float t) && t<limit && Mathf.Abs(ray.GetPoint(t).y-center.y)<=half.y+.22f &&
                        Across(ray.GetPoint(t)-center))
                    {
                        result=fit;limit=t;nearest=0;
                    }
                    // In a steep overhead view the pointer can land on the beam or
                    // on the deck immediately below the rail instead of crossing it.
                    else if(nearest>0 && hit.collider && Mathf.Abs(hit.point.y-center.y)<=half.y+.46f &&
                        Mathf.Abs(plane.GetDistanceToPoint(hit.point))<nearest && Across(hit.point-center) &&
                        (result.host==null || result.side>=0))
                    {
                        nearest=Mathf.Abs(plane.GetDistanceToPoint(hit.point));
                        result=fit;
                    }
                }
            }
            return result.host!=null;
        }

        internal static bool IsCurtainHost(BuildingDefinition d) =>
            d is CurtainFixtureDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } && !((CurtainFixtureDefinition)d).Includes<CurtainPart>();

        internal static bool TryCurtainFit(BuildingDefinition fabric, BuildingDefinition host, ItemNode window,
            out Vector3 position, out Vector3 size)
        {
            position = window.transform.position;
            size = window.dimensions * window.transform.scale;
            if (!IsCurtainHost(host) || fabric is not CurtainFixtureDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } source)
                return false;
            var target = (CurtainFixtureDefinition)host;
            var rail = Vector3.Scale(size,target.curtainRailCenter);
            size.x *= target.curtainRailWidth / source.curtainRailWidth;
            size.y *= target.curtainDrop / source.curtainDrop;
            position += Quaternion.Euler(0,window.transform.yaw,0) * (rail - Vector3.Scale(size,source.curtainRailCenter));
            return true;
        }

        bool FindFit(BuildingDocument doc,ItemNode item,BuildingNode host,int side,out Fit fit)
        {
            fit=default;
            if(definitionFor(item.itemId) is not CurtainFixtureDefinition fabric)return false;
            if(host is HouseBlockNode block)
            {
                var floor=doc.Find(item.parentId) as HouseFloorNode;
                if(!Matches(block,floor))return false;
                return Bay(fabric,definitionFor(block.definitionId) as HouseBlockDefinition,block,
                    HouseFootprint.RoofOutline(block.footprint),floor.id,side,out fit,out _,out _,out _);
            }
            if(host is not ItemNode window || !TryCurtainFit(fabric,definitionFor(window.itemId),window,
                out var position,out var size))return false;
            fit=new Fit(window.id,window.parentId,-1,position,size,window.transform.yaw);
            return true;
        }

        internal void FitCurtain(ItemNode curtain,ItemNode window)
        {
            if(FindFit(session.Document,curtain,window,-1,out var fit))fit.Apply(curtain);
        }

        internal void SnapCurtain(BuildingDocument doc,ItemNode curtain,Vector3 freeSize)
        {
            Fit best=default;
            float distance=.35f*.35f;
            foreach(var node in doc.nodes)
            {
                if(node is ItemNode)
                {
                    if(node.parentId!=curtain.parentId || node.id==curtain.id)continue;
                }
                else if(node is not HouseBlockNode)continue;
                int count=1;
                if(node is HouseBlockNode block)
                {
                    if(definitionFor(block.definitionId) is not HouseBlockDefinition {openPavilion:true})continue;
                    count=Bays(HouseFootprint.RoofOutline(block.footprint));
                }
                for(int i=0;i<count;i++)
                {
                    if(!FindFit(doc,curtain,node,i,out var fit))continue;
                    float d=(fit.position-curtain.transform.position).sqrMagnitude;
                    if(d>=distance)continue;
                    distance=d;best=fit;
                }
            }
            if(best.host==null)return;
            curtain.RequirePart<CurtainPart>().freeDimensions=freeSize;
            best.Apply(curtain);
        }

        internal void ResolveCurtains(BuildingDocument doc)
        {
            foreach(var curtain in doc.nodes.OfType<ItemNode>())
            {
                if(curtain.Get<CurtainPart>() is not {} part)continue;
                var old=session.Document.Find(curtain.id) as ItemNode;
                bool moved=old!=null && (old.transform.position!=curtain.transform.position || old.parentId!=curtain.parentId);
                if(part.windowId is {} id)
                {
                    if(FindFit(doc,curtain,doc.Find(id),part.baySide,out var fit) &&
                        (!moved || fit.parent==curtain.parentId && (fit.position-curtain.transform.position).sqrMagnitude<=.25f))
                    {
                        fit.Apply(curtain);
                        continue;
                    }
                    part.Release(curtain);
                }
                if(moved)SnapCurtain(doc,curtain,curtain.dimensions);
            }
        }
    }
}
