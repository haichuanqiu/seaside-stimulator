using System.Collections.Generic;
using TMPro;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class ArrivalStationery : MonoBehaviour
    {
        internal const Key BookKey=Key.I, BuildKey=Key.B, WalkKey=Key.V, MapKey=Key.M, AtlasKey=Key.N, IncomeKey=Key.G;
        [SerializeField] GameObject letter, toolbar, toast, report;
        [SerializeField] TMPro.TextMeshProUGUI toastTitle, toastLine;
        [SerializeField] Text reportTitle, reportLine;
        [SerializeField] Button book, build, walk, map, invite, collect;
        [SerializeField] GameObject bookDot, buildDot;
        [SerializeField] RawImage reportPhoto;
        [SerializeField] Button fileButton;
        float publicationStart;
        string publicationResult;
        public bool PublicationReady=>fileButton.interactable;
        [SerializeField] PresetBookView presets;
        public bool PresetsOpen => presets && presets.panel.activeSelf;
        public void ShowPresetEntry(bool show){if(presets)presets.entry.gameObject.SetActive(show);}
        public void BindPresets(Action open,Action close)
        {
            if(!presets)return;
            presets.entry.onClick.AddListener(()=>open());
            presets.close.onClick.AddListener(()=>close());
        }
        public void ClosePresets(){if(presets)presets.panel.SetActive(false);}
        public bool OpenPresets(System.Collections.Generic.IEnumerable<BuildingDefinition> items,
            Predicate<BuildingDefinition> available, Func<BuildingDefinition,bool> newlyUnlocked)
        {
            if(!presets)return false;
            presets.Open(items,available,newlyUnlocked);
            return true;
        }
        public Button WalkButton => walk;
        public Button BuildButton => build;
        public Button BookButton => book;
        public bool Reporting => report.activeSelf;

        [SerializeField] internal GameObject titlePage;
        [SerializeField] internal Button resumeButton, chooseMapButton;
        [SerializeField] internal InspirationBookView notebook;
        [SerializeField] internal ViewpointOverlay viewpointPrefab;
        [SerializeField] internal IslandChartView atlas;
        [SerializeField] internal Button localTab, atlasTab, queue;
        public void ShowMapTabs(bool visible, bool atlasOpen)
        {
            localTab.gameObject.SetActive(visible);
            atlasTab.gameObject.SetActive(visible);
            localTab.interactable=atlasOpen;
            atlasTab.interactable=!atlasOpen;
        }
        [SerializeField] internal Text loadError;
        public void Bind(Action accept, Action openBook, Action openBuild, Action openWalk, Action openMap, Action openAtlas, Action collectIncome, Action dismissReport)
        {
            BuildActionIcon.Bind(localTab, BuildActionIcon.Action.Pin);
            BuildActionIcon.Bind(atlasTab, BuildActionIcon.Action.Book);
            RectTransform rectTransform = (RectTransform)localTab.transform;
            RectTransform rectTransform2 = (RectTransform)atlasTab.transform;
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 50f);
            rectTransform2.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 50f);
            rectTransform.anchoredPosition = new Vector2(-28f, rectTransform.anchoredPosition.y);
            rectTransform2.anchoredPosition = new Vector2(28f, rectTransform2.anchoredPosition.y);
            acceptButton.onClick.AddListener(delegate
            {
                accept();
            });
            book.onClick.AddListener(delegate
            {
                openBook();
            });
            build.onClick.AddListener(delegate
            {
                openBuild();
            });
            walk.onClick.AddListener(delegate
            {
                openWalk();
            });
            map.onClick.AddListener(delegate
            {
                openMap();
            });
            invite.onClick.AddListener(delegate
            {
                openAtlas();
            });
            collect.onClick.AddListener(delegate
            {
                collectIncome();
            });
            fileButton.onClick.AddListener(delegate
            {
                dismissReport();
            });
        }
        [SerializeField] Button acceptButton;
        public void Letter(bool show)=>letter.SetActive(show);
        public void Banner(string line,string title){toastLine.text=line;toastTitle.text=title;toast.SetActive(true);}
        public void HideBanner()=>toast.SetActive(false);
        public void Invite(bool value)=>invite.gameObject.SetActive(value);
        public void Hud(bool visible,bool allowBuild,bool allowWalk,bool allowMap,bool unread,bool newTools,long income)
        {
            toolbar.SetActive(false);build.gameObject.SetActive(allowBuild);walk.gameObject.SetActive(allowWalk);
            map.gameObject.SetActive(allowMap);bookDot.SetActive(unread);buildDot.SetActive(newTools);
            collect.gameObject.SetActive(visible&&allowMap&&income>0);
            if(collect.gameObject.activeSelf)
            {
                var label=collect.GetComponentInChildren<Text>();
                label.resizeTextForBestFit=true;
                label.resizeTextMinSize=14;
                label.resizeTextMaxSize=22;
                label.text=$"工程款 {income:N0}  [{IncomeKey}]";
            }
        }
        public void Report(InspirationDefinition entry,Texture photo,bool paid)
        {
            reportTitle.text=entry.title;
            publicationResult=paid?GameText.Get("ArrivalStationery.Report")+entry.publicationViews.ToString("N0")+GameText.Get("ArrivalStationery.Report.2")+entry.publicationBookings+GameText.Get("ArrivalStationery.Report.3")+entry.publicationIncome.ToString("N0"):(entry.detection==InspirationDefinition.Detection.Recording?GameText.Get("ArrivalStationery.Report.4"):GameText.Get("ArrivalStationery.Report.5"));
            fileButton.GetComponentInChildren<Text>().text=GameText.Get("ui.collect");
            publicationStart=Time.unscaledTime;
            fileButton.interactable=false;
            reportLine.text=GameText.Get("ArrivalStationery.Report.6");
            reportPhoto.texture=photo;if(photo)reportPhoto.GetComponent<AspectRatioFitter>().aspectRatio=photo.width/(float)photo.height;
            report.SetActive(true);
        }
        public void PaymentFailed(InspirationDefinition entry,Texture photo)
        {
            reportTitle.text=entry.title;reportPhoto.texture=photo;
            reportLine.text=GameText.Get("ArrivalStationery.PaymentFailed");
            fileButton.interactable=true;fileButton.GetComponentInChildren<Text>().text=GameText.Get("ArrivalStationery.PaymentFailed.2");
            report.SetActive(true);
        }
        public void UpdatePublication()
        {
            if(fileButton.interactable)return;
            float fraction=Mathf.Clamp01((Time.unscaledTime-publicationStart)/1.5f);
            if(fraction<1){reportLine.text=GameText.Get("ArrivalStationery.UpdatePublication")+Mathf.FloorToInt(fraction*100)+"%";return;}
            reportLine.text=publicationResult;fileButton.interactable=true;
        }
        public void CloseReport(){reportPhoto.texture=null;report.SetActive(false);}
    }
}
