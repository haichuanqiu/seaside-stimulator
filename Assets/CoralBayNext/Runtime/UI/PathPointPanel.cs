using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    internal static class PathPointPanel
    {
        internal static void Bind(GameObject panel, Text point, Button previous, Button next, Button insert, Button remove, Button finish, Behaviour[] precisionDetails)
        {
            RectTransform rect = (RectTransform)panel.transform;
            Vector2 fullSize = rect.rect.size;
            Component[] controls = new Component[6] { previous, point, next, insert, remove, finish };
            Vector2[] positions = new Vector2[controls.Length];
            Vector2[] sizes = new Vector2[controls.Length];
            for (int i = 0; i < controls.Length; i++)
            {
                RectTransform rectTransform = (RectTransform)controls[i].transform;
                positions[i] = rectTransform.anchoredPosition;
                sizes[i] = rectTransform.sizeDelta;
            }
            bool expanded = false;
            Button toggle = IslandBuildingEditor.PaperButton(insert, panel.transform, GameText.Get("HouseEditorUI.BuildBuildingMode.3"), null);
            BuildActionIcon.Bind(toggle, BuildActionIcon.Action.Options);
            BuildActionIcon.Bind(finish, BuildActionIcon.Action.Done);
            Selectable[] componentsInChildren = panel.GetComponentsInChildren<Selectable>(true);
            foreach (Selectable selectable in componentsInChildren)
            {
                selectable.navigation = new Navigation
                {
                    mode = Navigation.Mode.Automatic
                };
            }
            toggle.onClick.AddListener(delegate
            {
                expanded = !expanded;
                Layout();
            });
            Layout();
            void Layout()
            {
                Behaviour[] array = precisionDetails;
                foreach (Behaviour behaviour in array)
                {
                    behaviour.gameObject.SetActive(expanded);
                }
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, expanded ? fullSize.x : 270f);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, expanded ? fullSize.y : 146f);
                if (expanded)
                {
                    for (int l = 0; l < controls.Length; l++)
                    {
                        RectTransform rectTransform2 = (RectTransform)controls[l].transform;
                        rectTransform2.anchoredPosition = positions[l];
                        rectTransform2.sizeDelta = sizes[l];
                    }
                }
                else
                {
                    IslandBuildingEditor.TopLeft(previous, 12f, 55f, 40f, 34f);
                    IslandBuildingEditor.TopLeft(point, 54f, 55f, 162f, 34f);
                    IslandBuildingEditor.TopLeft(next, 218f, 55f, 40f, 34f);
                    IslandBuildingEditor.TopLeft(insert, 12f, 98f, 119f, 36f);
                    IslandBuildingEditor.TopLeft(remove, 139f, 98f, 119f, 36f);
                    IslandBuildingEditor.TopLeft(finish, 218f, 9f, 40f, 34f);
                }
                IslandBuildingEditor.TopLeft(toggle, expanded ? 246 : 171, 9f, 40f, 34f);
                IslandBuildingEditor.Caption(toggle, expanded ? GameText.Get("HouseEditorUI.BuildBuildingMode.2") : GameText.Get("HouseEditorUI.BuildBuildingMode.3"));
            }
        }
    }
}
