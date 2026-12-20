using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class InspirationBookView : MonoBehaviour
    {
        [SerializeField] Color selectedColor=new Color32(26,91,90,255), normalColor=new Color32(230,205,163,255), selectedInk=new Color32(249,235,205,255), normalInk=new Color32(26,91,90,255);
        Func<InspirationDefinition,bool> completed;
        List<InspirationDefinition> entries;
        readonly List<Button> rows=new List<Button>();
        [SerializeField] Text title,body,reward,caption;
        [SerializeField] Button shutter;
        [SerializeField] Image illustration;
        Func<InspirationDefinition,bool> canPhotograph;
        Func<string,Texture2D> loadPhotograph;
        Sprite photoPreview;
        InspirationDefinition selected;
        public string SelectedId => selected?.id;
        public Button PhotoButton => shutter;
        public Button CloseButton => closeButton;
        [SerializeField] Button closeButton, tile;
        public void Bind(Action close, Action<InspirationDefinition> photograph, Func<InspirationDefinition, bool> isComplete, Func<InspirationDefinition, bool> allowPhoto = null, Func<string, Texture2D> loadPhoto = null)
        {
            completed = isComplete;
            canPhotograph = allowPhoto;
            loadPhotograph = loadPhoto;
            closeButton.onClick.AddListener(delegate
            {
                close();
            });
            shutter.onClick.AddListener(delegate
            {
                photograph(selected);
            });
            Image[] componentsInChildren = shutter.GetComponentsInChildren<Image>(true);
            foreach (Image image in componentsInChildren)
            {
                if (!(image == shutter.image) && (bool)image.sprite)
                {
                    RectTransform rectTransform = image.rectTransform;
                    Vector2 vector2 = (rectTransform.pivot = Vector2.one * 0.5f);
                    Vector2 anchorMin = (rectTransform.anchorMax = vector2);
                    rectTransform.anchorMin = anchorMin;
                    rectTransform.sizeDelta = Vector2.one * 31f;
                    rectTransform.anchoredPosition = Vector2.zero;
                    ((RectTransform)shutter.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 68f);
                    shutter.gameObject.AddComponent<IconButtonCaption>().Bind(image, caption);
                    break;
                }
            }
        }
        public void Open(IEnumerable<InspirationDefinition> available, InspirationDefinition focus = null)
        {
            entries=new List<InspirationDefinition>(available);
            gameObject.SetActive(true);
            for(int i=0;i<entries.Count;i++)
            {
                var entry=entries[i];
                if(i==rows.Count)
                {
                    var button=Instantiate(tile,tile.transform.parent,false);
                    int index=i;
                    button.onClick.AddListener(()=>Select(entries[index]));
                    rows.Add(button);
                }
                var row=rows[i];
                row.gameObject.SetActive(true);
                row.GetComponent<InspirationTile>().Show(entry,completed(entry));
            }
            for(int i=entries.Count;i<rows.Count;i++) rows[i].gameObject.SetActive(false);
            shutter.gameObject.SetActive(entries.Count>0);
            if(entries.Count==0)
            {
                selected=null;
                title.text=GameText.Get("InspirationBookView.Open");
                body.text=reward.text=caption.text=string.Empty;
                if(illustration){illustration.sprite=null;illustration.gameObject.SetActive(false);}
                return;
            }
            if (focus && entries.Contains(focus)) Select(focus);
            else Select(selected && entries.Contains(selected) && !completed(selected)
                ? selected : entries.Find(e=>!completed(e))??entries[0]);
        }
        private void Select(InspirationDefinition entry)
        {
            selected = entry;
            for (int i = 0; i < entries.Count; i++)
            {
                bool flag = entries[i] == entry;
                rows[i].image.color = (flag ? selectedColor : normalColor);
                rows[i].GetComponent<InspirationTile>().Tint(flag ? selectedInk : normalInk);
            }
            if ((bool)illustration)
            {
                ReleasePreview();
                Texture2D texture2D = loadPhotograph?.Invoke(entry.id);
                if ((bool)texture2D)
                {
                    photoPreview = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
                }
                illustration.sprite = (photoPreview ? photoPreview : entry.illustration);
                illustration.gameObject.SetActive(illustration.sprite);
            }
            title.text = entry.title;
            body.text = entry.description;
            bool flag2 = completed(entry);
            reward.text = (flag2 ? GameText.Get("InspirationBookView.Select") : ((entry.publicationIncome > 0) ? (GameText.Get("InspirationBookView.Select.2") + entry.publicationIncome.ToString("N0")) : ""));
            shutter.interactable = canPhotograph?.Invoke(entry) ?? true;
            if (!shutter.interactable)
            {
                reward.text = (string.IsNullOrEmpty(reward.text) ? GameText.Get("InspirationBookView.Select.3") : (reward.text + GameText.Get("InspirationBookView.Select.4")));
            }
            bool flag3 = entry.detection == InspirationDefinition.Detection.Recording;
            caption.text = ((!shutter.interactable) ? GameText.Get("InspirationBookView.Select.3") : ((!flag3) ? (flag2 ? GameText.Get("InspirationBookView.Select.5") : GameText.Get("ui.photo")) : (flag2 ? GameText.Get("InspirationBookView.Select.6") : GameText.Get("InspirationBookView.Select.7"))));
        }

        void OnDisable() => ReleasePreview();
        void ReleasePreview()
        {
            if (!photoPreview) return;
            illustration.sprite = null;
            Destroy(photoPreview.texture);
            Destroy(photoPreview);
            photoPreview = null;
        }
    }
}
