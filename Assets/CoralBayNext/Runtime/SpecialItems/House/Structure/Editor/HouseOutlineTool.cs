using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    internal sealed class HouseOutlineTool
    {
        readonly IslandBuildingEditor owner;
        readonly string id;
        HouseBlockView room;
        HouseBlockNode Node => owner.Session.Document.Find(id) as HouseBlockNode;
        Vector2[] working;
        Vector2 dragOffset;
        int selected=-1, hovered=-1, selectedState;
        bool edge, changed;
        float fraction;
        internal bool Dragging => working!=null;
        internal bool CanDelete => !Dragging && selected>=0 && selectedState==owner.Session.StateId &&
            Node!=null && (Node.footprint ?? HouseFootprint.Rectangle).Length>3;
        internal HouseOutlineTool(IslandBuildingEditor owner,string id){this.owner=owner;this.id=id;}

        bool Bind()
        {
            if(!room && owner.TryGetNodeObject(id,out var root))room=root.GetComponentInChildren<HouseBlockView>();
            return room && Node!=null;
        }

        Vector3 World(Vector2 point) => room.transform.TransformPoint(new Vector3(point.x*room.width,
            room.wallBase+room.wallHeight,point.y*room.depth));

        bool Pointer(Vector2 pointer,out Vector2 local)
        {
            local=default;
            var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            if(!new Plane(Vector3.up,World(Vector2.zero)).Raycast(ray,out var distance))return false;
            var p=room.transform.InverseTransformPoint(ray.GetPoint(distance));
            local=new Vector2(p.x/room.width,p.z/room.depth);
            return true;
        }

        void Pick(Vector2[] shape,Vector2 pointer)
        {
            hovered=-1;edge=false;
            var camera=owner.sceneCamera;
            float nearest=12;
            for(int i=0;i<shape.Length;i++)
            {
                float distance=CurveScreenHandles.Distance(camera,World(shape[i]),pointer);
                if(distance<nearest){hovered=i;nearest=distance;}
            }
            if(hovered>=0)return;
            nearest=14*14;
            for(int i=0;i<shape.Length;i++)
            {
                var a=camera.WorldToScreenPoint(World(shape[i]));
                var b=camera.WorldToScreenPoint(World(shape[(i+1)%shape.Length]));
                if(CurveScreenProjection.TryNearest(a,b,pointer,camera.orthographic,ref nearest,out var t))
                {hovered=i;fraction=t;edge=true;}
            }
        }

        readonly List<GameObject> extraRails=new();
        readonly List<GameObject> hiddenRails=new();
        bool railPreview;

        IEnumerable<BoardwalkNode> FittedRails(BuildingDocument doc) => doc.nodes.OfType<BoardwalkNode>()
            .Where(n=>n.curve is OffsetBezierPath fit && fit.fittedToEdge && fit.edgeHostId==id);

        void PreviewRails(Vector2[] points)
        {
            if(room.Definition?.edgeProvider is not BalconyEdgeProvider provider)return;
            var original=owner.Session.Document;
            if(!FittedRails(original).Any())return;
            railPreview=true;
            var doc=original.Copy();
            var block=(HouseBlockNode)doc.Require(id);
            block.footprint=points;
            if(points.Length!=(Node.footprint ?? HouseFootprint.Rectangle).Length)provider.RemapEdges(doc,Node,block,room.Definition);
            owner.RefitEdgeAttachments(doc,new HashSet<string>{id});
            owner.PreviewBoardwalks(doc,FittedRails(doc));
            var anchors=owner.CreateAnchorResolver(doc);
            int count=0;
            foreach(var rail in FittedRails(doc))
            {
                if(original.Find(rail.id)!=null)continue;
                var handler=owner.HandlerFor(rail.definitionId);
                if(count==extraRails.Count)
                {
                    var go=new GameObject("Railing preview");
                    go.transform.SetParent(room.transform.parent,false);
                    handler.CreateView(rail,go);
                    extraRails.Add(go);
                }
                var preview=extraRails[count++];
                preview.SetActive(true);
                preview.transform.SetPositionAndRotation(rail.transform.position,Quaternion.Euler(0,rail.transform.yaw,0));
                preview.transform.localScale=Vector3.one*(rail.transform.scale/preview.transform.parent.lossyScale.x);
                handler.SyncView(rail,preview,doc,anchors);
            }
            for(int i=count;i<extraRails.Count;i++)extraRails[i].SetActive(false);
            foreach(var go in hiddenRails)if(go)go.SetActive(true);
            hiddenRails.Clear();
            foreach(var rail in FittedRails(original))
                if(doc.Find(rail.id)==null && owner.TryGetNodeObject(rail.id,out var go) && go.activeSelf)
                {hiddenRails.Add(go);go.SetActive(false);}
        }

        void EndRailPreview(bool restore)
        {
            if(!railPreview)return;
            railPreview=false;
            foreach(var go in hiddenRails)if(go)go.SetActive(true);
            hiddenRails.Clear();
            foreach(var go in extraRails){go.SetActive(false);BuildingGeometry.MeshBuilder.Release(go);}
            extraRails.Clear();
            if(restore)owner.PreviewBoardwalks(owner.Session.Document,FittedRails(owner.Session.Document));
        }

        void Commit(Vector2[] points)
        {
            owner.Session.Execute("编辑房屋轮廓",doc=>((HouseBlockNode)doc.Require(id)).footprint=points);
            selectedState=owner.Session.StateId;
            hovered=-1;
        }

        internal void Cancel()
        {
            if(Dragging && Bind())room.SetFootprint(Node.footprint);
            EndRailPreview(true);
            working=null;
        }

        internal void ApplyPreset(HouseOutlinePreset preset)
        {
            if(!Bind() || Dragging)return;
            var current=Node.footprint ?? HouseFootprint.Rectangle;
            var result=preset.Fit(current);
            if(preset.Matches(current,result))return;
            if(!HouseFootprint.Valid(result)){owner.status.text="轮廓太窄，放宽后再应用这个形状。";return;}
            selected=-1;
            Commit(result);
        }

        internal void DeleteSelected()
        {
            if(!CanDelete)return;
            var points=new List<Vector2>(Node.footprint ?? HouseFootprint.Rectangle);
            points.RemoveAt(selected);
            var result=points.ToArray();
            if(!HouseFootprint.Valid(result)){owner.status.text="删去这个角会让边交叉或重叠。";return;}
            selected=-1;
            Commit(result);
        }

        internal bool Update()
        {
            if(!Bind())return false;
            if(!Dragging && selectedState!=owner.Session.StateId)selected=-1;
            var keyboard=Keyboard.current;
            if(!Dragging && keyboard!=null && keyboard.ctrlKey.isPressed &&
                (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame))return false;
            if(CurveScreenHandles.DeletePressed){DeleteSelected();return true;}
            var mouse=Mouse.current;
            if(mouse==null)return true;
            return HandlePointer(mouse.position.ReadValue(),mouse.leftButton.wasPressedThisFrame,mouse.leftButton.wasReleasedThisFrame);
        }

        bool HandlePointer(Vector2 pointer,bool pressed,bool released)
        {
            if(!Dragging)
            {
                if(EventSystem.current && EventSystem.current.IsPointerOverGameObject()){hovered=-1;return true;}
                var shape=Node.footprint ?? HouseFootprint.Rectangle;
                Pick(shape,pointer);
                if(!pressed)return true;
                if(hovered<0){selected=-1;return true;}
                if(!Pointer(pointer,out var local))return true;
                selected=hovered;
                changed=edge;
                if(edge)
                {
                    var list=new List<Vector2>(shape);
                    list.Insert(selected+1,Vector2.Lerp(shape[selected],shape[(selected+1)%shape.Length],fraction));
                    var split=list.ToArray();
                    if(!HouseFootprint.Valid(split)){selected=-1;return true;}
                    working=split;
                    selected++;
                }
                else working=(Vector2[])shape.Clone();
                selectedState=owner.Session.StateId;
                dragOffset=working[selected]-local;
            }
            if(Pointer(pointer,out var cursor))
            {
                var point=cursor+dragOffset;
                if((point-working[selected]).sqrMagnitude>1e-10f)
                {
                    var candidate=(Vector2[])working.Clone();
                    candidate[selected]=point;
                    if(HouseFootprint.Valid(candidate))
                    {working=candidate;room.SetFootprint(candidate);PreviewRails(candidate);changed=true;}
                }
            }
            if(released)
            {
                var result=working;
                working=null;
                EndRailPreview(false);
                if(changed)Commit(result);
            }
            return true;
        }

        internal bool Draw()
        {
            if(!Bind())return false;
            var points=working ?? Node.footprint ?? HouseFootprint.Rectangle;
            var camera=owner.sceneCamera;
            var color=GUI.color;var matrix=GUI.matrix;
            var ink=new Color(1,.94f,.76f);var accent=new Color(1,.71f,.22f);
            for(int i=0;i<points.Length;i++)
            {
                var a=camera.WorldToScreenPoint(World(points[i]));
                var b=camera.WorldToScreenPoint(World(points[(i+1)%points.Length]));
                if(a.z<=0 || b.z<=0)continue;
                var start=new Vector2(a.x,Screen.height-a.y);
                var delta=new Vector2(b.x-a.x,a.y-b.y);
                GUI.color=edge && hovered==i ? accent : ink;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                GUI.DrawTexture(new Rect(start.x,start.y-1,delta.magnitude,2),Texture2D.whiteTexture);
                GUI.matrix=matrix;
            }
            GUI.color=color;
            var center=camera.WorldToScreenPoint(room.transform.TransformPoint(room.RoofCenter));
            if(center.z>0)
            {
                var pivot=new Vector2(center.x,Screen.height-center.y);
                GUIUtility.RotateAroundPivot(45,pivot);
                GUI.color=new Color32(33,68,66,255);
                GUI.DrawTexture(new Rect(pivot.x-6,pivot.y-6,12,12),Texture2D.whiteTexture);
                GUI.color=new Color32(255,221,146,255);
                GUI.DrawTexture(new Rect(pivot.x-4,pivot.y-4,8,8),Texture2D.whiteTexture);
                GUI.matrix=matrix;
                GUI.color=color;
            }
            for(int i=0;i<points.Length;i++)CurveScreenHandles.Draw(camera,World(points[i]),i==selected ? accent : ink,6);
            if(!Dragging && edge && hovered>=0 && hovered<points.Length)
                CurveScreenHandles.Draw(camera,World(Vector2.Lerp(points[hovered],points[(hovered+1)%points.Length],fraction)),accent,9,true);
            return true;
        }
    }
}
