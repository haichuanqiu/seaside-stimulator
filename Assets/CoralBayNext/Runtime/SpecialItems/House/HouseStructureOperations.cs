using System;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Editor operations combine existing session actions; generated geometry is never saved.
    public static class HouseStructureOperations
    {
        public static void ApplyTransform(IslandBuildingEditor owner,string id,Vector3 position,Vector3 size,float yaw)
        {
            var block=(HouseBlockNode)owner.Session.Document.Require(id);
            if(!owner.TryGetNodeObject(id,out var blockRoot))throw new InvalidOperationException("找不到房屋体块。");
            var before=Quaternion.Euler(0,block.transform.yaw,0);var after=Quaternion.Euler(0,yaw,0);
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;
            if(!definition||!definition.basePrefab)throw new InvalidOperationException("房屋体块定义缺少 prefab。");
            var baseView=definition.basePrefab;var baseSize=new Vector3(baseView.width,baseView.wallHeight,baseView.depth);
            var scale=block.transform.scale;var oldSize=Vector3.Scale(baseSize,block.dimensions)*scale;
            var newSize=Vector3.Scale(baseSize,size)*scale;
            var changes=new System.Collections.Generic.List<(string id,Vector3 position,float yaw,bool remove)>();
            foreach(var item in owner.Session.Document.nodes.OfType<ItemNode>())
            {
                if(!owner.TryGetNodeObject(item.id,out var obj))continue;
                var source=obj.GetComponentsInChildren<RuntimeNegativeSpace>(true).FirstOrDefault(x=>x.Target&&x.Target.transform.IsChildOf(blockRoot.transform));if(!source||!source.volume)continue;
                var box=source.volume;var center=box.transform.TransformPoint(box.center);var local=Quaternion.Inverse(before)*(center-block.transform.position);
                var normal=Quaternion.Inverse(before)*box.transform.forward;bool wallX=Mathf.Abs(normal.x)>Mathf.Abs(normal.z);
                float halfTangent=0,top=float.NegativeInfinity;
                for(int i=0;i<8;i++)
                {
                    var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var relative=Quaternion.Inverse(before)*(box.transform.TransformPoint(corner)-center);
                    halfTangent=Mathf.Max(halfTangent,Mathf.Abs(wallX?relative.z:relative.x));top=Mathf.Max(top,local.y+relative.y);
                }
                float halfWall=(wallX?newSize.z:newSize.x)*.5f;
                bool remove=halfTangent>halfWall+.001f||top>(baseView.wallBase*size.y*scale+newSize.y)+.001f;
                if(wallX){local.x+=Mathf.Sign(local.x)*(newSize.x-oldSize.x)*.5f;local.z=Mathf.Clamp(local.z,-halfWall+halfTangent,halfWall-halfTangent);}
                else{local.z+=Mathf.Sign(local.z)*(newSize.z-oldSize.z)*.5f;local.x=Mathf.Clamp(local.x,-halfWall+halfTangent,halfWall-halfTangent);}
                var nextCenter=position+after*local;var rotate=after*Quaternion.Inverse(before);
                changes.Add((item.id,nextCenter+rotate*(item.transform.position-center),Mathf.Repeat(item.transform.yaw+yaw-block.transform.yaw,360),remove));
            }
            owner.Session.Transaction("调整体块与门窗",()=>
            {
                foreach(var change in changes)
                {
                    if(change.remove)owner.Session.Delete(change.id);
                    else{var pose=owner.Session.Document.World(change.id);owner.Session.SetPose(change.id,new WorldPose(change.position,change.yaw,pose.Scale));}
                }
                owner.Session.Execute("调整体块",doc=>{var node=(HouseBlockNode)doc.Require(id);node.transform.position=position;node.transform.yaw=Mathf.Repeat(yaw,360);node.dimensions=size;});
            });
        }
    }
}
