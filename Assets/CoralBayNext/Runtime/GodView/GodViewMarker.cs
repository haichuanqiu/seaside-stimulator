using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // A placed object owns its marker and supplies the details and footprint shown in Browse.
    public sealed class GodViewMarker : MonoBehaviour
    {
        public InspirationDefinition page;
        public string hoursKey;
        public string hours => GameText.Get(hoursKey);
        public string legendKey;
        public string legend => GameText.Get(legendKey);
        public Vector2 viewingRadii;
        public ResidentAttractionArea bonusArea;
        static readonly List<GodViewMarker> live = new();
        internal static IReadOnlyList<GodViewMarker> Live => live;
        ViewpointOverlay overlay;
        void OnEnable() => live.Add(this);
        void OnDisable()
        {
            live.Remove(this);
            if (overlay) { overlay.gameObject.SetActive(false); Destroy(overlay.gameObject); }
        }

        internal void Present(bool visible, ViewpointOverlay prefab, Transform hud, Camera camera,
            System.Action<InspirationDefinition> openPage)
        {
            if (!visible || !page || !prefab)
            {
                if (overlay && overlay.gameObject.activeSelf) overlay.Show(null, null);
                return;
            }
            if (!overlay)
            {
                overlay = Instantiate(prefab,hud,false);
                overlay.transform.SetAsFirstSibling();
                overlay.Bind(openPage);
            }
            if (!overlay.gameObject.activeSelf) overlay.Show(this,page);
            overlay.Project(camera);
        }

        internal bool CloseDetails() => overlay && overlay.CloseDetails();
        internal void CloseOtherDetails()
        {
            foreach (var other in live) if (other != this) other.CloseDetails();
        }
    }
}
