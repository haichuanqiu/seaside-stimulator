using UnityEngine;
using UnityEngine.InputSystem;
using System.IO;
namespace PearlTide.Presentation
{
    public sealed partial class IslandGameSession
    {
        IShoreLife resort;
        bool roaming;
        Vector3 orbitPoint;
        Quaternion orbitLook;
        float orbitNear,orbitFov;
        void LandAtResort()
        {
            var world=flow.islandWorld;
            var isle=world.CurrentIsland;
            var rig=Instantiate(Resources.Load<GameObject>("PearlResort/ShoreSession"),world.worldRoot.transform);
            resort=rig.GetComponent<IShoreLife>();
            var entry=world.EnvironmentTransform.TransformPoint(isle.useWalkArrival ? isle.walkArrivalPoint : isle.viewTarget);
            resort.Arrive(world.EnvironmentTransform,walk.sceneCamera,entry,
                Path.Combine(IslandSaveSlot.Root,"Resorts",isle.islandId+".json"),isle.displayName,OpenBuild,plan=>{
                    OpenBuild();
                    if(build.IsEditing)build.ShowPlan(plan,resort.Position);
                    else ResumeResort();
                });
            resort.Navigate=ResortAction;
            walk.AllowVisitors=()=>resort==null || resort.Opened;
            build.ShoreOrigin=()=>resort.Position;
            ResumeResort();
        }
        void ResumeResort()
        {
            if(resort==null || roaming || !ready || launching || build.IsEditing || walk.IsWalking || Modal || photos.Busy || localMap.panel.activeSelf)return;
            var cam=walk.sceneCamera;
            orbitPoint=cam.transform.position;orbitLook=cam.transform.rotation;
            orbitFov=cam.fieldOfView;orbitNear=cam.nearClipPlane;
            walk.orbitCamera.enabled=false;
            cam.nearClipPlane=.08f;
            roaming=true;
            build.navigation.RootFor(IslandUINavigation.Section.Browse).SetActive(false);
            build.PublishServices(resort as IShorePlan);
            resort.Suspend(false);
            DismissNotice();
            RefreshHud();
        }
        void PauseResort()
        {
            if(!roaming)return;
            roaming=false;
            resort.Suspend(true);
            var cam=walk.sceneCamera;
            cam.transform.SetPositionAndRotation(orbitPoint,orbitLook);
            cam.fieldOfView=orbitFov;cam.nearClipPlane=orbitNear;
            walk.orbitCamera.enabled=true;
            if(build.navigation.Current==IslandUINavigation.Section.Browse)
                build.navigation.RootFor(IslandUINavigation.Section.Browse).SetActive(true);
        }
        void UnloadResort()
        {
            if(resort==null)return;
            PauseResort();
            resort.Leave();resort=null;
            build.ShoreOrigin=null;
        }
        int credited=-1;
        void ShoreCommands()
        {
            if(!resort.Started)return;
            if(resort.Opened && credited!=resort.Stays)
            {
                string receipt="opening/"+port;
                Office.PublishOnce(port,receipt,450,0,0,System.DateTime.Now);
                for(int n=resort.Stays;n>0;n--)
                    if(!Office.PublishOnce(port,receipt+"/guest/"+n,250,0,1,System.DateTime.Now))break;
                credited=resort.Stays;
            }
            var k=Keyboard.current;
            if(k==null||resort.Occupied)return;
            if(k.bKey.wasPressedThisFrame)OpenBuild();
            else if(k.nKey.wasPressedThisFrame)ResortAction("map");
            else if(k.iKey.wasPressedThisFrame)ResortAction("camera");
            else if(k.mKey.wasPressedThisFrame){PauseResort();OpenMap();}
            else if(k.xKey.wasPressedThisFrame)ResortAction("site");
        }
        void ResortAction(string action)
        {
            if(!roaming || resort.Occupied)return;
            PauseResort();
            if(action=="map")OpenAtlas();
            else if(action=="camera")ToggleBook();
            else
            {
                walk.VisitAt(resort.Position);
                RefreshHud();
                Notify("按 X 返回岛上生活","设施体验");
            }
        }
    }
}
