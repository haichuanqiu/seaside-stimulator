using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CoralBayNext.Presentation;
namespace CoralBayNext.Presentation
{
    public sealed class IslandWalkMode : MonoBehaviour
    {
        public IslandController islands;
        public IslandUINavigation navigation;
        public IslandWalkPlayer playerPrefab;
        public Camera sceneCamera;
        public IslandOrbitCamera orbitCamera;
        public Button exit,resume;
        public GameObject pausePanel;
        IslandWalkPlayer player;Vector3 savedPosition;Quaternion savedRotation;float savedFov,savedNear;
        bool orbitEnabled;CursorLockMode savedLock;bool savedCursor;
        InputSettings.UpdateMode savedInputMode;
        UniversalRenderPipelineAsset shadowPipeline;
        float originalShadowDistance;
        int originalShadowResolution, originalShadowCascades;
        bool shadowProfileApplied, shadowProfileWalk;
        public WalkBackpack Backpack { get; private set; }
        public bool IsWalking=>player;
        IslandResidents residents;
        Text perspectiveLabel;
        void Start(){ConfigurePerspectiveSetting();exit.onClick.AddListener(Exit);resume.onClick.AddListener(()=>{if(player)player.SetPaused(false);});islands.IslandClosed+=Exit;}
        void ConfigurePerspectiveSetting()
        {
            var setting = Instantiate(resume, pausePanel.transform);
            setting.name = "Walk Perspective Setting";
            var rect = (RectTransform)setting.transform;
            rect.anchoredPosition = ((RectTransform)resume.transform).anchoredPosition + Vector2.up * 78f;
            perspectiveLabel = setting.GetComponentInChildren<Text>();
            setting.onClick = new Button.ButtonClickedEvent();
            setting.onClick.AddListener(() =>
            {
                if (!player) return;
                player.SetThirdPerson(!player.ThirdPerson);
                RefreshPerspectiveLabel();
            });
        }
        void RefreshPerspectiveLabel()
        {
            perspectiveLabel.text = player.ThirdPerson ? "视角设置 · 第三人称" : "视角设置 · 第一人称";
        }

        public bool TryEnterAt(Vector2 screenPoint)
        {
            if (player || !islands.CurrentIsland || !sceneCamera.pixelRect.Contains(screenPoint)) return false;
            Physics.SyncTransforms();
            Vector3 spawn;
            var centerRay = sceneCamera.ScreenPointToRay(screenPoint);
            if (Physics.Raycast(centerRay, out var centerHit, sceneCamera.farClipPlane,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                centerHit.transform.IsChildOf(islands.world.worldRoot.transform) && centerHit.normal.y > .6f)
            {
                spawn = centerHit.point + Vector3.up * .04f;
                float surface = WalkWater.SeaHeight(spawn, Time.time, playerPrefab.waterLevel);
                // The water renderer may have no collider: use the visible water crossing above the seabed.
                if (spawn.y < surface && centerRay.direction.y < -.001f)
                {
                    float distance = (surface - centerRay.origin.y) / centerRay.direction.y;
                    if (distance >= 0 && distance < centerHit.distance)
                    {
                        var waterPoint = centerRay.GetPoint(distance);
                        float y = surface - WalkWater.SurfaceFloatDepth;
                        if (Physics.Raycast(waterPoint + Vector3.up * .05f, Vector3.down, out var bottom,
                                WalkWater.SurfaceFloatDepth + .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            y = Mathf.Max(y, bottom.point.y + .04f);
                        spawn = new Vector3(waterPoint.x, y, waterPoint.z);
                    }
                }
                Enter(spawn);
                return true;
            }
            return false;
        }

        public void Enter() => Enter(null);
        void Enter(Vector3? drop)
        {
            if(player||!islands.CurrentIsland)return;
            savedPosition=sceneCamera.transform.position;savedRotation=sceneCamera.transform.rotation;savedFov=sceneCamera.fieldOfView;savedNear=sceneCamera.nearClipPlane;
            savedLock=Cursor.lockState;savedCursor=Cursor.visible;orbitEnabled=orbitCamera.enabled;orbitCamera.enabled=false;
            savedInputMode=InputSystem.settings.updateMode;InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            var root=islands.world.EnvironmentTransform;
            var island=islands.CurrentIsland;
            var spawn=root.TransformPoint(island.useWalkArrival?island.walkArrivalPoint:island.viewTarget);
            float heading=island.useWalkArrival?root.eulerAngles.y+island.walkArrivalYaw:savedRotation.eulerAngles.y;
            Physics.SyncTransforms();
            if (drop.HasValue)
            {
                spawn = drop.Value;
                heading = savedRotation.eulerAngles.y;
            }
            else
            {
                var hits=Physics.RaycastAll(spawn+Vector3.up*200,Vector3.down,400,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                foreach(var hit in hits)if(hit.transform.IsChildOf(root)&&hit.normal.y>.6f){spawn=hit.point+Vector3.up*.04f;break;}
            }
            navigation.Show(IslandUINavigation.Section.Walk);
            player=Instantiate(playerPrefab,spawn,Quaternion.identity);player.name="Walk In Player";
            player.Initialize(sceneCamera,spawn,heading);
            RefreshPerspectiveLabel();
            Backpack=player.GetComponentInChildren<WalkBackpack>(true);
            var world = islands.world;
            player.WorldRoot = world.worldRoot.transform;
            if(Backpack) Backpack.Bind(islands, world.buildingEditor);
            residents = new GameObject("Island residents").AddComponent<IslandResidents>();
            residents.transform.SetParent(islands.world.worldRoot.transform, false);
            residents.Initialize(player, world.worldRoot.transform, world.EnvironmentTransform,
                world.EnvironmentTransform.TransformPoint(world.CurrentIsland.viewTarget), islands.DayNight);
            islands.world.SeaSurface?.BeginWalk(player.GetComponent<CharacterController>(), sceneCamera);
        }
        void Update(){if(pausePanel)pausePanel.SetActive(player&&player.Paused);if(player&&!islands.CurrentIsland)Exit();}
        void LateUpdate()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline!=shadowPipeline)
            {
                RestoreShadowProfile();
                shadowPipeline=pipeline;
                if(!shadowPipeline)return;
                originalShadowDistance=shadowPipeline.shadowDistance;
                originalShadowResolution=shadowPipeline.mainLightShadowmapResolution;
                originalShadowCascades=shadowPipeline.shadowCascadeCount;
            }
            if(!shadowPipeline)return;
            bool walk=IsWalking;
            if(shadowProfileApplied&&shadowProfileWalk==walk)return;
            shadowPipeline.shadowDistance=walk?50f:240f;
            shadowPipeline.mainLightShadowmapResolution=walk?2048:4096;
            shadowPipeline.shadowCascadeCount=4;
            shadowProfileWalk=walk;
            shadowProfileApplied=true;
        }
        void RestoreShadowProfile()
        {
            if(shadowPipeline&&shadowProfileApplied)
            {
                shadowPipeline.shadowDistance=originalShadowDistance;
                shadowPipeline.mainLightShadowmapResolution=originalShadowResolution;
                shadowPipeline.shadowCascadeCount=originalShadowCascades;
            }
            shadowPipeline=null;
            shadowProfileApplied=false;
        }
        public void Exit()
        {
            if(!player)return;
            if (residents) { residents.gameObject.SetActive(false); Destroy(residents.gameObject); }
            player.EndInteractions();
            if(islands&&islands.world)
                islands.world.ResetInteractions(InteractionReset.WalkEnded);
            Backpack=null;
            player.gameObject.SetActive(false);Destroy(player.gameObject);player=null;
            if(sceneCamera){sceneCamera.transform.SetPositionAndRotation(savedPosition,savedRotation);sceneCamera.fieldOfView=savedFov;sceneCamera.nearClipPlane=savedNear;}
            if(orbitCamera)orbitCamera.enabled=orbitEnabled;Cursor.lockState=savedLock;Cursor.visible=savedCursor;
            InputSystem.settings.updateMode=savedInputMode;
            if(pausePanel)pausePanel.SetActive(false);if(navigation&&navigation.isActiveAndEnabled)navigation.Show(IslandUINavigation.Section.Browse);
        }
        void OnDisable(){Exit();RestoreShadowProfile();}
        void OnDestroy(){if(islands)islands.IslandClosed-=Exit;}
    }
}
