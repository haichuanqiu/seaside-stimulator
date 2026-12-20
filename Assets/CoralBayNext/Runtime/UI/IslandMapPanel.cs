using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class IslandMapPanel : MonoBehaviour
    {
        public IslandController islands;
        public IslandNatureManager nature;
        public IslandUINavigation navigation;
        public GameObject panel,miniMap;
        public RawImage mapImage,miniImage;
        public RectTransform markerLayer,playerMarker,miniMarkerLayer,miniPlayerMarker;
        public Button[] siteMarkers;
        public Text[] miniSiteMarkers;
        public MapRangeCircle[] siteRanges,miniSiteRanges;
        public Text islandName,terrain,known,progress,selected,notification;
        Image mapArtwork, miniArtwork;
        Vector2 viewCenter;
        float viewHalfSize;
        IslandWalkPlayer tracked;
        ArrivalIslandDefinition configuredIsland;
        IslandUINavigation.Section previousSection;
        bool wasMenuOpen;
        Vector3 mapCenter;
        float maxHalfSize;

        void Start()
        {
            if(panel)panel.SetActive(false);if(miniMap)miniMap.SetActive(false);
            if(nature)nature.Changed+=OnNatureChanged;if(islands)islands.IslandClosed+=OnIslandClosed;
            if(notification)notification.gameObject.SetActive(false);
        }
        void OnDestroy()
        {
            BindPlayer(null);if(nature)nature.Changed-=OnNatureChanged;if(islands)islands.IslandClosed-=OnIslandClosed;
        }
        void OnDisable(){Close();if(miniMap)miniMap.SetActive(false);BindPlayer(null);}
        void BindPlayer(IslandWalkPlayer player)
        {
            if(tracked==player)return;if(tracked)tracked.MapToggleRequested-=ToggleFromPlayer;
            tracked=player;if(tracked)tracked.MapToggleRequested+=ToggleFromPlayer;
        }
        void ToggleFromPlayer()
        {
            if(panel&&panel.activeSelf){Close();return;}
            if(tracked&&(tracked.MenuOpen||tracked.Paused))return;Open();
        }
        void EnsureMap()
        {
            var island=islands.CurrentIsland;if(!island||!nature||nature.CurrentProgress==null)return;
            if(configuredIsland!=island)
            {
                configuredIsland=island;mapCenter=islands.world.EnvironmentTransform.TransformPoint(island.viewTarget);maxHalfSize=Mathf.Max(20,island.mapHalfSize);
                if (!mapArtwork) mapArtwork = CreateArtwork(mapImage);
                if (!miniArtwork) miniArtwork = CreateArtwork(miniImage);
                mapArtwork.sprite = miniArtwork.sprite = island.localMapSprite;
                mapArtwork.enabled = miniArtwork.enabled = island.localMapSprite != null;
                ResetView();
                Rebuild();
            }
        }
        static Image CreateArtwork(RawImage viewport)
        {
            viewport.color = new Color(.03f,.32f,.42f);
            var image = new GameObject("Map artwork",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(viewport.transform,false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.raycastTarget = false;
            image.useSpriteMesh = true;
            return image;
        }
        void ResetView()
        {
            viewCenter = new Vector2(mapCenter.x,mapCenter.z);
            viewHalfSize = maxHalfSize;
            UpdateMapCrop();
        }
        void UpdateMapCrop()
        {
            float extent = maxHalfSize - viewHalfSize;
            viewCenter.x = Mathf.Clamp(viewCenter.x,mapCenter.x-extent,mapCenter.x+extent);
            viewCenter.y = Mathf.Clamp(viewCenter.y,mapCenter.z-extent,mapCenter.z+extent);
            float span = viewHalfSize / maxHalfSize;
            var offset = (viewCenter - new Vector2(mapCenter.x,mapCenter.z)) / (2 * maxHalfSize);
            if (!mapArtwork) return;
            var rect = mapArtwork.rectTransform;
            var center = Vector2.one * .5f - offset / span;
            rect.anchorMin = center - Vector2.one * (.5f / span);
            rect.anchorMax = center + Vector2.one * (.5f / span);
        }
        public Func<bool> CanOpen { get; set; }
        public void Open()
        {
            if ((CanOpen == null || CanOpen()) && (bool)islands && (bool)islands.CurrentIsland && (bool)nature && nature.CurrentProgress != null && (bool)navigation)
            {
                EnsureMap();
                ResetView();
                previousSection = navigation.Current;
                IslandWalkPlayer active = IslandWalkPlayer.Active;
                wasMenuOpen = (bool)active && active.MenuOpen;
                if ((bool)active)
                {
                    active.SetMenuOpen(true);
                }
                if ((bool)miniMap)
                {
                    miniMap.SetActive(false);
                }
                navigation.Show(IslandUINavigation.Section.Map);
                if ((bool)selected)
                {
                    selected.text = string.Empty;
                }
                Rebuild();
            }
        }
        public void Close()
        {
            if(!panel||!panel.activeSelf)return;
            if(navigation&&islands&&islands.CurrentIsland&&navigation.Current==IslandUINavigation.Section.Map)navigation.Show(previousSection);else panel.SetActive(false);
            var player=IslandWalkPlayer.Active;if(player)player.SetMenuOpen(wasMenuOpen);
            ResetView();
        }
        void OnIslandClosed()
        {
            if(panel&&panel.activeSelf)panel.SetActive(false);if(miniMap)miniMap.SetActive(false);
            configuredIsland=null;BindPlayer(null);
        }
        void OnNatureChanged(){if(islands&&islands.CurrentIsland&&nature&&nature.CurrentProgress!=null)Rebuild();}
        private void Rebuild()
        {
            if (!islands || !islands.CurrentIsland || !nature || nature.CurrentProgress == null)
            {
                return;
            }
            ArrivalIslandDefinition currentIsland = islands.CurrentIsland;
            NatureDiscoveryPoint[] sites = nature.Sites;
            if ((bool)islandName)
            {
                islandName.text = currentIsland.displayName;
            }
            if ((bool)terrain)
            {
                terrain.text = ((currentIsland.terrainFeatureKeys == null || currentIsland.terrainFeatureKeys.Length == 0) ? GameText.Get("IslandMapPanel.Rebuild") : string.Join(" · ", currentIsland.terrainFeatures));
            }
            if ((bool)known)
            {
                known.text = string.Join(" · ", (from s in sites
                    where nature.IsDiscovered(s.id)
                    select s.displayName).Distinct());
            }
            if ((bool)progress)
            {
                progress.text = GameText.Get("IslandMapPanel.Rebuild.2") + sites.Count((NatureDiscoveryPoint s) => nature.IsDiscovered(s.id)) + " / " + sites.Length;
            }
            for (int i = 0; i < siteMarkers.Length; i++)
            {
                Button button = siteMarkers[i];
                if (!button)
                {
                    continue;
                }
                bool flag = i < sites.Length;
                button.gameObject.SetActive(flag);
                button.onClick.RemoveAllListeners();
                if (flag)
                {
                    NatureDiscoveryPoint site = sites[i];
                    bool flag2 = nature.IsDiscovered(site.id);
                    Text componentInChildren = button.GetComponentInChildren<Text>(true);
                    componentInChildren.text = (flag2 ? "●" : "?");
                    Image component = button.GetComponent<Image>();
                    component.color = (flag2 ? new Color(0.18f, 0.72f, 0.55f, 1f) : new Color(0.05f, 0.34f, 0.4f, 1f));
                    button.onClick.AddListener(delegate
                    {
                        selected.text = (nature.IsDiscovered(site.id) ? (site.displayName + GameText.Get("IslandMapPanel.Rebuild.3")) : GameText.Get("IslandMapPanel.Rebuild.4"));
                    });
                }
            }
            for (int j = 0; j < miniSiteMarkers.Length; j++)
            {
                Text text = miniSiteMarkers[j];
                if ((bool)text)
                {
                    bool flag3 = j < sites.Length;
                    text.gameObject.SetActive(flag3);
                    if (flag3)
                    {
                        text.text = (nature.IsDiscovered(sites[j].id) ? "●" : "?");
                    }
                }
            }
            if (sites.Length > siteMarkers.Length || sites.Length > miniSiteMarkers.Length)
            {
                Debug.LogError("地图标记数量不足，请在场景中增加预置标记。");
            }
            PositionMarkers();
        }
        void Update()
        {
            BindPlayer(IslandWalkPlayer.Active);
            if(notification){bool show=nature&&nature.LastDiscovery!=null&&Time.unscaledTime<nature.LastDiscoveryUntil;notification.gameObject.SetActive(show);if(show)notification.text=GameText.Get("IslandMapPanel.Update")+nature.LastDiscovery;}
            bool modal=panel&&panel.activeSelf;
            if(modal&&Keyboard.current?.escapeKey.wasPressedThisFrame==true){Close();modal=false;}
            bool showMini=!modal&&(CanOpen?.Invoke()??true)&&tracked&&tracked.IsSwimming&&navigation&&navigation.Current==IslandUINavigation.Section.Walk&&islands&&islands.CurrentIsland;
            if(showMini){EnsureMap();if(miniMap&&!miniMap.activeSelf)miniMap.SetActive(true);}
            else if(miniMap&&miniMap.activeSelf)miniMap.SetActive(false);
        }
        void LateUpdate()
        {
            bool modal=panel&&panel.activeSelf;
            bool showMini=!modal&&miniMap&&miniMap.activeSelf&&tracked;
            if(modal||showMini)PositionMarkers();
        }
        void PositionMarkers()
        {
            if(maxHalfSize<=0||!nature||nature.CurrentProgress==null||!islands.CurrentIsland)return;
            var sites=nature.Sites;
            for(int i=0;i<sites.Length;i++)
            {
                var point=nature.WorldPosition(sites[i]);
                if(i<siteMarkers.Length&&siteMarkers[i])Place((RectTransform)siteMarkers[i].transform,markerLayer,point);
                if(i<miniSiteMarkers.Length&&miniSiteMarkers[i])Place(miniSiteMarkers[i].rectTransform,miniMarkerLayer,point);
                if(siteRanges!=null&&i<siteRanges.Length)SizeRange(siteRanges[i],markerLayer,sites[i].WorldRadius);
                if(miniSiteRanges!=null&&i<miniSiteRanges.Length)SizeRange(miniSiteRanges[i],miniMarkerLayer,sites[i].WorldRadius);
            }
            var player=IslandWalkPlayer.Active;
            if(playerMarker){playerMarker.gameObject.SetActive(player);if(player){Place(playerMarker,markerLayer,player.transform.position);playerMarker.localRotation=Quaternion.Euler(0,0,-player.transform.eulerAngles.y);}}
            if(miniPlayerMarker){miniPlayerMarker.gameObject.SetActive(player);if(player){Place(miniPlayerMarker,miniMarkerLayer,player.transform.position);miniPlayerMarker.localRotation=Quaternion.Euler(0,0,-player.transform.eulerAngles.y);}}
        }
        void Place(RectTransform marker,RectTransform layer,Vector3 world)
        {
            if(!marker||!layer)return;
            bool mini = layer == miniMarkerLayer;
            var center = mini ? new Vector2(mapCenter.x,mapCenter.z) : viewCenter;
            float span = 2 * (mini ? maxHalfSize : viewHalfSize);
            var offset = (new Vector2(world.x,world.z) - center) / span;
            marker.anchoredPosition = Vector2.Scale(offset,layer.rect.size);
        }
        void SizeRange(MapRangeCircle circle,RectTransform layer,float worldRadius)
        {
            if(!circle||!layer)return;
            float halfSize = layer == miniMarkerLayer ? maxHalfSize : viewHalfSize;
            float diameter=worldRadius*layer.rect.height/halfSize;var rect=circle.rectTransform;
            if(Mathf.Abs(rect.sizeDelta.x-diameter)>.1f)rect.sizeDelta=new Vector2(diameter,diameter);
        }
        public void Pan(Vector2 delta)
        {
            if(!panel.activeSelf)return;
            viewCenter -= delta * (2 * viewHalfSize / Mathf.Max(1,mapImage.rectTransform.rect.height));
            UpdateMapCrop();
        }
        public void Zoom(float delta)
        {
            if(!panel.activeSelf)return;
            viewHalfSize = Mathf.Clamp(viewHalfSize*Mathf.Pow(.85f,delta),maxHalfSize*.25f,maxHalfSize);
            UpdateMapCrop();
        }
    }
}
