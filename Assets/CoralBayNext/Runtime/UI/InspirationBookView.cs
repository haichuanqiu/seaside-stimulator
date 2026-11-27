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
        public void Bind(Action close, Action<InspirationDefinition> photograph,
            Func<InspirationDefinition,bool> isComplete, Func<InspirationDefinition,bool> allowPhoto=null,
            Func<string,Texture2D> loadPhoto=null)
        {
            completed=isComplete;
            canPhotograph=allowPhoto;
            loadPhotograph=loadPhoto;
            closeButton.onClick.AddListener(()=>close());
            shutter.onClick.AddListener(()=>photograph(selected));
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
                title.text="这座岛暂时没有灵感";
                body.text=reward.text=caption.text=string.Empty;
                if(illustration){illustration.sprite=null;illustration.gameObject.SetActive(false);}
                return;
            }
            if (focus && entries.Contains(focus)) Select(focus);
            else Select(selected && entries.Contains(selected) && !completed(selected)
                ? selected : entries.Find(e=>!completed(e))??entries[0]);
        }
        void Select(InspirationDefinition entry)
        {
            selected=entry;
            for(int i=0;i<entries.Count;i++)
            {
                bool current=entries[i]==entry;
                rows[i].image.color=current?selectedColor:normalColor;
                rows[i].GetComponent<InspirationTile>().Tint(current?selectedInk:normalInk);
            }
            if (illustration)
            {
                ReleasePreview();
                var photo = loadPhotograph?.Invoke(entry.id);
                if (photo) photoPreview = Sprite.Create(photo, new Rect(0,0,photo.width,photo.height), new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect);
                illustration.sprite = photoPreview ? photoPreview : entry.illustration;
                illustration.gameObject.SetActive(illustration.sprite);
            }
            title.text=entry.title;body.text=entry.description;
            bool done=completed(entry);
            reward.text=done?"已收录":entry.publicationIncome>0?"发表收入   +"+entry.publicationIncome.ToString("N0"):"";
            shutter.interactable=canPhotograph?.Invoke(entry)??true;
            bool recording=entry.detection==InspirationDefinition.Detection.Recording;
            caption.text=!shutter.interactable?"完成建造并保存后拍摄":recording?(done?"再次录像":"前往录像"):(done?"再次拍摄":"前往拍摄");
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
