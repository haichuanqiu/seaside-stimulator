using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PearlTide.Presentation
{
    // Read-only snapshot of the two teaching routes. Never used by the hotel or save system.
    internal sealed class OpeningWalkways
    {
        internal sealed class Side
        {
            internal ItemNode plank;
            internal BoardwalkNode path;
            internal int end;
            internal Vector3 point;
            internal bool land, pier, deep;
            internal bool Free=>path!=null && path.points[end].target==null;
        }

        internal Side shore, sea;

        internal static (ItemNode exit,ItemNode entrance) Planks(BuildingDocument doc,HouseNode lobby)
        {
            // Preset ids are remapped for every copy. Compare the planks along the rotated house axis.
            var axis=Quaternion.Euler(0,lobby.transform.yaw,0)*Vector3.right;
            ItemNode exit=null,entrance=null;
            float outer=float.NegativeInfinity,inner=float.PositiveInfinity;
            foreach(var node in doc.nodes)
            {
                if(node is not ItemNode {itemId:"house-entrance"} item || !doc.IsInside(item.id,lobby.id))continue;
                float side=Vector3.Dot(axis,item.transform.position-lobby.transform.position);
                if(side>outer){outer=side;exit=item;}
                if(side<inner){inner=side;entrance=item;}
            }
            if(exit==entrance)return outer>0?(exit,null):(null,entrance);
            return (exit,entrance);
        }

        internal static int OtherEnd(BoardwalkNode deck,string plank)
        {
            if(deck.IsRailing || deck.points.Count<2)return -1;
            int last=deck.points.Count-1;
            bool IsPlank(int i)=>deck.points[i].target is {anchor:"socket",pointId:"entrance"} t && t.targetId==plank;
            return IsPlank(0)?last:IsPlank(last)?0:-1;
        }

        internal static HouseNode Lobby(BuildingDocument doc,ShoreService[] services)
        {
            foreach(var node in doc.nodes)
            {
                if(node is not HouseNode {definitionId:"reception-center"} house)continue;
                string key=ShoreServicePoint.ServiceKey(house.id);
                foreach(var service in services)
                    if(service.role==ShoreRole.Reception && service.key==key)return house;
            }
            return null;
        }

        internal OpeningWalkways(IslandBuildingEditor editor,ShoreService[] services)
        {
            var doc=editor.Session.Document;
            var house=Lobby(doc,services);
            if(house==null)return;
            var pair=Planks(doc,house);
            shore=Inspect(pair.exit);
            sea=Inspect(pair.entrance);
            // A player may rotate the lobby towards the other shore or start from the dock.
            if(shore?.pier==true || sea?.land==true && shore?.land!=true)(shore,sea)=(sea,shore);

            Side Inspect(ItemNode plank)
            {
                if(plank==null)return null;
                var result=new Side{plank=plank};
                foreach(var node in doc.nodes)
                {
                    if(node is not BoardwalkNode deck)continue;
                    int end=OtherEnd(deck,plank.id);
                    if(end<0)continue;
                    var link=deck.points[end].target;
                    var points=editor.Anchors.LocalPoints(deck);
                    var point=deck.transform.position+Quaternion.Euler(0,deck.transform.yaw,0)*(points[end]*deck.transform.scale);
                    var world=editor.content.GetComponentInParent<ArrivalIslandWorld>();
                    if(!world)world=IslandController.Instance?.world;
                    var land=world?world.EnvironmentTransform:null;
                    bool ashore=land && GroundedPosts.TrySupport(land.gameObject.scene.GetPhysicsScene(),
                        point+Vector3.up*30,editor.content,land,out var floor) && floor.y>=WalkWater.MeanSeaLevel;
                    bool dock=link?.anchor=="socket" && ArrivalDockDefinition.IsDock(doc.Find(link.targetId));
                    if(result.path!=null && !ashore && !dock)continue;
                    result.path=deck;
                    result.end=end;
                    result.point=point;
                    result.land=ashore;
                    result.pier=dock;
                    if(ashore || dock)break;
                    if(result.Free && editor.FindDefinition(ArrivalDockDefinition.ItemId) is ArrivalDockDefinition asset)
                        result.deep=FitsDock(asset,world,point,PathAnchorResolver.EndpointApproach(deck,points,end));
                }
                return result;
            }
        }

        // Use the same approach, entrance offset and navigation clearance as real endpoint placement.
        static bool FitsDock(ArrivalDockDefinition dock,ArrivalIslandWorld world,Vector3 endpoint,Vector3 approach)
        {
            if(!dock.prefab || approach.sqrMagnitude<=1e-10f)return false;
            var socket=dock.prefab.GetComponentInChildren<IslandAnchorSocket>(true);
            if(!socket)return false;
            var root=dock.prefab.transform;
            var direction=Vector3.ProjectOnPlane(root.InverseTransformDirection(socket.transform.forward),Vector3.up);
            if(direction.sqrMagnitude<=1e-10f)return false;
            var rotation=Quaternion.LookRotation(approach)*Quaternion.Inverse(Quaternion.LookRotation(direction));
            var origin=endpoint-rotation*root.InverseTransformPoint(socket.transform.position);
            origin.y=WalkWater.MeanSeaLevel;
            return dock.CheckSite(world,origin,rotation.eulerAngles.y,out _);
        }
    }
}
