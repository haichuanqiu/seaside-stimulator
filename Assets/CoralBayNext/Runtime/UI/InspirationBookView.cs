using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class InspirationBookView : MonoBehaviour
    {
        [SerializeField] Color selectedColor=new Color32(26,91,90,255), normalColor=new Color32(230,205,163,255), selectedInk=new Color32(249,235,205,255), normalInk=new Color32(26,91,90,255);
        IslandController island;
        Func<InspirationDefinition,bool> completed;
        List<InspirationDefinition> entries;
        readonly List<Button> rows=new List<Button>();
        [SerializeField] Text title,body,requirements,reward,caption;
        [SerializeField] Button shutter;
        InspirationDefinition selected;
        [SerializeField] Button closeButton, tile;
        public void Bind(IslandController controller, Action close, Action<InspirationDefinition> photograph,
            Func<InspirationDefinition,bool> isComplete)
        {
            island=controller;
            completed=isComplete;
            closeButton.onClick.AddListener(()=>close());
            shutter.onClick.AddListener(()=>photograph(selected));
        }
        public void Open(IEnumerable<InspirationDefinition> available)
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
            if(entries.Count>0)Select(entries.Find(e=>!completed(e))??entries[0]);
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
            title.text=entry.title;body.text=entry.description;
            bool prepared=true;
            if(entry.photoCheckerPrefab is PostcardPhotoChecker postcard)
            {
                var result=PostcardConditions.Inspect(postcard.subject,island,null);
                prepared=result.Prepared;requirements.text="拍摄要求\n"+result.SiteLine+"\n"+result.FrameLine;
            }
            else requirements.text="拍摄要求\n"+entry.description;
            bool done=completed(entry);
            reward.text=done?"已收录":entry.publicationIncome>0?"发表收入   +"+entry.publicationIncome.ToString("N0"):"";
            shutter.interactable=prepared;
            caption.text=prepared?(done?"再次拍摄":"前往拍摄"):"等待布置完成";
        }
    }
}
