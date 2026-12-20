using System;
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
        static readonly string[] QualityKeys = { "IslandWalkMode.IslandWalkMode", "IslandWalkMode.IslandWalkMode.2", "quality.high", "IslandWalkMode.IslandWalkMode.3" };
        const string QualityPreference = "CoralBayNext.Display.QualitySelection";
        public static bool UltraQuality { get; private set; }
        public static bool DenseGrass { get; private set; }
        float originalRenderScale, originalLodBias;
        bool appliedUltra;
        void OnEnable()
        {
            SetQualityTier(PlayerPrefs.GetInt(QualityPreference,2));
        }
        static void SetQualityTier(int tier)
        {
            DenseGrass = tier >= 2;
            bool enabled = tier == 3;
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
        private void ConfigureQualitySettings()
        {
            settingsButton = MenuButton(resume.transform.parent, GameText.Get("IslandWalkMode.ConfigureQualitySettings"), new Vector2(0f, -39f), new Vector2(276f, 44f));
            settingsButton.image.color = IslandPaper.Row;
            settingsButton.onClick.AddListener(delegate
            {
                ShowSettings(open: true);
            });
            qualityPanel = new GameObject("Display settings", typeof(RectTransform), typeof(Image));
            RectTransform rectTransform = (RectTransform)qualityPanel.transform;
            rectTransform.SetParent(pausePanel.transform, false);
            rectTransform.sizeDelta = new Vector2(570f, 275f);
            qualityPanel.GetComponent<Image>().color = IslandPaper.Paper;
            Text text = UnityEngine.Object.Instantiate(resume.GetComponentInChildren<Text>(), rectTransform);
            text.text = GameText.Get("IslandWalkMode.ConfigureQualitySettings.2");
            text.color = IslandPaper.Ink;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            RectTransform rectTransform2 = text.rectTransform;
            RectTransform rectTransform3 = text.rectTransform;
            Vector2 vector2 = (text.rectTransform.pivot = new Vector2(0.5f, 0.5f));
            Vector2 anchorMin = (rectTransform3.anchorMax = vector2);
            rectTransform2.anchorMin = anchorMin;
            text.rectTransform.anchoredPosition = Vector2.up * 83f;
            text.rectTransform.sizeDelta = new Vector2(450f, 50f);
            for (int i = 0; i < qualityButtons.Length; i++)
            {
                int index = i;
                qualityButtons[i] = MenuButton(rectTransform, GameText.Get(QualityKeys[i]), new Vector2(((float)i - 1.5f) * 124f, 0f), new Vector2(110f, 55f));
                qualityButtons[i].onClick.AddListener(delegate
                {
                    PlayerPrefs.SetInt("CoralBayNext.Display.QualitySelection", index);
                    SetQualityTier(index);
                    PlayerPrefs.Save();
                    HighlightQuality(index);
                });
            }
            MenuButton(rectTransform, GameText.Get("ui.back"), new Vector2(0f, -85f), new Vector2(150f, 48f)).onClick.AddListener(delegate
            {
                ShowSettings(open: false);
            });
            qualityPanel.SetActive(false);
        }
        private void HighlightQuality(int selected)
        {
            for (int i = 0; i < qualityButtons.Length; i++)
            {
                Button button = qualityButtons[i];
                button.targetGraphic.color = ((i == selected) ? IslandPaper.Teal : IslandPaper.Row);
                button.GetComponentInChildren<Text>().color = ((i == selected) ? IslandPaper.Paper : IslandPaper.Ink);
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
        private void ConfigurePerspectiveSetting()
        {
            Button button = MenuButton(resume.transform.parent, GameText.Get("IslandWalkMode.ConfigurePerspectiveSetting"), new Vector2(0f, 13f), new Vector2(276f, 44f));
            button.name = "Walk Perspective Setting";
            button.image.color = IslandPaper.Row;
            perspectiveLabel = button.GetComponentInChildren<Text>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(delegate
            {
                if ((bool)player)
                {
                    player.SetThirdPerson(!player.ThirdPerson);
                    RefreshPerspectiveLabel();
                }
            });
        }
        private void RefreshPerspectiveLabel()
        {
            perspectiveLabel.text = (player.ThirdPerson ? GameText.Get("IslandWalkMode.RefreshPerspectiveLabel") : GameText.Get("IslandWalkMode.RefreshPerspectiveLabel.2"));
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
        public void EnterOnShip(Transform ship, Quaternion look) =>
            Enter(ship.TransformPoint(ArrivalVoyage.DeckSpawn) + Vector3.up * .04f, look, ship);

        void Enter(Vector3? drop, Quaternion? arrivalLook = null, Transform vessel = null)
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
                heading = (arrivalLook ?? savedRotation).eulerAngles.y;
            }
            else
            {
                var hits=Physics.RaycastAll(spawn+Vector3.up*200,Vector3.down,400,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                foreach(var hit in hits)if(hit.transform.IsChildOf(root)&&hit.normal.y>.6f){spawn=hit.point+Vector3.up*.04f;break;}
            }
            navigation.Show(IslandUINavigation.Section.Walk);
            player=Instantiate(playerPrefab,spawn,Quaternion.identity);player.name="Walk In Player";
            player.Initialize(sceneCamera,spawn,heading, vessel, arrivalLook);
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
        void OnDisable(){Exit();RestoreShadowProfile();SetQualityTier(0);}
        void OnDestroy(){if(islands)islands.IslandClosed-=Exit;}
    }
}
