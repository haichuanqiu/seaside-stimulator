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
        public IslandController islands;
        public GameObject photoReview; public RawImage reviewImage; public Text reviewTitle,reviewConditions; public Button reviewRetake,reviewConfirm; public InspirationDefinition[] tasks; public Button photoCapture,photoBack; public GameObject photoUI; public Text photoTitle,photoDescription,photoStatus;
        Texture2D reviewTexture; bool reviewing,capturing,reviewPassed; PhotoTaskChecker checker; SlideTaskPanel slidePanel; HeldInspirationCamera heldCamera; Progress progress;bool photoMode,waiting,recording,enteredSea;InspirationDefinition active;IslandWalkPlayer tracked;float rideDistance,deadline;Vector3 landing;string message="";
        string SavePath=>Path.Combine(IslandSaveSlot.Root,"Inspiration",Uri.EscapeDataString(islands.CurrentIsland.islandId)+".json");
        void Start()
        {
            reviewRetake.onClick.AddListener(Retake);
            reviewConfirm.onClick.AddListener(ConfirmPhoto);
            photoCapture.onClick.AddListener(PerformCaptureAction);
            photoBack.onClick.AddListener(Cancel);
            photoReview.SetActive(false);
            photoUI.SetActive(false);
        }
        IIslandDayNightController captureClock;
        void ReleaseClock(){captureClock?.SetPaused(false,IslandClockPause.Photography);captureClock=null;}
        void OnDisable(){if(active){StopAllCoroutines();Cancel();}else ReleaseClock();}
        void OnDestroy(){ReleaseHands();ReleaseClock();ReleasePhotograph();CloseReview();Unbind();}
        public static Progress ReadProgress(ArrivalIslandDefinition definition){var path=Path.Combine(IslandSaveSlot.Root,"Inspiration",Uri.EscapeDataString(definition.islandId)+".json");var result=File.Exists(path)?JsonUtility.FromJson<Progress>(File.ReadAllText(path)):new Progress();if(result==null||result.completed==null)throw new InvalidDataException("灵感进度格式无效");return result;}
        public void SetIslandProgress(Progress value){progress=value;}
        public void ClearIsland(){ReleasePhotograph();StopAllCoroutines();Cancel();Unbind();progress=null;}
        bool cameraDrawn;
        public string AssignedTaskId => active ? active.id : null;
        public bool Busy => cameraDrawn || reviewing || capturing;
        public bool IsCompleted(string id) => progress != null && progress.completed.Contains(id);
        public event Action<string> Submitted;
        public event Action<WalkSlide,float> RideFinished;
        public event Action AdjustSlideRequested;
        bool recordedRide, finishedRide, shortRide;
        bool ShowDistanceTarget => !active.coachSlideLength || finishedRide;
        public Texture2D LastPhotograph { get; private set; }
        void ReleasePhotograph(){if(LastPhotograph)Destroy(LastPhotograph);LastPhotograph=null;}

        WalkBackpack hands;
        public void BeginTask(InspirationDefinition task, WalkBackpack backpack)
        {
            if (!backpack || !task || progress==null || Busy) return;
            TrackWalker(IslandWalkPlayer.Active);
            if (active == task)
            {
                hands = backpack;
                heldCamera = hands.EquipCamera(this, task, checker, true);
                return;
            }
            if (active) Cancel();
            ClearChecker();ClearSlidePanel();active=task;waiting=recording=enteredSea=false;rideDistance=0;
            recordedRide=finishedRide=shortRide=false;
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
            hands=backpack;
            heldCamera=hands.EquipCamera(this, task, checker, true);
            photoTitle.text=active.title;
            photoCapture.GetComponentInChildren<Text>().text=photoMode?"拍摄":"开始录像";
            message=photoMode?"Enter 拍摄 · Esc 返回":"Enter 开始录像 · Esc 返回";
        }
        internal void SetCameraDrawn(bool drawn)
        {
            cameraDrawn = drawn;
            photoUI.SetActive(drawn);
            if (IslandWalkPlayer.Active) IslandWalkPlayer.Active.SetPauseShortcutBlocked(drawn);
            if (drawn)
            {
                photoDescription.text = active.description;
                captureClock = islands.DayNight;
                captureClock?.SetPaused(true, IslandClockPause.Photography);
            }
            else
            {
                ReleaseClock();
                if (recording)
                {
                    recording = waiting = enteredSea = recordedRide = finishedRide = shortRide = false;
                    rideDistance = 0;
                    if (reviewTexture) Destroy(reviewTexture);
                    reviewTexture = null;
                    photoCapture.GetComponentInChildren<Text>().text = "开始录像";
                    message = "按 Enter 重新开始录像";
                }
            }
        }

        internal void CancelAssignment(InspirationDefinition task){if(task==active)Cancel();}
        internal void UseShutter(InspirationDefinition task){if(task==active)PerformCaptureAction();}
        void PerformCaptureAction(){if(!cameraDrawn||!active||capturing||reviewing)return;if(photoMode)Capture();else ToggleRecording();}
        void Complete(){if(!active||progress==null)return;string id=active.id;bool already=progress.completed.Contains(id);if(!already)progress.completed.Add(id);try{Directory.CreateDirectory(Path.GetDirectoryName(SavePath));IslandSaveSlot.WriteAtomic(SavePath,JsonUtility.ToJson(progress,true));message="任务已完成："+active.title;active=null;photoMode=waiting=recording=false;ClearChecker();ClearSlidePanel();if(photoUI)photoUI.SetActive(false);}catch(Exception e){if(!already)progress.completed.Remove(id);message="保存失败，请重试";Debug.LogError(e);}}
        void Update()
        {
            var player=IslandWalkPlayer.Active;
            TrackWalker(player);
            if (active && !hands && player)
            {
                hands = player.GetComponentInChildren<WalkBackpack>(true);
                if (hands) heldCamera = hands.EquipCamera(this, active, checker, false);
            }
            var key=Keyboard.current;
            if(!active||capturing)return;
            if(reviewing){if(key?.escapeKey.wasPressedThisFrame==true)Cancel();return;}
            if (recording)
            {
                CheckLanding();
                if (RecordingPassed && Time.unscaledTimeAsDouble >= finishRecordingAt) ToggleRecording();
            }
        }
        const double RecordingFinishDelay = 0.1;
        double finishRecordingAt;
        bool RecordingPassed => enteredSea && rideDistance >= active.requiredSlideDistance;
        void CheckLanding()
        {
            if(waiting && (!tracked || Time.time>deadline || Vector3.Distance(tracked.transform.position,landing)>active.landingRadius))
            {waiting=false;message="未在滑行后进入海中，请重新滑行";}
            else if(waiting && tracked.IsInSea){enteredSea=true;waiting=false;finishRecordingAt=Time.unscaledTimeAsDouble+RecordingFinishDelay;message="拍摄要求已满足";}
        }
        void ToggleRecording()
        {
            if(!active||active.detection!=InspirationDefinition.Detection.SlideToSea||capturing||reviewing)return;
            if(!recording)
            {
                if(!IslandWalkPlayer.Active){message="请先进入 Walk In";return;}
                recording=true;enteredSea=false;waiting=false;rideDistance=0;message="录像中：请滑行并进入海中";
                recordedRide=finishedRide=shortRide=false;
                photoCapture.GetComponentInChildren<Text>().text="结束录像";StartCoroutine(CaptureRecordingFirstFrame());
            }
            else
            {
                CheckLanding();
                recording=false;waiting=false;reviewPassed=RecordingPassed;
                reviewTitle.text=active.title+(reviewPassed?" · 条件已满足":" · 条件未满足");
                reviewConditions.text=shortRide && active.coachSlideLength ? ShortRideHint() :
                    (!ShowDistanceTarget ? "从梯顶开始，完整录下一趟滑行。" : (rideDistance>=active.requiredSlideDistance?"✓ ":"○ ")+"滑行距离 "+rideDistance.ToString("0.0")+" / "+active.requiredSlideDistance.ToString("0.0")+" 米")+
                    "\n"+(enteredSea?"✓ ":"○ ")+"滑行后进入海中";
                reviewConfirm.interactable=reviewPassed;reviewRetake.GetComponentInChildren<Text>(true).text=shortRide && active.coachSlideLength ? "去调整滑道" : "重新录像";reviewImage.texture=reviewTexture;
                if(reviewTexture){var aspect=reviewImage.GetComponent<AspectRatioFitter>();if(aspect)aspect.aspectRatio=reviewTexture.width/(float)reviewTexture.height;}
                photoUI.SetActive(false);reviewing=true;photoReview.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
        }
        static Texture2D CapturePhotograph()
        {
            var capture = ScreenCapture.CaptureScreenshotAsTexture();
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || capture.isDataSRGB)
                return capture;

            // Screen pixels are display-encoded. Preserve the bytes for PNG export and
            // tag them as sRGB so the UI samples them correctly in a linear project.
            var photo = new Texture2D(capture.width, capture.height, capture.format, false, false);
            photo.LoadRawTextureData(capture.GetRawTextureData<byte>());
            photo.Apply(false, false);
            Destroy(capture);
            return photo;
        }

        System.Collections.IEnumerator CaptureRecordingFirstFrame()
        {
            capturing=true;hands.SetCaptureHidden(true);photoUI.SetActive(false);yield return new WaitForEndOfFrame();
            if(active&&recording){if(reviewTexture)Destroy(reviewTexture);reviewTexture=CapturePhotograph();}
            if(active){photoUI.SetActive(true);hands.SetCaptureHidden(false);}capturing=false;
        }
        void TrackWalker(IslandWalkPlayer player)
        {
            if (player==tracked) return;
            Unbind();
            tracked=player;
            if (!tracked) return;
            tracked.SetPauseShortcutBlocked(Busy);
            tracked.SlideStarted+=RideStarted;
            tracked.SlideProgress+=RideProgress;
            tracked.SlideEnded+=RideEnded;
            tracked.WalkEnded+=EndWalkCapture;
        }

        void EndWalkCapture()
        {
            if (hands)
            {
                StopAllCoroutines();
                SetCameraDrawn(false);
                CloseReview();
                ReleaseHands();
            }
            Unbind();
        }
        void Unbind(){if(tracked){tracked.SetPauseShortcutBlocked(false);tracked.SlideStarted-=RideStarted;tracked.SlideProgress-=RideProgress;tracked.SlideEnded-=RideEnded;tracked.WalkEnded-=EndWalkCapture;}tracked=null;}
        string ShortRideHint() => $"这趟只滑了 {rideDistance:0.0} 米，还没过瘾。去建造里选中滑梯，打开「编辑滑道」，把末端往海上拉。下次试试滑满 {active.requiredSlideDistance:0.#} 米再入海。";
        void RideStarted()
        {
            if(!recording || enteredSea)return;
            recordedRide=true;waiting=finishedRide=shortRide=false;rideDistance=0;
            message="录像中：沿滑道滑入海中";
        }
        void RideProgress(float distance){if(recording && recordedRide)rideDistance=distance;}
        void RideEnded(WalkSlide slide,float distance)
        {
            RideFinished?.Invoke(slide,distance);
            if(!recording || !recordedRide)return;
            recordedRide=false;finishedRide=true;rideDistance=distance;
            shortRide=distance<active.requiredSlideDistance;
            if(shortRide){message=active.coachSlideLength ? $"只滑了 {distance:0.0} 米。结束录像，去调整滑道吧。" : "滑行距离不足，请重新滑行";return;}
            waiting=true;deadline=Time.time+active.landingWindow;landing=tracked.transform.position;
            message="滑行距离达标，等待进入海中";
        }
        void Capture()
        {
            if(!active||!checker||capturing||reviewing)return;var camera=Camera.main;if(!camera){message="没有可用相机";return;}
            reviewPassed=heldCamera.Evaluate(camera);
            var summary=new System.Text.StringBuilder();
            foreach(var label in checker.GetComponentsInChildren<Text>())
                if(!string.IsNullOrWhiteSpace(label.text)) summary.AppendLine(label.text);
            reviewTitle.text=active.title+(reviewPassed?" · 条件已满足":" · 条件未满足");reviewConditions.text=summary.ToString();reviewConfirm.interactable=reviewPassed;reviewRetake.GetComponentInChildren<Text>(true).text="重新拍摄";
            StartCoroutine(CaptureReview());
        }
        System.Collections.IEnumerator CaptureReview()
        {
            capturing=true;hands.SetCaptureHidden(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);photoUI.SetActive(false);
            yield return new WaitForEndOfFrame();
            if(!active){capturing=false;yield break;}
            if(reviewTexture)Destroy(reviewTexture);reviewTexture=CapturePhotograph();reviewImage.texture=reviewTexture;var aspect=reviewImage.GetComponent<AspectRatioFitter>();if(aspect)aspect.aspectRatio=reviewTexture.width/(float)reviewTexture.height;
            capturing=false;reviewing=true;photoReview.SetActive(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void Retake(){if(!reviewing)return;
            if(shortRide && active && active.coachSlideLength){Cancel();AdjustSlideRequested?.Invoke();return;}
            recordedRide=finishedRide=shortRide=false;
            reviewing=false;photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}photoUI.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);hands.SetCaptureHidden(false);message=photoMode?"调整画面后按 Enter 拍摄":"按 Enter 重新开始录像";if(!photoMode){recording=waiting=enteredSea=false;rideDistance=0;photoCapture.GetComponentInChildren<Text>().text="开始录像";}}
        void ConfirmPhoto()
        {
            if(!reviewing||!reviewPassed||!reviewTexture||!active)return;
            try{var directory=Path.Combine(IslandSaveSlot.Root,"InspirationPhotos",Uri.EscapeDataString(islands.CurrentIsland.islandId));Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,active.id+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png"),reviewTexture.EncodeToPNG());}
            catch(Exception e){reviewConditions.text="保存失败，请重试";Debug.LogError(e);return;}
            var id=active.id;Complete();if(active)return;ReleaseClock();ReleasePhotograph();LastPhotograph=reviewTexture;reviewTexture=null;CloseReview();if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);ReleaseHands();Submitted?.Invoke(id);
        }
        void CloseReview(){reviewing=capturing=false;if(photoReview)photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}if(reviewImage)reviewImage.texture=null;}
        void ClearChecker(){if(checker){Destroy(checker.gameObject);checker=null;}}
        void ClearSlidePanel(){if(slidePanel){Destroy(slidePanel.gameObject);slidePanel=null;}}
        void ReleaseHands(){cameraDrawn=false;if(hands)hands.ReleaseCamera();hands=null;heldCamera=null;}
        void Cancel(){ReleaseClock();if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);CloseReview();ClearSlidePanel();ClearChecker();active=null;photoMode=waiting=recording=enteredSea=false;message="";if(photoUI)photoUI.SetActive(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);ReleaseHands();}
        void LateUpdate()
        {
            if(photoStatus) photoStatus.text=message;
            if(slidePanel && active) slidePanel.Show(rideDistance,active.requiredSlideDistance,enteredSea,message,ShowDistanceTarget);
        }
    }
}
