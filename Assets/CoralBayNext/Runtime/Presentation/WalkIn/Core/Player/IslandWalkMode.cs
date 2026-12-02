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
        Button settingsButton;
        GameObject qualityPanel;
        readonly Button[] qualityButtons = new Button[4];
        static readonly string[] QualityNames = { "低", "中", "高", "极高" };
        const string QualityPreference = "CoralBayNext.Display.QualitySelection";
        public static bool UltraQuality { get; private set; }
        float originalRenderScale, originalLodBias;
        bool appliedUltra;
        void OnEnable()
        {
            SetUltra(PlayerPrefs.GetInt(QualityPreference,2)==3);
        }
        static void SetUltra(bool enabled)
        {
            UltraQuality = enabled;
            Shader.SetGlobalFloat("_CoralBayUltraQuality",enabled ? 1f : 0f);
        }
        void Start(){ConfigurePerspectiveSetting();ConfigureQualitySettings();exit.onClick.AddListener(Exit);resume.onClick.AddListener(()=>{if(player)player.SetPaused(false);});islands.IslandClosed+=Exit;}
        Button MenuButton(Transform parent,string caption,Vector2 position,Vector2 size)
        {
            var button = Instantiate(resume,parent);
            button.name = caption;
            button.onClick = new Button.ButtonClickedEvent();
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var label = button.GetComponentInChildren<Text>();
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = caption;
            return button;
        }
        void ConfigureQualitySettings()
        {
            settingsButton = MenuButton(pausePanel.transform,"设置",new Vector2(0,-118),new Vector2(300,60));
            settingsButton.onClick.AddListener(()=>ShowSettings(true));
            qualityPanel = new GameObject("Display settings",typeof(RectTransform),typeof(Image));
            var card = (RectTransform)qualityPanel.transform;
            card.SetParent(pausePanel.transform,false);
            card.sizeDelta = new Vector2(570,275);
            qualityPanel.GetComponent<Image>().color = new Color(.035f,.19f,.22f,.99f);
            var title = Instantiate(resume.GetComponentInChildren<Text>(),card);
            title.text = "设置   /   画质";
            title.alignment = TextAnchor.MiddleCenter;
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(.5f,.5f);
            title.rectTransform.anchoredPosition = Vector2.up*83;
            title.rectTransform.sizeDelta = new Vector2(450,50);
            for (int i=0;i<qualityButtons.Length;i++)
            {
                int index = i;
                qualityButtons[i] = MenuButton(card,QualityNames[i],new Vector2((i-1.5f)*124,0),new Vector2(110,55));
                qualityButtons[i].onClick.AddListener(()=>{
                    PlayerPrefs.SetInt(QualityPreference,index);
                    SetUltra(index==3);
                    PlayerPrefs.Save();
                    HighlightQuality(index);
                });
            }
            MenuButton(card,"返回",new Vector2(0,-85),new Vector2(150,48)).onClick.AddListener(()=>ShowSettings(false));
            qualityPanel.SetActive(false);
        }
        void HighlightQuality(int selected)
        {
            for(int i=0;i<qualityButtons.Length;i++)
            {
                var button = qualityButtons[i];
                button.targetGraphic.color = i==selected ? new Color(.98f,.78f,.44f) : new Color(.12f,.33f,.35f);
                button.GetComponentInChildren<Text>().color = i==selected ? new Color(.09f,.17f,.17f) : Color.white;
            }
        }
        void ShowSettings(bool open)
        {
            qualityPanel.SetActive(open);
            foreach (Transform child in pausePanel.transform)
                if (child.gameObject!=qualityPanel) child.gameObject.SetActive(!open);
            if(open)
            {
                int selected = Mathf.Clamp(PlayerPrefs.GetInt(QualityPreference,2),0,3);
                HighlightQuality(selected);
                qualityButtons[selected].Select();
            }
            else if (pausePanel.activeInHierarchy) settingsButton.Select();
        }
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
        void Update()
        {
            bool paused = player && player.Paused;
            if(pausePanel)pausePanel.SetActive(paused);
            if(!paused && qualityPanel.activeSelf) ShowSettings(false);
            if(paused && Keyboard.current?.sKey.wasPressedThisFrame==true && !qualityPanel.activeSelf) ShowSettings(true);
            if(player&&!islands.CurrentIsland)Exit();
        }
        void LateUpdate()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline!=shadowPipeline)
            {
                RestoreShadowProfile();
                shadowPipeline=pipeline;
                if(!shadowPipeline)return;
                originalRenderScale=shadowPipeline.renderScale;
                originalLodBias=QualitySettings.lodBias;
                originalShadowDistance=shadowPipeline.shadowDistance;
                originalShadowResolution=shadowPipeline.mainLightShadowmapResolution;
                originalShadowCascades=shadowPipeline.shadowCascadeCount;
            }
            if(!shadowPipeline)return;
            bool walk=IsWalking;
            if(shadowProfileApplied&&shadowProfileWalk==walk&&appliedUltra==UltraQuality)return;
            appliedUltra=UltraQuality;
            shadowPipeline.renderScale=UltraQuality?Mathf.Max(originalRenderScale,1.5f):originalRenderScale;
            QualitySettings.lodBias=UltraQuality?Mathf.Max(originalLodBias,3f):originalLodBias;
            shadowPipeline.shadowDistance=UltraQuality?(walk?110f:320f):(walk?50f:240f);
            shadowPipeline.mainLightShadowmapResolution=UltraQuality?Mathf.Min(SystemInfo.maxTextureSize,8192):(walk?2048:4096);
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
                shadowPipeline.renderScale=originalRenderScale;
                QualitySettings.lodBias=originalLodBias;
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
        void OnDisable(){Exit();RestoreShadowProfile();SetUltra(false);}
        void OnDestroy(){if(islands)islands.IslandClosed-=Exit;}
    }
}
