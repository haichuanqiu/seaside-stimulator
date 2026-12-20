using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Wall fixtures use the same wall bounds for placement and interactive manipulation.
    public static class HouseWallPlacement
    {
        public static bool TryFindWall(IslandBuildingEditor owner,ItemNode item,Transform root,out HouseVisualPart wall)
        {
            wall=null;if(owner.Session==null||!root)return false;
            var document=owner.Session.Document;HouseFloorNode floor=null;
            for(var n=document.Find(item.parentId);n!=null;n=document.Find(n.parentId))if(n is HouseFloorNode found){floor=found;break;}
            if(floor==null||floor.index<0||!owner.TryGetNodeObject(floor.parentId,out var house))return false;
            bool Valid(HouseVisualPart part)
            {
                if(!part||part.kind!=HouseVisualPartKind.Wall||part.floorIndex!=floor.index||!part.GetComponent<BoxCollider>())return false;
                var surface=part.GetComponent<RuntimeCutSurface>();var view=part.GetComponentInParent<NodeView>();
                var block=view?document.Find(view.Id) as HouseBlockNode:null;
                return surface&&(surface.axis==CutAxis.X||surface.axis==CutAxis.Z)&&block!=null&&block.parentId==floor.parentId;
            }
            foreach(var cutter in root.GetComponentsInChildren<RuntimeNegativeSpace>(true))
            {
                var part=cutter.Target?cutter.Target.GetComponent<HouseVisualPart>():null;
                if(Valid(part)){wall=part;return true;}
            }
            float best=float.PositiveInfinity;
            foreach(var part in house.GetComponentsInChildren<HouseVisualPart>(true))
            {
                if(!Valid(part))continue;
                var normal=part.transform.TransformDirection(part.outwardNormal).normalized;
                if(Mathf.Abs(Vector3.Dot(normal,root.forward))<.98f)continue;
                var box=part.GetComponent<BoxCollider>();var p=part.transform.InverseTransformPoint(root.position);
                var low=box.center-box.size*.5f;var high=box.center+box.size*.5f;
                var closest=new Vector3(Mathf.Clamp(p.x,low.x,high.x),Mathf.Clamp(p.y,low.y,high.y),Mathf.Clamp(p.z,low.z,high.z));
                float distance=(part.transform.TransformPoint(closest)-root.position).sqrMagnitude;
                if(distance<best){best=distance;wall=part;}
            }
            return wall;
        }

        public static bool ClampExisting(IslandBuildingEditor owner,ItemNode item,Transform root)
        {
            if(!TryFindWall(owner,item,root,out var part))return false;
            var box=part.GetComponent<BoxCollider>();var surface=part.GetComponent<RuntimeCutSurface>();
            var window=root.GetComponentInChildren<BezierWindow>(true);
            if(window)
            {
                var previous=root.position;
                var mount=part.transform.InverseTransformPoint(previous);
                mount[(int)surface.axis]=box.center[(int)surface.axis];
                root.position=part.transform.TransformPoint(mount);
                if(surface.FitsWindowOutline(window.transform,window.Outline))return true;
                root.position=previous;
                return false;
            }
            var min=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);var max=new Vector3(float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity);bool found=false;
            void Include(Transform transform,Bounds bounds)
            {
                for(int i=0;i<8;i++)
                {
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var offset=part.transform.InverseTransformVector(transform.TransformPoint(corner)-root.position);
                    min=Vector3.Min(min,offset);max=Vector3.Max(max,offset);found=true;
                }
            }
            foreach(var cutter in root.GetComponentsInChildren<RuntimeNegativeSpace>(true))if(cutter.volume)Include(cutter.volume.transform,new Bounds(cutter.volume.center,cutter.volume.size));
            if(!found)
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                {var filter=renderer.GetComponent<MeshFilter>();if(renderer.gameObject.activeSelf&&filter&&filter.sharedMesh)Include(filter.transform,filter.sharedMesh.bounds);}
            if(!found)return false;
            var low=box.center-box.size*.5f;var high=box.center+box.size*.5f;int tangent=surface.axis==CutAxis.X?2:0;
            float lo=low[tangent]-min[tangent],hi=high[tangent]-max[tangent],bottom=low.y-min.y,top=high.y-max.y;
            if(lo>hi+.0001f||bottom>top+.0001f)return false;
            var position=part.transform.InverseTransformPoint(root.position);position[tangent]=Mathf.Clamp(position[tangent],lo,hi);position.y=Mathf.Clamp(position.y,bottom,top);position[(int)surface.axis]=box.center[(int)surface.axis];
            if(!surface.FitWallOutline(min,max,ref position) || surface.IntersectsRoomCutBounds(position+min,position+max))return false;
            root.position=part.transform.TransformPoint(position);return true;
        }
        public static string FloorAtWall(BuildingDocument doc, RaycastHit hit)
        {
            var collider=hit.collider;
            if(!collider)return null;
            var part=collider.GetComponentInParent<HouseVisualPart>();
            var pipeline=collider.GetComponentInParent<HouseRoomConnectivity>();
            if(pipeline && pipeline.OwnsGeneratedObject(collider.gameObject))part=pipeline.IsGeneratedWall(hit.collider.gameObject) ? pipeline.FindPlacementWall(hit.point,hit.normal) : null;
            var view=part?part.GetComponentInParent<NodeView>():null;
            
            if(!part || part.kind!=HouseVisualPartKind.Wall || !view || !(doc.Find(view.Id) is HouseBlockNode block))return null;
            foreach(var child in doc.Children(block.parentId))
                if(child is HouseFloorNode floor && floor.index==part.floorIndex)return floor.id;
            return null;
        }

        public static bool TryResolve(IslandBuildingEditor owner,BuildingDefinition definition,string parentId,RaycastHit hit,ref Vector3 position,ref float yaw,ref Vector3 dimensions,out string reason)
        {
            reason=null;
            if(!(definition is BuildingItemDefinition item)||!definition.HasTag("wall-mounted")||!item.prefab||owner.Session==null)return true;
            var document=owner.Session.Document;HouseFloorNode floor=null;
            for(var n=document.Find(parentId);n!=null;n=document.Find(n.parentId))if(n is HouseFloorNode found){floor=found;break;}
            if(floor==null||floor.index<0)return true;
            var part=hit.collider?hit.collider.GetComponentInParent<HouseVisualPart>():null;
            var pipeline=hit.collider?hit.collider.GetComponentInParent<HouseRoomConnectivity>():null;
            if(pipeline&&pipeline.OwnsGeneratedObject(hit.collider.gameObject))part=pipeline.IsGeneratedWall(hit.collider.gameObject) ? pipeline.FindPlacementWall(hit.point,hit.normal) : null;
            var node=part?part.GetComponentInParent<NodeView>():null;
            var block=node?document.Find(node.Id) as HouseBlockNode:null;
            var surface=part?part.GetComponent<RuntimeCutSurface>():null;
            var wall=part?part.GetComponent<BoxCollider>():null;
            if(!part||part.kind!=HouseVisualPartKind.Wall||part.floorIndex!=floor.index||block==null||block.parentId!=floor.parentId||!surface||!wall||(surface.axis!=CutAxis.X&&surface.axis!=CutAxis.Z))
            {reason=GameText.Get("HouseWallPlacement.TryResolve");return false;}
            var outward=part.transform.TransformDirection(part.outwardNormal);outward.y=0;
            if(outward.sqrMagnitude<.0001f){reason=GameText.Get("HouseWallPlacement.TryResolve.2");return false;}
            var rotation=Quaternion.LookRotation(outward.normalized,Vector3.up);
            var requestedSize=dimensions;
            var prefab=item.prefab.transform;var min=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);var max=new Vector3(float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity);bool foundBounds=false;
            void Include(Transform transform,Bounds bounds)
            {
                for(int i=0;i<8;i++)
                {
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var local=prefab.InverseTransformPoint(transform.TransformPoint(corner));
                    var offset=part.transform.InverseTransformVector(rotation*Vector3.Scale(requestedSize,local));
                    min=Vector3.Min(min,offset);max=Vector3.Max(max,offset);foundBounds=true;
                }
            }
            foreach(var cutter in item.prefab.GetComponentsInChildren<RuntimeNegativeSpace>(true))if(cutter.volume)Include(cutter.volume.transform,new Bounds(cutter.volume.center,cutter.volume.size));
            if(!foundBounds)foreach(var renderer in item.prefab.GetComponentsInChildren<Renderer>(true))
            {
                var filter=renderer.GetComponent<MeshFilter>();if(filter&&filter.sharedMesh)Include(filter.transform,filter.sharedMesh.bounds);
            }
            if(!foundBounds){reason=GameText.Get("HouseWallPlacement.TryResolve.3");return false;}
            var low=wall.center-wall.size*.5f;var high=wall.center+wall.size*.5f;
            int tangent=surface.axis==CutAxis.X?2:0;
            float fit=Mathf.Min(1f,wall.size[tangent]/Mathf.Max(.00001f,max[tangent]-min[tangent]),
                wall.size.y/Mathf.Max(.00001f,max.y-min.y));
            var target=part.transform.InverseTransformPoint(hit.point);
            var click=target;
            var window=prefab.GetComponentInChildren<BezierWindow>(true);
            var offsets=window?Array.ConvertAll(window.Outline,p=>part.transform.InverseTransformVector(rotation*Vector3.Scale(requestedSize,prefab.InverseTransformPoint(window.transform.TransformPoint(p))))):null;
            bool FitAtClick(float scale,out Vector3 origin)
            {
                var a=min;var b=max;
                a[tangent]*=scale;b[tangent]*=scale;a.y*=scale;b.y*=scale;
                origin=click;
                origin[tangent]=Mathf.Clamp(click[tangent],low[tangent]-a[tangent],high[tangent]-b[tangent]);
                origin.y=Mathf.Clamp(click.y,low.y-a.y,high.y-b.y);
                origin[(int)surface.axis]=wall.center[(int)surface.axis];
                return surface.FitWallOutline(a,b,ref origin,offsets,scale) && !surface.IntersectsRoomCutBounds(origin+a,origin+b,offsets==null || scale==1 ? offsets : Array.ConvertAll(offsets,p=>p*scale),origin);
            }
            if(!FitAtClick(fit,out target))
            {
                float lower=0f,upper=fit;
                for(int i=0;i<18;i++)
                {
                    float trial=(lower+upper)*.5f;
                    if(FitAtClick(trial,out _))lower=trial;else upper=trial;
                }
                fit=lower;
                if(fit<.0001f || !FitAtClick(fit,out target)){reason=GameText.Get("HouseWallPlacement.TryResolve.4");return false;}
            }
            dimensions=Vector3.Scale(requestedSize,new Vector3(fit,fit,1f));
            position=part.transform.TransformPoint(target);yaw=rotation.eulerAngles.y;
            return true;
        }
    }
}
