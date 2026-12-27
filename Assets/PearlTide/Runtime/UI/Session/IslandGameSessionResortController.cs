using UnityEngine;
using UnityEngine.InputSystem;
using System.IO;
namespace PearlTide.Presentation
{
    internal sealed class IslandGameSessionResortController
    {
        readonly IslandGameSession _owner;
        internal IslandGameSessionResortController(IslandGameSession _owner) => this._owner = _owner;

        Vector3 orbitPoint;
        Quaternion orbitLook;
        float orbitNear,orbitFov;
        internal void LandAtResort()
        {
            var world=_owner.flow.islandWorld;
            var isle=world.CurrentIsland;
            var rig=IslandGameSession.Instantiate(Resources.Load<GameObject>("PearlResort/ShoreSession"),world.worldRoot.transform);
            _owner.resort=rig.GetComponent<IShoreLife>();
            var entry=world.EnvironmentTransform.TransformPoint(isle.useWalkArrival ? isle.walkArrivalPoint : isle.viewTarget);
            _owner.resort.Arrive(world.EnvironmentTransform,_owner.walk.sceneCamera,entry,
                Path.Combine(IslandSaveSlot.Root,"Resorts",isle.islandId+".json"),isle.displayName,
                isle.bakedBuildings ? null : _owner.OpenBuild, isle.bakedBuildings ? null : plan=>{
                    _owner.OpenBuild();
                    if(_owner.Editing)_owner.build.ShowPlan(plan);
                    else ResumeResort();
                }, _owner.flow.IsCreative);
            _owner.resort.Navigate=ResortAction;
            if(_owner.resort is IShoreAlbum album)album.Pictures=_owner.CompletedPictures;
            _owner.walk.AllowVisitors=()=>_owner.resort==null || _owner.resort.Opened;
            if (_owner.build)
            {
                _owner.build.ShoreOrigin=()=>_owner.resort.Position;
                _owner.build.ShoreLimit=_owner.resort.LimitExploration;
                _owner.build.ShorePlan=_owner.resort as IShorePlan;
                _owner.build.Shoals.Stock=_owner.resort as IShoalStock;
                _owner.build.ShoreHelm=()=>_owner.roaming && !_owner.resort.Occupied ? _owner.resort.Position : (Vector3?)null;
            }
            ResumeResort();
        }
        internal void ResumeResort()
        {
            if(_owner.resort==null || _owner.roaming || !_owner.ready || _owner.launching || _owner.Editing || _owner.walk.IsWalking || _owner.Modal || _owner.photos.Busy || _owner.localMap.panel.activeSelf)return;
            var cam=_owner.walk.sceneCamera;
            orbitPoint=cam.transform.position;orbitLook=cam.transform.rotation;
            orbitFov=cam.fieldOfView;orbitNear=cam.nearClipPlane;
            _owner.walk.orbitCamera.enabled=false;
            cam.nearClipPlane=.08f;
            _owner.roaming=true;
            _owner.Navigation.RootFor(IslandUINavigation.Section.Browse).SetActive(false);
            if(_owner.resort is IShorePlan plan)
            {
                plan.ReceiveServices(ShoreServicePoint.Collect(_owner.flow.islandWorld.worldRoot));
            }
            _owner.resort.Suspend(false);
            _owner.DismissNotice();
            _owner.RefreshHud();
        }
        internal void PauseResort()
        {
            if(!_owner.roaming)return;
            _owner.roaming=false;
            _owner.resort.Suspend(true);
            var cam=_owner.walk.sceneCamera;
            cam.transform.SetPositionAndRotation(orbitPoint,orbitLook);
            cam.fieldOfView=orbitFov;cam.nearClipPlane=orbitNear;
            _owner.walk.orbitCamera.enabled=true;
            if(_owner.Navigation.Current==IslandUINavigation.Section.Browse)
                _owner.Navigation.RootFor(IslandUINavigation.Section.Browse).SetActive(true);
        }
        internal void UnloadResort()
        {
            if(_owner.resort==null)return;
            PauseResort();
            _owner.resort.Leave();_owner.resort=null;
            if (_owner.build){_owner.build.Shoals.Stock=null;_owner.build.ShorePlan=null;_owner.build.ShoreLimit=null;_owner.build.ShoreOrigin=null;_owner.build.ShoreHelm=null;}
        }
        internal void ShoreCommands()
        {
            if(!_owner.resort.Started)return;
            if(!_owner.flow.IsCreative && _owner.resort.Opened && _owner.credited!=_owner.resort.Stays)
            {
                string receipt="opening/"+_owner.port;
                _owner.Office.PublishOnce(_owner.port,receipt,450,0,0,System.DateTime.Now);
                for(int n=_owner.resort.Stays;n>0;n--)
                    if(!_owner.Office.PublishOnce(_owner.port,receipt+"/guest/"+n,250,0,1,System.DateTime.Now))break;
                _owner.credited=_owner.resort.Stays;
            }
            var k=Keyboard.current;
            if(k==null)return;
            if(k.bKey.wasPressedThisFrame && !_owner.resort.Occupied)_owner.OpenBuild();
            else if(_owner.resort.Occupied)return;
            else if(k.nKey.wasPressedThisFrame)ResortAction("map");
            else if(k.iKey.wasPressedThisFrame)ResortAction("camera");
            else if(k.mKey.wasPressedThisFrame){PauseResort();_owner.OpenMap();}
            else if(k.xKey.wasPressedThisFrame)ResortAction("site");
        }
        void ResortAction(string action)
        {
            if(!_owner.roaming || _owner.resort.Occupied)return;
            PauseResort();
            if(action=="map")_owner.OpenAtlas();
            else if(action=="camera")_owner.ToggleBook();
            else
            {
                _owner.walk.VisitAt(_owner.resort.Position);
                _owner.RefreshHud();
                _owner.Notify("按 X 返回岛上生活","设施体验");
            }
        }
    }
}
