using System;
using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Director
{
    public sealed class ArrivalStationery : MonoBehaviour
    {
        internal const Key BookKey=Key.I, BuildKey=Key.B, WalkKey=Key.V, MapKey=Key.M, AtlasKey=Key.N, IncomeKey=Key.G;
        [SerializeField] GameObject letter, toolbar, toast, report;
        [SerializeField] Text toastTitle, toastLine, reportTitle, reportLine;
        [SerializeField] Button book, build, walk, map, invite, collect;
        [SerializeField] GameObject bookDot, buildDot;
        [SerializeField] RawImage print;
        [SerializeField] Button fileButton;
        float publicationStart;
        string publicationResult;
        public bool PublicationReady=>fileButton.interactable;
        public bool Reporting => report.activeSelf;

        [SerializeField] internal InspirationBookView notebook;
        [SerializeField] internal IslandChartView atlas;
        [SerializeField] internal Button atlasTab;
        [SerializeField] internal Text loadError;
        public void Bind(Action accept, Action openBook, Action openBuild, Action openWalk,
            Action openMap, Action openAtlas, Action collectIncome, Action dismissReport)
        {
            acceptButton.onClick.AddListener(() => accept());
            book.onClick.AddListener(() => openBook());
            build.onClick.AddListener(() => openBuild());
            walk.onClick.AddListener(() => openWalk());
            map.onClick.AddListener(() => openMap());
            invite.onClick.AddListener(() => openAtlas());
            collect.onClick.AddListener(() => collectIncome());
            fileButton.onClick.AddListener(() => dismissReport());
        }
        [SerializeField] Button acceptButton;
        public void Letter(bool show)=>letter.SetActive(show);
        public void Banner(string line,string title){toastLine.text=line;toastTitle.text=title;toast.SetActive(true);}
        public void HideBanner()=>toast.SetActive(false);
        public void Invite(bool value)=>invite.gameObject.SetActive(value);
        public void Hud(bool visible,bool allowBuild,bool allowWalk,bool allowMap,bool unread,bool newTools,long income)
        {
            toolbar.SetActive(visible);build.gameObject.SetActive(allowBuild);walk.gameObject.SetActive(allowWalk);
            map.gameObject.SetActive(allowMap);bookDot.SetActive(unread);buildDot.SetActive(newTools);
            collect.gameObject.SetActive(visible&&allowMap&&income>0);
            if(collect.gameObject.activeSelf)collect.GetComponentInChildren<Text>().text=$"{income:N0}   [{IncomeKey}]";
        }
        public void Report(InspirationDefinition entry,Texture photo,bool paid)
        {
            reportTitle.text=entry.title;
            publicationResult=paid?"曝光  "+entry.publicationViews.ToString("N0")+" 次\n新增预订  "+entry.publicationBookings+" 位\n营业收入  +"+entry.publicationIncome.ToString("N0"):"照片已收录";
            fileButton.GetComponentInChildren<Text>().text="收进灵感手记";
            publicationStart=Time.unscaledTime;
            fileButton.interactable=false;
            reportLine.text="正在发表…   0%";
            print.texture=photo;if(photo)print.GetComponent<AspectRatioFitter>().aspectRatio=photo.width/(float)photo.height;
            report.SetActive(true);
        }
        public void PaymentFailed(InspirationDefinition entry,Texture photo)
        {
            reportTitle.text=entry.title;print.texture=photo;
            reportLine.text="照片已保存。经营结算还未写入，请重试。";
            fileButton.interactable=true;fileButton.GetComponentInChildren<Text>().text="重试结算";
            report.SetActive(true);
        }
        public void UpdatePublication()
        {
            if(fileButton.interactable)return;
            float fraction=Mathf.Clamp01((Time.unscaledTime-publicationStart)/1.5f);
            if(fraction<1){reportLine.text="正在发表…   "+Mathf.FloorToInt(fraction*100)+"%";return;}
            reportLine.text=publicationResult;fileButton.interactable=true;
        }
        public void CloseReport(){print.texture=null;report.SetActive(false);}
    }
}
