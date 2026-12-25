using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class IslandClockView : MonoBehaviour
    {
        [SerializeField] IslandController island;
        [SerializeField] Slider timeline;
        [SerializeField] Text clockLabel;

        CanvasGroup visibility;

        void Awake() => visibility = GetComponent<CanvasGroup>();

        void OnEnable()
        {
            timeline.onValueChanged.AddListener(Seek);
            UpdateVisibility();
        }
        void OnDisable() => timeline.onValueChanged.RemoveListener(Seek);

        bool UpdateVisibility()
        {
            var editor = island && island.islandScope && island.islandScope.buildings
                ? island.islandScope.buildings.editor : null;
            bool visible = editor && editor.IsEditing && (string.IsNullOrEmpty(editor.SelectedId) ||
                editor.Session.Document.Find(editor.SelectedId) is PearlTide.Model.Buildings.AreaLayerNode);
            visibility.alpha = visible ? 1f : 0f;
            visibility.interactable = visible;
            visibility.blocksRaycasts = visible;
            return visible;
        }

        void LateUpdate()
        {
            if (!UpdateVisibility()) return;
            var clock = island.DayNight;
            timeline.interactable = clock != null;
            if (clock == null)
            {
                clockLabel.text = "--:--";
                return;
            }

            int minute = Mathf.Clamp(Mathf.FloorToInt(clock.Hour * 60f), 0, 1439);
            timeline.SetValueWithoutNotify(minute);
            clockLabel.text = $"{minute / 60:00}:{minute % 60:00}";
        }

        void Seek(float minute) { if (UpdateVisibility()) island.DayNight?.SetHour(minute / 60f); }
    }
}
