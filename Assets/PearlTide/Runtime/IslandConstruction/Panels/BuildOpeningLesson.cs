using UnityEngine;
using System.Linq;
using UnityEngine.UI;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // A read-only overlay. Never selects an item, moves the view or alters a task.
    internal sealed class BuildOpeningLesson
    {
        readonly IslandBuildingEditor editor;
        readonly RectTransform panel, mark, pointer;
        OpeningWalkways routes;
        bool missingBed;
        readonly Text label;
        int revision=-1;
        Transform root;
        ShoreRole? next;
        string key;
        int count;
        int galleryVersion=-1;
        Button galleryTarget;
        string galleryHint, galleryKey;

        internal BuildOpeningLesson(IslandBuildingEditor owner)
        {
            editor=owner;
            var instance=Object.Instantiate(Resources.Load<GameObject>("PearlTide/OpeningLesson"),
                owner.portUI.bench.transform,false);
            panel=(RectTransform)instance.transform;
            label=instance.GetComponentInChildren<Text>();
            mark=(RectTransform)panel.Find("Highlight");
            pointer=(RectTransform)panel.Find("TutorialPointer");
        }

        internal void Hide()
        {
            revision=-1;
            if(panel && panel.gameObject.activeSelf)panel.gameObject.SetActive(false);
        }

        internal static ShoreRole? Next(ShoreService[] services,out int count)
        {
            bool pier=false, reception=false, room=false;
            foreach(var service in services)
            {
                if(service.role==ShoreRole.Pier)pier=true;
                if(service.role==ShoreRole.Reception)reception=true;
                if(service.role==ShoreRole.Suite)room=true;
            }
            count=(pier?1:0)+(reception?1:0)+(room?1:0);
            return !reception?ShoreRole.Reception:!pier?ShoreRole.Pier:!room?ShoreRole.Suite:null;
        }

        bool showPointer;
        internal void Refresh()
        {
            showPointer=false;
            UpdateHint();
            if(pointer.gameObject.activeSelf!=showPointer)pointer.gameObject.SetActive(showPointer);
        }

        void UpdateHint()
        {
            var ui=editor.portUI;
            bool inventory=editor.inventoryPanel.activeInHierarchy;
            var selection=editor.Session.Document.Find(editor.SelectedId);
            bool connection=selection is ItemNode {itemId:"house-entrance"} or BoardwalkNode {IsRailing:false};
            bool inside=!connection && selection is not HouseNode && editor.IndoorTools;
            if(!editor.content || (ui.full.activeSelf && !inventory && !connection) || inside || editor.GalleryFeature.IsReplacing ||
                editor.GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI { BuildingMode:true } or HouseEditorUI { HouseFinishesOpen:true })
            {
                Hide();
                return;
            }
            if(!editor.placing && (routes==null || root!=editor.content || revision!=editor.Session.Revision))
            {
                root=editor.content;
                revision=editor.Session.Revision;
                var services=ShoreServicePoint.Collect(root.gameObject);
                next=Next(services,out count);
                routes=new OpeningWalkways(editor,services);
                missingBed=next==ShoreRole.Suite && editor.Session.Document.nodes.Any(node=>
                    node is HouseNode {definitionId:"sea-house" or "sea-house-open"});
                key=next.HasValue?ServiceBinding.CatalogId(next.Value):null;
            }
            if(editor.placing)
            {
                string tip=editor.placingId switch
                {
                    ArrivalDockDefinition.ItemId=>IslandPointer.Mobile
                        ?"摇杆移向深水区，双指缩放，点水面放码头"
                        :"WASD 移动，滚轮缩放，左键在深水处放码头",
                    "reception-center"=>IslandPointer.Mobile
                        ?"在近岸水面放大厅，点旋转让箭头一侧朝岸"
                        :"在近岸水面放大厅，按住 T 让箭头一侧朝岸",
                    "sea-house" or "sea-house-open"=>"客房位置由你选，屋里留一张床就好",
                    _=>null
                };
                Present(tip,null,false);
                if(editor.PlacementPreviewFeature.ReceptionExit is Vector3 exit)PointAt(exit);
                return;
            }
            if(inventory)
            {
                bool exit=editor.SelectedId==routes.shore?.plank.id;
                bool entrance=editor.SelectedId==routes.sea?.plank.id;
                Present(selection!=null && (exit || entrance)
                    ?exit?"选木栈道，把另一端铺到岸上":"选木栈道，向深水延伸，末端可以接码头"
                    :null,null,false);
                return;
            }
            if(missingBed && selection is HouseNode {definitionId:"sea-house" or "sea-house-open"})
            {
                Present("这间客房还缺床，点「进入」后在室内家具里选床",ui.enterTab,false);
                return;
            }
            if(next!=ShoreRole.Reception && next.HasValue && TeachConnections())return;
            if(ui.gallery.activeInHierarchy)
            {
                if(!next.HasValue)
                    Present("设施已齐，点 × 保存，回任务页验收",ui.galleryClose,true);
                else if(next==ShoreRole.Suite)
                    Present(missingBed?"选已有水屋，进入房间补一张床":"客房自由布置 · 从房子选水屋，或接在栈道末端",null,true);
                else
                {
                    var gallery=editor.GalleryFeature;
                    if(galleryKey!=key || galleryVersion!=gallery.StripVersion)
                    {
                        galleryKey=key;
                        galleryVersion=gallery.StripVersion;
                        galleryTarget=gallery.Locate(key,out galleryHint);
                    }
                    Present(galleryTarget?galleryHint:null,galleryTarget,true);
                }
                return;
            }
            if(ui.houseBack.gameObject.activeInHierarchy)
                Present(count switch
                {
                    3=>"3 / 3    返回图册，点 × 保存",
                    2 when next==ShoreRole.Suite=>"码头已就位，返回图册，自由布置水屋",
                    2=>"2 / 3    返回图册，继续建造",
                    1=>"1 / 3    返回图册，继续建造",
                    _=>"返回图册，选择开业设施"
                },ui.houseBack,false);
            else Present(null,null,false);
        }

        bool TeachConnections()
        {
            var shore=routes.shore;
            var sea=routes.sea;
            var selected=editor.SelectedId;
            bool On(OpeningWalkways.Side side)=>side!=null && selected!=null &&
                (side.plank.id==selected || side.path?.id==selected);
            bool needDock=next==ShoreRole.Pier;
            bool gallery=editor.portUI.gallery.activeInHierarchy;
            if(editor.ActiveCurve?.Tool is BoardwalkPathEditor {PlacingEndpoint:true})
            {
                if(On(shore))return TeachSide(shore,true,gallery);
                if(On(sea))return TeachSide(sea,false,gallery);
                return false;
            }
            // Connecting the island is optional. Never divert a player already building a room.
            bool lobby=editor.Session.Document.Find(selected) is HouseNode {definitionId:"reception-center"};
            if(!needDock && !lobby && !On(shore))return false;
            if(needDock && !gallery && !On(shore) && !On(sea) && selected!=null && !lobby)return false;
            if(shore!=null && !shore.land && !shore.pier && !(needDock && On(sea)))
                return TeachSide(shore,true,gallery);
            if(needDock && sea!=null && !sea.pier)return TeachSide(sea,false,gallery);
            return false;
        }

        bool TeachSide(OpeningWalkways.Side side,bool land,bool gallery)
        {
            var plank=side.plank;
            var path=side.path;
            var selected=editor.SelectedId;
            var tool=editor.ActiveCurve?.Tool as BoardwalkPathEditor;
            void Hint(string tip)=>Present(tip,null,gallery);

            if(tool && selected!=path?.id)
            {
                if(tool.PlacingEndpoint)return false;
                Present(!land && routes.shore?.land==true?"已连到岸边，点右上角返回，再选大厅入口":"点右上角返回，退出栈道编辑",editor.portUI.houseBack,false);
                return true;
            }
            if(path==null)
            {
                if(selected==plank.id)
                {
                    if(!editor.SelectedEntrance(out _,out var socket))
                    {
                        Hint("选中大厅向外伸出的木板，找到绿色接点");
                        return true;
                    }
                    Hint(land?"点出口木板的绿色接点，向岸边铺栈道":"点入口木板的绿色接点，向深水铺栈道");
                    PointAt(socket);
                    return true;
                }
                if(!editor.TryGetNodeObject(plank.id,out var view))return false;
                var position=view.transform.position;
                if(!Visible(position))
                    Hint((IslandPointer.Mobile?"双指拉远":"滚轮拉远")+
                    (land?"，选大厅出口木板铺栈道上岸":"，选大厅入口木板铺栈道接码头"));
                else
                {
                    Hint(land?"选中大厅的出口木板，从这里拉栈道上岸":"选大厅另一侧的入口木板，向外海接码头");
                    PointAt(position);
                }
                return true;
            }
            if(selected==path.id && tool && tool.PlacingEndpoint)
            {
                Hint(land?"把栈道末端放到岸上的干沙处":"把末端放到深水区，给船留出进出航道");
                return true;
            }
            if(!side.Free)
            {
                if(land && routes.sea!=null && !routes.sea.pier && next==ShoreRole.Pier)
                    return TeachSide(routes.sea,false,gallery);
                return false;
            }
            if(selected!=path.id)
                Hint(land?"选中栈道，把末端延伸到沙滩":"选中通向外海的栈道，再点它的末端");
            else if(!tool)
            {
                Present("点「修改」，再选栈道末端",editor.portUI.remodelTab,false);
                return true;
            }
            else if(land)
                Hint("拖动栈道末端到干沙上松开");
            else if(!side.deep)
                Hint("码头需要深水航道，把末端再往外海拖一点");
            else if(tool.AddingBuilding && tool.AddPoint==path.points[side.end].id)
            {
                Hint("在左侧选「接驳码头」，直接接到这个端点");
                return true;
            }
            else Hint("点栈道末端，选「接驳码头」直接连接");
            PointAt(side.point);
            return true;
        }

        bool Visible(Vector3 world)
        {
            var p=editor.sceneCamera.WorldToViewportPoint(world);
            return p.z>0 && p.x>.02f && p.x<.98f && p.y>.04f && p.y<.9f;
        }

        void PointAt(Vector3 world)
        {
            if(!Visible(world))return;
            var canvas=panel.GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,
                editor.sceneCamera.WorldToScreenPoint(world),camera,out var local))return;
            pointer.anchoredPosition=local+Vector2.up*10;
            showPointer=true;
        }

        void Present(string instruction,Button target,bool gallery)
        {
            bool visible=instruction!=null;
            if(panel.gameObject.activeSelf!=visible)panel.gameObject.SetActive(visible);
            if(!visible)return;
            panel.anchoredPosition=new Vector2(0,gallery?254:76);
            if(label.text!=instruction)label.text=instruction;
            if(mark.gameObject.activeSelf!=(target!=null))mark.gameObject.SetActive(target!=null);
            if(!target)return;
            var rect=(RectTransform)target.transform;
            mark.position=rect.TransformPoint(new Vector3(rect.rect.center.x,rect.rect.yMin+3));
            mark.sizeDelta=new Vector2(Mathf.Min(rect.rect.width*.74f,115),6);
        }
    }
}
