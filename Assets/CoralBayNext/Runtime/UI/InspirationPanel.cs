using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class InspirationPanel:MonoBehaviour
    {
        [Serializable] public sealed class Progress { public List<string> completed=new List<string>(); }
        public IslandController islands;public GameObject panel;public Button open,close,all,incomplete;public Text islandName;public Button[] completeButtons;public Text[] states;public GameObject[] rows;
        public GameObject photoReview; public RawImage reviewImage; public Text reviewTitle,reviewConditions; public Button reviewRetake,reviewConfirm; public InspirationDefinition[] tasks; public Button walkOpen,photoCapture,photoBack; public GameObject photoUI; public Text photoTitle,photoDescription,photoStatus;
        Texture2D reviewTexture; bool reviewing,capturing,reviewPassed; PhotoTaskChecker checker; SlideTaskPanel slidePanel; float nextPhotoRefresh; Progress progress;bool onlyIncomplete,photoMode,waiting,recording,enteredSea;InspirationDefinition active;IslandWalkPlayer tracked;float rideDistance,deadline;Vector3 landing;string message="";
        string SavePath=>Path.Combine(IslandSaveSlot.Root,"Inspiration",Uri.EscapeDataString(islands.CurrentIsland.islandId)+".json");
        void Start(){EnsureRows();reviewRetake.onClick.AddListener(Retake);reviewConfirm.onClick.AddListener(ConfirmPhoto);photoReview.SetActive(false);walkOpen.onClick.AddListener(Open);photoCapture.onClick.AddListener(PerformCaptureAction);photoBack.onClick.AddListener(Cancel);photoUI.SetActive(false);open.onClick.AddListener(Open);close.onClick.AddListener(ClosePanel);all.onClick.AddListener(()=>{onlyIncomplete=false;Refresh();});incomplete.onClick.AddListener(()=>{onlyIncomplete=true;Refresh();});for(int i=0;i<completeButtons.Length;i++){int index=i;completeButtons[i].onClick.AddListener(()=>StartTask(index));}panel.SetActive(false);}
        void EnsureRows()
        {
            if(tasks==null||rows==null||rows.Length==0||tasks.Length<=rows.Length)return;
            int oldCount=rows.Length;Array.Resize(ref rows,tasks.Length);Array.Resize(ref states,tasks.Length);Array.Resize(ref completeButtons,tasks.Length);
            for(int i=oldCount;i<tasks.Length;i++)
            {
                rows[i]=Instantiate(rows[oldCount-1],rows[oldCount-1].transform.parent);rows[i].name="Task "+(i+1);
                var rect=(RectTransform)rows[i].transform;rect.anchoredPosition+=Vector2.down*(120*(i-oldCount+1));
                var labels=rows[i].GetComponentsInChildren<Text>(true);foreach(var label in labels)if(label.transform.parent==rows[i].transform){states[i]=label;break;}
                completeButtons[i]=rows[i].GetComponentInChildren<Button>(true);
            }
        }
        void OnDestroy(){ReleasePhotograph();CloseReview();Unbind();}
        public static Progress ReadProgress(ArrivalIslandDefinition definition){var path=Path.Combine(IslandSaveSlot.Root,"Inspiration",Uri.EscapeDataString(definition.islandId)+".json");var result=File.Exists(path)?JsonUtility.FromJson<Progress>(File.ReadAllText(path)):new Progress();if(result==null||result.completed==null)throw new InvalidDataException("灵感进度格式无效");return result;}
        public void SetIslandProgress(Progress value){progress=value;}
        public void ClearIsland(){ReleasePhotograph();StopAllCoroutines();ClosePanel();Cancel();Unbind();progress=null;}
        public Action BookRequested { get; set; }
        public bool Busy => active || reviewing || capturing;
        public bool IsCompleted(string id) => progress != null && progress.completed.Contains(id);
        public event Action<string> Submitted;
        public Texture2D LastPhotograph { get; private set; }
        void ReleasePhotograph(){if(LastPhotograph)Destroy(LastPhotograph);LastPhotograph=null;}

        void Open(){if(!islands.CurrentIsland||progress==null||Busy)return;if(BookRequested!=null){BookRequested();return;}onlyIncomplete=false;islandName.text=islands.CurrentIsland.displayName;panel.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);Refresh();}
        void ClosePanel(){if(panel)panel.SetActive(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);}
        void StartTask(int index)
        {
            if(index>=tasks.Length||!tasks[index]||progress==null)return;
            BeginTask(tasks[index]);
        }
        public void BeginTask(InspirationDefinition task)
        {
            if (!task || progress==null || Busy) return;
            ClearChecker();ClearSlidePanel();active=task;waiting=recording=enteredSea=false;rideDistance=0;ClosePanel();
            photoMode=active.detection==InspirationDefinition.Detection.PhotoSubjects;
            if(photoMode)
            {
                if(!active.photoCheckerPrefab){message="拍摄任务缺少条件面板";active=null;return;}
                checker=Instantiate(active.photoCheckerPrefab,photoUI.transform,false);
                foreach(var text in checker.GetComponentsInChildren<Text>(true))text.font=photoTitle.font;
            }
            else
            {
                if(!active.slidePanelPrefab){message="录像任务缺少条件面板";active=null;return;}
                slidePanel=Instantiate(active.slidePanelPrefab,photoUI.transform,false);
                foreach(var text in slidePanel.GetComponentsInChildren<Text>(true))text.font=photoTitle.font;
            }
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(true);
            photoUI.SetActive(true);photoTitle.text=active.title;photoDescription.text=active.description;
            photoCapture.GetComponentInChildren<Text>().text=photoMode?"拍摄":"开始录像";
            message=photoMode?"Enter 拍摄 · Esc 返回":"Enter 开始录像 · Esc 返回";
        }
        void PerformCaptureAction(){if(!active)return;if(photoMode)Capture();else ToggleRecording();}
        void Complete(){if(!active||progress==null)return;string id=active.id;bool already=progress.completed.Contains(id);if(!already)progress.completed.Add(id);try{Directory.CreateDirectory(Path.GetDirectoryName(SavePath));IslandSaveSlot.WriteAtomic(SavePath,JsonUtility.ToJson(progress,true));message="任务已完成："+active.title;active=null;photoMode=waiting=recording=false;ClearChecker();ClearSlidePanel();if(photoUI)photoUI.SetActive(false);}catch(Exception e){if(!already)progress.completed.Remove(id);message="保存失败，请重试";Debug.LogError(e);}Refresh();}
        void Refresh(){if(progress==null||tasks==null)return;for(int i=0;i<rows.Length;i++){bool valid=i<tasks.Length&&tasks[i];if(!valid){rows[i].SetActive(false);continue;}var task=tasks[i];bool done=progress.completed.Contains(task.id);rows[i].SetActive(!onlyIncomplete||!done);states[i].text=task.title+"\n"+task.description+(done?"\n已完成":"\n未完成");completeButtons[i].interactable=true;completeButtons[i].GetComponentInChildren<Text>().text=done?"再次体验":task.detection==InspirationDefinition.Detection.PhotoSubjects?"拍摄":"开始";var icon=rows[i].transform.Find("Icon");if(icon){var image=icon.GetComponent<Image>();image.sprite=task.icon;image.enabled=task.icon;}}}
        void Update()
        {
            var player=IslandWalkPlayer.Active;if(player!=tracked){Unbind();tracked=player;if(tracked){tracked.SetPauseShortcutBlocked(Busy);tracked.SlideStarted+=RideStarted;tracked.SlideProgress+=RideProgress;tracked.SlideEnded+=RideEnded;}}
            var key=Keyboard.current;if(BookRequested==null&&key!=null&&key.iKey.wasPressedThisFrame&&islands.CurrentIsland&&!Busy){if(panel.activeSelf)ClosePanel();else Open();return;}
            if(!active||reviewing||capturing)return;
            if(key!=null&&(key.enterKey.wasPressedThisFrame||key.numpadEnterKey.wasPressedThisFrame)){PerformCaptureAction();return;}
            if(key!=null&&key.escapeKey.wasPressedThisFrame){Cancel();return;}
            if(photoMode)return;
            if(!recording)return;
            if(waiting&&tracked&&tracked.IsInSea&&rideDistance>=active.requiredSlideDistance){enteredSea=true;waiting=false;message="条件已满足，结束录像后结算";}
            else if(waiting&&(!tracked||Time.time>deadline||Vector3.Distance(tracked.transform.position,landing)>active.landingRadius)){waiting=false;message="未在滑行后进入海中，请重新滑行";}
        }
        void ToggleRecording()
        {
            if(!active||active.detection!=InspirationDefinition.Detection.SlideToSea||capturing||reviewing)return;
            if(!recording)
            {
                if(!IslandWalkPlayer.Active){message="请先进入 Walk In";return;}
                recording=true;enteredSea=false;waiting=false;rideDistance=0;message="录像中：请滑行并进入海中";
                photoCapture.GetComponentInChildren<Text>().text="结束录像";StartCoroutine(CaptureRecordingFirstFrame());
            }
            else
            {
                recording=false;waiting=false;reviewPassed=enteredSea&&rideDistance>=active.requiredSlideDistance;
                reviewTitle.text=active.title+(reviewPassed?" · 条件已满足":" · 条件未满足");
                reviewConditions.text=(rideDistance>=active.requiredSlideDistance?"✓ ":"○ ")+"滑行距离 "+rideDistance.ToString("0.0")+" / "+active.requiredSlideDistance.ToString("0.0")+" 米\n"+(enteredSea?"✓ ":"○ ")+"进入海中";
                reviewConfirm.interactable=reviewPassed;reviewRetake.GetComponentInChildren<Text>().text="重新录像";reviewImage.texture=reviewTexture;
                if(reviewTexture){var aspect=reviewImage.GetComponent<AspectRatioFitter>();if(aspect)aspect.aspectRatio=reviewTexture.width/(float)reviewTexture.height;}
                photoUI.SetActive(false);reviewing=true;photoReview.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
        }
        System.Collections.IEnumerator CaptureRecordingFirstFrame()
        {
            capturing=true;photoUI.SetActive(false);yield return new WaitForEndOfFrame();
            if(active&&recording){if(reviewTexture)Destroy(reviewTexture);reviewTexture=ScreenCapture.CaptureScreenshotAsTexture();}
            if(active)photoUI.SetActive(true);capturing=false;
        }
        void Unbind(){if(tracked){tracked.SetPauseShortcutBlocked(false);tracked.SlideStarted-=RideStarted;tracked.SlideProgress-=RideProgress;tracked.SlideEnded-=RideEnded;}tracked=null;}
        void RideStarted(){if(recording&&active&&active.detection==InspirationDefinition.Detection.SlideToSea){waiting=false;rideDistance=0;}}
        void RideProgress(float distance){if(recording&&active&&active.detection==InspirationDefinition.Detection.SlideToSea)rideDistance=distance;}
        void RideEnded(float distance){if(!recording||!active||active.detection!=InspirationDefinition.Detection.SlideToSea)return;rideDistance=distance;if(distance<active.requiredSlideDistance){message="滑行距离不足，请重新滑行";return;}waiting=true;deadline=Time.time+active.landingWindow;landing=tracked.transform.position;message="滑行距离达标，等待进入海中";}
        void Capture()
        {
            if(!active||!checker||capturing||reviewing)return;var camera=Camera.main;if(!camera){message="没有可用相机";return;}
            reviewPassed=checker.Evaluate(camera);var conditions=checker.GetComponentsInChildren<Text>(true);var summary=new System.Text.StringBuilder();
            foreach(var label in conditions)if(label.gameObject.activeInHierarchy&&!string.IsNullOrWhiteSpace(label.text))summary.AppendLine(label.text);
            reviewTitle.text=active.title+(reviewPassed?" · 条件已满足":" · 条件未满足");reviewConditions.text=summary.ToString();reviewConfirm.interactable=reviewPassed;reviewRetake.GetComponentInChildren<Text>().text="重新拍摄";
            StartCoroutine(CaptureReview());
        }
        System.Collections.IEnumerator CaptureReview()
        {
            capturing=true;if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);photoUI.SetActive(false);
            yield return new WaitForEndOfFrame();
            if(!active){capturing=false;yield break;}
            if(reviewTexture)Destroy(reviewTexture);reviewTexture=ScreenCapture.CaptureScreenshotAsTexture();reviewImage.texture=reviewTexture;var aspect=reviewImage.GetComponent<AspectRatioFitter>();if(aspect)aspect.aspectRatio=reviewTexture.width/(float)reviewTexture.height;
            capturing=false;reviewing=true;photoReview.SetActive(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void Retake(){if(!reviewing)return;reviewing=false;photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}photoUI.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);message=photoMode?"调整画面后按 Enter 拍摄":"按 Enter 重新开始录像";if(!photoMode){recording=waiting=enteredSea=false;rideDistance=0;photoCapture.GetComponentInChildren<Text>().text="开始录像";}}
        void ConfirmPhoto()
        {
            if(!reviewing||!reviewPassed||!reviewTexture||!active)return;
            try{var directory=Path.Combine(IslandSaveSlot.Root,"InspirationPhotos",Uri.EscapeDataString(islands.CurrentIsland.islandId));Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,active.id+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png"),reviewTexture.EncodeToPNG());}
            catch(Exception e){reviewConditions.text="照片保存失败，请重试";Debug.LogError(e);return;}
            var id=active.id;Complete();if(active)return;ReleasePhotograph();LastPhotograph=reviewTexture;reviewTexture=null;CloseReview();if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);Submitted?.Invoke(id);
        }
        void CloseReview(){reviewing=capturing=false;if(photoReview)photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}if(reviewImage)reviewImage.texture=null;}
        void ClearChecker(){if(checker){Destroy(checker.gameObject);checker=null;}}
        void ClearSlidePanel(){if(slidePanel){Destroy(slidePanel.gameObject);slidePanel=null;}}
        void Cancel(){if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);CloseReview();ClearSlidePanel();ClearChecker();active=null;photoMode=waiting=recording=enteredSea=false;message="";if(photoUI)photoUI.SetActive(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);}
        void LateUpdate(){if(photoStatus)photoStatus.text=message;if(slidePanel&&active)slidePanel.Show(rideDistance,active.requiredSlideDistance,enteredSea,message);if(photoMode&&checker&&Time.unscaledTime>=nextPhotoRefresh){nextPhotoRefresh=Time.unscaledTime+.2f;checker.Evaluate(Camera.main);}}
    }
}
