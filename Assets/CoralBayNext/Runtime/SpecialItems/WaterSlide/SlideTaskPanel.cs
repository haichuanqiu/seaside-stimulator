using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class SlideTaskPanel : RecordingTask
    {
        public Text distanceLabel,seaLabel,statusLabel;
        SlideRecordingDefinition settings;
        IslandWalkPlayer player;
        bool riding, finished, waiting, enteredSea;
        float distance, deadline;
        double finishAt;
        Vector3 landing;
        string status;
        bool ShowTarget => !settings.coachSlideLength || finished;
        public override string Status => status;
        public override bool Passed => enteredSea && distance >= settings.requiredSlideDistance;
        public override bool ReadyToFinish => Passed && Time.unscaledTimeAsDouble >= finishAt;
        public override bool EditOnRetake => finished && distance < settings.requiredSlideDistance && settings.coachSlideLength;
        public override string RetakeCaption => EditOnRetake ? GameText.Get("SlideTaskPanel.RetakeCaption") : base.RetakeCaption;
        public override string Summary => EditOnRetake
            ? GameText.Format("SlideTaskPanel.Summary", distance, settings.requiredSlideDistance)
            : (ShowTarget ? GameText.Format("SlideTaskPanel.Summary.2", (distance >= settings.requiredSlideDistance ? "✓" : "×"), distance, settings.requiredSlideDistance) : GameText.Get("SlideTaskPanel.Summary.3"))
              + (enteredSea ? GameText.Get("SlideTaskPanel.Summary.4") : GameText.Get("SlideTaskPanel.Summary.5"));

        public override void BeginRecording(IslandWalkPlayer walker, InspirationDefinition entry)
        {
            StopRecording();
            settings = (SlideRecordingDefinition)entry;
            player = walker;
            riding = finished = waiting = enteredSea = false;
            distance = 0;
            status = GameText.Get("SlideTaskPanel.BeginRecording");
            player.SlideStarted += StartRide;
            player.SlideProgress += Progress;
            player.SlideEnded += EndRide;
            Tick();
        }
        public override void StopRecording()
        {
            if (player)
            {
                player.SlideStarted -= StartRide;
                player.SlideProgress -= Progress;
                player.SlideEnded -= EndRide;
            }
            player = null;
        }
        void OnDestroy() => StopRecording();
        void StartRide()
        {
            if (enteredSea) return;
            riding = true; finished = waiting = false; distance = 0;
            status = GameText.Get("SlideTaskPanel.StartRide");
        }
        void Progress(float value) { if (riding) distance = value; }
        void EndRide(WalkSlide slide, float value)
        {
            if (!riding) return;
            riding = false; finished = true; distance = value;
            if (distance < settings.requiredSlideDistance) { status = GameText.Format("SlideTaskPanel.EndRide", distance); return; }
            waiting = true; deadline = Time.time + settings.landingWindow; landing = player.transform.position;
            status = GameText.Get("SlideTaskPanel.EndRide.2");
        }
        public override void Tick()
        {
            if (!player) return;
            if (waiting && (Time.time > deadline || Vector3.Distance(player.transform.position, landing) > settings.landingRadius))
            { waiting = false; status = GameText.Get("SlideTaskPanel.Tick"); }
            else if (waiting && player.IsInSea)
            { waiting = false; enteredSea = true; finishAt = Time.unscaledTimeAsDouble + .1; status = GameText.Get("SlideTaskPanel.Tick.2"); }
            Show(distance, settings.requiredSlideDistance, enteredSea, status, ShowTarget);
        }
        public void Show(float distance,float required,bool inSea,string status,bool showTarget)
        {
            if(distanceLabel)distanceLabel.text=showTarget ? (distance>=required?"✓ ":"○ ")+GameText.Get("SlideTaskPanel.Show")+distance.ToString("0.0")+" / "+required.ToString("0.0")+GameText.Get("SlideTaskPanel.Show.2") : GameText.Get("SlideTaskPanel.Show")+distance.ToString("0.0")+GameText.Get("SlideTaskPanel.Show.2");
            if(seaLabel)seaLabel.text=(inSea?"✓ ":"○ ")+GameText.Get("ui.enterSea");
            if(statusLabel)statusLabel.text=status;
        }
    }
}
