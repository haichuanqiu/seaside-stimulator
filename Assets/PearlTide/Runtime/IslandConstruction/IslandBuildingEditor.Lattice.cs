using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        readonly List<HouseBlockNode> frames = new();
        readonly List<HouseBlockNode> floorBlocks = new();
        HouseBlockNode frame;
        string reference, roomScope;
        int roomLevel;
        HouseBuildingHandler houseTool;
        const float Pitch=.5f;
        bool houseGrid;
        // Path endpoints use world XZ, independently of the last indoor floor.
        internal bool PathGrid { get; private set; } = true;
        internal bool SnapPathEnds => PathGrid && !FreeHand;
        bool PathContext => placing
            ? FindDefinition(placingId) is BoardwalkDefinition or BezierStairDefinition
            : Session?.Document.Find(SelectedId) is BoardwalkNode or BezierStairNode;

        internal Vector3 PathEndpoint(Vector3 p)
        {
            if(!SnapPathEnds)return p;
            return GridPosition(p);
        }
        static Vector3 GridPosition(Vector3 p)
        {
            p.x=Mathf.Round(p.x/Pitch)*Pitch;
            p.z=Mathf.Round(p.z/Pitch)*Pitch;
            return p;
        }

        static bool FreeHand => Keyboard.current?.altKey.isPressed==true;
        static Vector3 LocalPoint(HouseBlockNode b,Vector3 p) =>
            Quaternion.Euler(0,-b.transform.yaw,0)*(p-b.transform.position);
        static bool Equivalent(HouseBlockNode a,HouseBlockNode b)
        {
            var delta=LocalPoint(a,b.transform.position);
            return Mathf.Abs(Mathf.DeltaAngle(4*a.transform.yaw,4*b.transform.yaw))<.1f &&
                Mathf.Abs(delta.x-Mathf.Round(delta.x/Pitch)*Pitch)<.001f &&
                Mathf.Abs(delta.z-Mathf.Round(delta.z/Pitch)*Pitch)<.001f;
        }
        // Remember the chosen frame by stable ID across undo, movement and world rebuilds.
        internal string LatticeName
        {
            get
            {
                frame=null;
                if(swapping)return null;
                if(!editing||Session==null||HandbookOpen||optionsOpen)return null;
                if(!placing && Session.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing && QuickMode)
                {
                    if(!houseTool)houseTool=GetComponent<HouseBuildingHandler>();
                    if(houseTool && houseTool.UI is HouseEditorUI { HouseFinishesOpen:true })return null;
                    return houseGrid?"网格 0.5 m  ›":"网格关  ›";
                }
                if(PathContext)return PathGrid?"端点网格 0.5 m  ›":"端点网格关  ›";
                if(!houseTool)houseTool=GetComponent<HouseBuildingHandler>();
                var nav=houseTool?houseTool.houseNavigation:null;
                if(!nav||nav.HouseId==null||nav.Level<0||houseTool.IsEditing)return null;
                frames.Clear();floorBlocks.Clear();
                if(roomScope!=nav.HouseId||roomLevel!=nav.Level)
                {
                    roomScope=nav.HouseId;roomLevel=nav.Level;reference=null;
                }
                var anchor=Session.Document.Find(SelectedId) as SpatialNode;
                float best=float.PositiveInfinity;
                int index=-1;
                foreach(var node in Session.Document.Children(roomScope))
                {
                    if(node is not HouseBlockNode block||block.floorIndex!=roomLevel)continue;
                    floorBlocks.Add(block);
                    bool duplicate=false;
                    foreach(var prev in frames)if(Equivalent(block,prev)){duplicate=true;break;}
                    if(duplicate)continue;
                    float dist=anchor==null?0:(anchor.transform.position-block.transform.position).sqrMagnitude;
                    if(block.id==reference||reference==null&&dist<best){index=frames.Count;best=dist;}
                    frames.Add(block);
                }
                if(frames.Count==0)return null;
                if(index<0&&reference!="")index=0;
                if(index<0)return "网格关   ›";
                frame=frames[index];reference=frame.id;
                return "网格 "+(frames.Count>1?((char)('A'+index)).ToString()+"   ":"")+"0.5 m   ›";
            }
        }
        internal void CycleLattice()
        {
            if(LatticeName==null)return;
            if(!placing && Session.Document.Find(SelectedId) is HouseNode){houseGrid=!houseGrid;return;}
            if(PathContext)
            {
                PathGrid=!PathGrid;
                if(PathGrid && !placing && HandlerFor(Session.Document.Find(SelectedId)) is CurvePathBuildingHandler path && !path.IsEditing)
                    path.ResumePointEditing();
                return;
            }
            int next=frames.IndexOf(frame)+1;
            reference=next<frames.Count?frames[next].id:"";
            _=LatticeName;
        }
        bool UsesRoomGrid(string parent) =>
            frame!=null && !FreeHand && Session?.Document.Find(parent) is HouseFloorNode floor &&
            floor.parentId==roomScope && floor.index==roomLevel;

        // An odd number of cells straddles a cell centre, an even number a grid line.
        // Small clearances (e.g. between dining chairs) belong inside the footprint.
        static Vector2 GridOffset(Vector2 size,float yaw)
        {
            int quarter=Mathf.RoundToInt(yaw/90f);
            if(Mathf.Abs(Mathf.DeltaAngle(yaw,quarter*90f))>.01f)return Vector2.zero;
            static float Offset(float span) =>
                (Mathf.CeilToInt(span/Pitch-.001f)&1)==0 ? 0 : Pitch*.5f;
            var offset=new Vector2(Offset(size.x),Offset(size.y));
            return (quarter&1)==0 ? offset : new Vector2(offset.y,offset.x);
        }

        bool OnGrid(string parent,ref Vector3 point,BuildingItemDefinition definition,Vector3 dimensions,float relativeYaw)
        {
            if(!UsesRoomGrid(parent))return false;
            var q=LocalPoint(frame,point);
            var offset=definition ? GridOffset(definition.Footprint(dimensions),relativeYaw) : Vector2.zero;
            q.x=Mathf.Round((q.x-offset.x)/Pitch)*Pitch+offset.x;
            q.z=Mathf.Round((q.z-offset.y)/Pitch)*Pitch+offset.y;
            point=frame.transform.position+Quaternion.Euler(0,frame.transform.yaw,0)*q;
            return true;
        }
        internal void DrawPathGrid(Vector3 center)
        {
            if(!SnapPathEnds || !sceneCamera || Event.current.type!=EventType.Repaint)return;
            var matrix=GUI.matrix;
            var color=GUI.color;
            center=PathEndpoint(center);
            for(int axis=0;axis<2;axis++)
            {
                var step=(axis==0?Vector3.right:Vector3.forward)*Pitch;
                var span=(axis==0?Vector3.forward:Vector3.right)*(Pitch*4);
                for(int i=-4;i<=4;i++)
                {
                    var p=center+step*i;
                    var a=sceneCamera.WorldToScreenPoint(p-span);
                    var b=sceneCamera.WorldToScreenPoint(p+span);
                    if(a.z<=0 || b.z<=0)continue;
                    var start=new Vector2(a.x,Screen.height-a.y);
                    var delta=new Vector2(b.x-a.x,a.y-b.y);
                    GUI.color=new Color(1,.96f,.84f,i==0?.52f:.22f);
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                    GUI.DrawTexture(new Rect(start.x,start.y,delta.magnitude,1),Texture2D.whiteTexture);
                    GUI.matrix=matrix;
                }
            }
            GUI.color=color;
        }
        void DrawLattice()
        {
            if(!editing||!sceneCamera||frame==null||FreeHand||Event.current.type!=EventType.Repaint)return;
            var matrix=GUI.matrix;
            var color=GUI.color;
            var rot=Quaternion.Euler(0,frame.transform.yaw,0);
            foreach(var block in floorBlocks)
            {
                if(FindDefinition(block.definitionId) is not HouseBlockDefinition def)continue;
                float x=def.width*block.dimensions.x*block.transform.scale*.5f;
                float z=def.depth*block.dimensions.z*block.transform.scale*.5f;
                var center=LocalPoint(frame,block.transform.position);
                var axes=Quaternion.Euler(0,frame.transform.yaw-block.transform.yaw,0);
                var origin=frame.transform.position;
                origin.y=block.GroundY+.02f;
                // Clip both families of parallel guides against the local floor rectangle.
                for(int dir=0;dir<2;dir++)
                {
                    Vector3 u=dir==0?Vector3.right:Vector3.forward;
                    Vector3 v=dir==0?Vector3.forward:Vector3.right;
                    float c=Vector3.Dot(center,u);
                    int start=Mathf.FloorToInt((c-x-z)/Pitch);
                    int end=Mathf.Min(start+180,Mathf.CeilToInt((c+x+z)/Pitch));
                    for(int i=start;i<=end;i++)
                    {
                        Vector3 q=u*(i*Pitch);
                        Vector3 off=axes*(q-center),along=axes*v;
                        float lo=-10000,hi=10000;
                        if(!Trim(off.x,along.x,x,ref lo,ref hi)||!Trim(off.z,along.z,z,ref lo,ref hi))continue;
                        var from=sceneCamera.WorldToScreenPoint(origin+rot*(q+lo*v));
                        var to=sceneCamera.WorldToScreenPoint(origin+rot*(q+hi*v));
                        if(from.z<=0||to.z<=0)continue;
                        var p=new Vector2(from.x,Screen.height-from.y);
                        var delta=new Vector2(to.x-from.x,from.y-to.y);
                        GUI.color=i==0?new Color(1,.8f,.26f,.62f):new Color(1,1,.91f,frame==block?.26f:.12f);
                        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,p);
                        GUI.DrawTexture(new Rect(p.x,p.y,delta.magnitude,1),Texture2D.whiteTexture);
                        GUI.matrix=matrix;
                    }
                }
            }
            GUI.color=color;
        }
        static bool Trim(float offset,float axis,float radius,ref float lo,ref float hi)
        {
            if(Mathf.Abs(axis)<.0001f)return Mathf.Abs(offset)<=radius;
            float a=(-radius-offset)/axis,b=(radius-offset)/axis;
            lo=Mathf.Max(lo,Mathf.Min(a,b));hi=Mathf.Min(hi,Mathf.Max(a,b));
            return hi>lo;
        }
    }
}
