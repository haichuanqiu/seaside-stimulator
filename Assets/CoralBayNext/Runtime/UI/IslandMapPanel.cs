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
            if(CanOpen!=null && !CanOpen())return;
            if(!islands||!islands.CurrentIsland||!nature||nature.CurrentProgress==null||!navigation)return;
            EnsureMap();ResetView();previousSection=navigation.Current;
            var player=IslandWalkPlayer.Active;wasMenuOpen=player&&player.MenuOpen;if(player)player.SetMenuOpen(true);
            if(miniMap)miniMap.SetActive(false);navigation.Show(IslandUINavigation.Section.Map);
            if(selected)selected.text="点击标记查看信息";Rebuild();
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
        void Rebuild()
        {
            if(!islands||!islands.CurrentIsland||!nature||nature.CurrentProgress==null)return;
            var island=islands.CurrentIsland;var sites=nature.Sites;
            if(islandName)islandName.text=island.displayName;
            if(terrain)terrain.text="地形特色\n"+(island.terrainFeatures==null||island.terrainFeatures.Length==0?"海岛 · 浅海":string.Join(" · ",island.terrainFeatures));
            if(known)known.text="已知海洋生态\n"+string.Join(" · ",sites.Select(s=>s.displayName).Distinct());
            if(progress)progress.text="自然资源发现  "+sites.Count(s=>nature.IsDiscovered(s.id))+" / "+sites.Length;
            for(int i=0;i<siteMarkers.Length;i++)
            {
                var button=siteMarkers[i];if(!button)continue;bool active=i<sites.Length;button.gameObject.SetActive(active);button.onClick.RemoveAllListeners();
                if(!active)continue;var site=sites[i];bool found=nature.IsDiscovered(site.id);var label=button.GetComponentInChildren<Text>(true);label.text=found?"●":"?";
                var image=button.GetComponent<Image>();image.color=found?new Color(.18f,.72f,.55f,1):new Color(.05f,.34f,.4f,1);
                button.onClick.AddListener(()=>selected.text=nature.IsDiscovered(site.id)?site.displayName+"\n已发现":"未知海洋生态\n尚未发现");
            }
            for(int i=0;i<miniSiteMarkers.Length;i++)
            {
                var label=miniSiteMarkers[i];if(!label)continue;bool active=i<sites.Length;label.gameObject.SetActive(active);if(active)label.text=nature.IsDiscovered(sites[i].id)?"●":"?";
            }
            if(sites.Length>siteMarkers.Length||sites.Length>miniSiteMarkers.Length)Debug.LogError("地图标记数量不足，请在场景中增加预置标记。");
            PositionMarkers();
        }
        void Update()
        {
            BindPlayer(IslandWalkPlayer.Active);
            if(notification){bool show=nature&&nature.LastDiscovery!=null&&Time.unscaledTime<nature.LastDiscoveryUntil;notification.gameObject.SetActive(show);if(show)notification.text="发现  "+nature.LastDiscovery;}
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
