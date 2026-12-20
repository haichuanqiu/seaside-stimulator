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
        InspirationSave save;
        IIslandItemWriter items;
        IslandItemPlacement? photographedItem;
        Pose capturePose;
        internal void BindSave(InspirationSave store, IIslandItemWriter writer) { save = store; items = writer; }
        internal Texture2D LoadPhotograph(string id) => save?.LoadPhotograph(id);
        public IslandController islands;
        public GameObject photoReview; public RawImage reviewImage; public Text reviewTitle,reviewConditions; public Button reviewRetake,reviewConfirm; public InspirationDefinition[] tasks; public Button photoCapture,photoBack; public GameObject photoUI; public Text photoTitle,photoDescription,photoStatus;
        Texture2D reviewTexture; bool reviewing,capturing,reviewPassed; PhotoTaskChecker checker; RecordingTask recorder; HeldInspirationCamera heldCamera; bool photoMode,recording;InspirationDefinition active;IslandWalkPlayer tracked;string message="";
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
        public void ClearIsland(){ReleasePhotograph();StopAllCoroutines();Cancel();Unbind();save=null;items=null;}
        bool cameraDrawn;
        public string AssignedTaskId => active ? active.id : null;
        public bool Busy => cameraDrawn || reviewing || capturing;
        public bool IsCompleted(string id) => save?.IsCompleted(id) == true;
        public event Action<string> Submitted;
        public event Action EditRequested;
        public Texture2D LastPhotograph { get; private set; }
        void ReleasePhotograph(){if(LastPhotograph)Destroy(LastPhotograph);LastPhotograph=null;}

        WalkBackpack hands;
        public void BeginTask(InspirationDefinition task, WalkBackpack backpack)
        {
            if (!backpack || !task || save==null || Busy) return;
            TrackWalker(IslandWalkPlayer.Active);
            if (active == task)
            {
                hands = backpack;
                heldCamera = hands.EquipCamera(this, task, checker, true);
                return;
            }
            if (active) Cancel();
            ClearChecker();ClearRecorder();active=task;recording=false;
            photoMode=active.detection==InspirationDefinition.Detection.PhotoSubjects;
            if(photoMode)
            {
                if(!active.photoCheckerPrefab){message=GameText.Get("InspirationPanel.BeginTask");active=null;return;}
                checker=Instantiate(active.photoCheckerPrefab,photoUI.transform,false);
                foreach(var text in checker.GetComponentsInChildren<Text>(true))text.font=photoTitle.font;
            }
            else
            {
                if(!active.recordingPrefab){message=GameText.Get("InspirationPanel.BeginTask.2");active=null;return;}
                recorder=Instantiate(active.recordingPrefab,photoUI.transform,false);
                foreach(var text in recorder.GetComponentsInChildren<Text>(true))text.font=photoTitle.font;
            }
            hands=backpack;
            heldCamera=hands.EquipCamera(this, task, checker, true);
            photoTitle.text=active.title;
            photoCapture.GetComponentInChildren<Text>().text=photoMode?GameText.Get("ui.photo"):GameText.Get("InspirationPanel.BeginTask.3");
            message=photoMode?GameText.Get("InspirationPanel.BeginTask.4"):GameText.Get("InspirationPanel.BeginTask.5");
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
                    recording = false;
                    recorder.StopRecording();
                    if (reviewTexture) Destroy(reviewTexture);
                    reviewTexture = null;
                    photoCapture.GetComponentInChildren<Text>().text = GameText.Get("InspirationPanel.BeginTask.3");
                    message = GameText.Get("InspirationPanel.SetCameraDrawn");
                }
            }
        }

        internal void CancelAssignment(InspirationDefinition task){if(task==active)Cancel();}
        internal void UseShutter(InspirationDefinition task){if(task==active)PerformCaptureAction();}
        void PerformCaptureAction(){if(!cameraDrawn||!active||capturing||reviewing)return;if(photoMode)Capture();else ToggleRecording();}
        void Complete()
        {
            if (!active || save == null) return;
            try { save.Confirm(active.id, reviewTexture, capturePose, photographedItem, items); }
            catch (Exception e)
            {
                reviewConditions.text = message = GameText.Get("InspirationPanel.Complete");
                Debug.LogError(e);
                return;
            }
            message = GameText.Get("InspirationPanel.Complete.2") + active.title;
            active = null;
            photoMode = recording = false;
            ClearChecker(); ClearRecorder();
            if (photoUI) photoUI.SetActive(false);
        }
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
                recorder.Tick();
                message = recorder.Status;
                if (recorder.ReadyToFinish) ToggleRecording();
            }
        }
        void ToggleRecording()
        {
            if(!active||active.detection!=InspirationDefinition.Detection.Recording||capturing||reviewing)return;
            if(!recording)
            {
                if(!IslandWalkPlayer.Active){message=GameText.Get("InspirationPanel.ToggleRecording");return;}
                recording = true;
                capturePose = new Pose(tracked.ViewCamera.transform.position, tracked.ViewCamera.transform.rotation);
                recorder.BeginRecording(tracked,active);
                message = recorder.Status;
                photoCapture.GetComponentInChildren<Text>().text=GameText.Get("InspirationPanel.ToggleRecording.2");StartCoroutine(CaptureRecordingFirstFrame());
            }
            else
            {
                recorder.Tick();
                recording = false;
                reviewPassed = recorder.Passed;
                photographedItem = reviewPassed ? recorder.CapturedItem : null;
                reviewTitle.text = active.title + (reviewPassed ? GameText.Get("InspirationPanel.ToggleRecording.3") : GameText.Get("InspirationPanel.ToggleRecording.4"));
                reviewConditions.text = recorder.Summary;
                reviewConfirm.interactable = reviewPassed;
                reviewRetake.GetComponentInChildren<Text>(true).text = recorder.RetakeCaption;
                reviewImage.texture = reviewTexture;
                recorder.StopRecording();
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
        void Unbind(){if(tracked){tracked.SetPauseShortcutBlocked(false);tracked.WalkEnded-=EndWalkCapture;}tracked=null;}
        void Capture()
        {
            if(!active||!checker||capturing||reviewing)return;var camera=Camera.main;if(!camera){message=GameText.Get("InspirationPanel.Capture");return;}
            reviewPassed=heldCamera.Evaluate(camera);
            capturePose = new Pose(camera.transform.position, camera.transform.rotation);
            photographedItem = reviewPassed ? checker.CapturedItem : null;
            var summary=new System.Text.StringBuilder();
            foreach(var label in checker.GetComponentsInChildren<Text>())
                if(!string.IsNullOrWhiteSpace(label.text)) summary.AppendLine(label.text);
            reviewTitle.text=active.title+(reviewPassed?GameText.Get("InspirationPanel.Capture.2"):GameText.Get("InspirationPanel.Capture.3"));reviewConditions.text=summary.ToString();reviewConfirm.interactable=reviewPassed;reviewRetake.GetComponentInChildren<Text>(true).text=GameText.Get("ui.retake");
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
            if(!photoMode && recorder && recorder.EditOnRetake){Cancel();EditRequested?.Invoke();return;}
            reviewing=false;photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}photoUI.SetActive(true);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);hands.SetCaptureHidden(false);message=photoMode?GameText.Get("InspirationPanel.Retake"):GameText.Get("InspirationPanel.SetCameraDrawn");if(!photoMode){recording=false;photoCapture.GetComponentInChildren<Text>().text=GameText.Get("InspirationPanel.BeginTask.3");}}
        void ConfirmPhoto()
        {
            if(!reviewing||!reviewPassed||!reviewTexture||!active)return;
            var id = active.id;
            Complete();
            if(active)return;ReleaseClock();ReleasePhotograph();LastPhotograph=reviewTexture;reviewTexture=null;CloseReview();if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);ReleaseHands();Submitted?.Invoke(id);
        }
        void CloseReview(){reviewing=capturing=false;if(photoReview)photoReview.SetActive(false);if(reviewTexture){Destroy(reviewTexture);reviewTexture=null;}if(reviewImage)reviewImage.texture=null;}
        void ClearChecker(){photographedItem=null;if(checker){Destroy(checker.gameObject);checker=null;}}
        void ClearRecorder(){if(recorder){recorder.StopRecording();Destroy(recorder.gameObject);recorder=null;}}
        void ReleaseHands(){cameraDrawn=false;if(hands)hands.ReleaseCamera();hands=null;heldCamera=null;}
        void Cancel(){ReleaseClock();if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetPauseShortcutBlocked(false);CloseReview();ClearRecorder();ClearChecker();active=null;photoMode=recording=false;message="";if(photoUI)photoUI.SetActive(false);if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);ReleaseHands();}
        void LateUpdate()
        {
            if(photoStatus) photoStatus.text=message;
        }
    }
}
