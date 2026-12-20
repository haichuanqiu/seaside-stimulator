using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        CurveScreenHandles.HeightDrag airHandle;
        PlatformAir airDrag;
        Vector3 airStart;
        float originalAirHeight;
        PlatformAir SelectedAir()=>editing && !placing && SelectedObject &&
            Session.Document.Find(SelectedId)?.HasPart<DryVolumePart>() == true
            ? SelectedObject.GetComponentInChildren<PlatformAir>() : null;

        bool CancelPlatformAir()
        {
            if(!airDrag)return false;
            airDrag.SetHeight(originalAirHeight);
            airDrag=null;
            return true;
        }

        bool EditPlatformAir()
        {
            var air=SelectedAir();
            if(!air){CancelPlatformAir();return false;}
            var mouse=Mouse.current;
            var pointer=mouse.position.ReadValue();
            if(!airDrag)
            {
                if(!mouse.leftButton.wasPressedThisFrame || EventSystem.current && EventSystem.current.IsPointerOverGameObject())return false;
                bool hit=CurveScreenHandles.Distance(sceneCamera,air.Top,pointer)<=12;
                if(!airHandle.Begin(sceneCamera,air.Top,pointer,hit))return false;
                airDrag=air;airStart=air.Top;originalAirHeight=air.Height;
            }
            air.SetHeight(originalAirHeight+airHandle.Position(airStart,pointer).y-airStart.y);
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                float height=air.Height;
                airDrag=null;
                string id=SelectedId;
                if(!Mathf.Approximately(originalAirHeight,height))
                    Session.Execute(GameText.Get("IslandBuildingEditor.PlatformAir.EditPlatformAir"),doc=>((ItemNode)doc.Require(id)).RequirePart<DryVolumePart>().height=height);
            }
            return true;
        }

        void DrawPlatformAir()
        {
            if(Event.current.type!=EventType.Repaint || !sceneCamera)return;
            var air=SelectedAir();
            if(!air)return;
            air.DrawBounds(sceneCamera);
            airHandle.DrawGrip(sceneCamera,air.Top,airDrag);
        }
    }
}
