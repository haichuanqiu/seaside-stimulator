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
        public override string RetakeCaption => EditOnRetake ? "去调整滑梯" : base.RetakeCaption;
        public override string Summary => EditOnRetake
            ? $"刚才滑了 {distance:0.0} 米。去建造模式选中滑梯，打开「编辑」拉长末端，再试一次。目标 {settings.requiredSlideDistance:0.#} 米。"
            : (ShowTarget ? $"{(distance >= settings.requiredSlideDistance ? "✓" : "×")} 滑行距离 {distance:0.0} / {settings.requiredSlideDistance:0.0} 米" : "从滑梯顶部开始，录下一次滑行。")
              + (enteredSea ? "\n✓ 进入海中" : "\n× 进入海中");

        public override void BeginRecording(IslandWalkPlayer walker, InspirationDefinition entry)
        {
            StopRecording();
            settings = (SlideRecordingDefinition)entry;
            player = walker;
            riding = finished = waiting = enteredSea = false;
            distance = 0;
            status = "录制中，沿滑梯滑入海中";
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
            status = "录制中，正在滑行";
        }
        void Progress(float value) { if (riding) distance = value; }
        void EndRide(WalkSlide slide, float value)
        {
            if (!riding) return;
            riding = false; finished = true; distance = value;
            if (distance < settings.requiredSlideDistance) { status = $"滑行了 {distance:0.0} 米，距离不足"; return; }
            waiting = true; deadline = Time.time + settings.landingWindow; landing = player.transform.position;
            status = "滑行完成，等待入海";
        }
        public override void Tick()
        {
            if (!player) return;
            if (waiting && (Time.time > deadline || Vector3.Distance(player.transform.position, landing) > settings.landingRadius))
            { waiting = false; status = "未在滑行后及时入海，请重新滑行"; }
            else if (waiting && player.IsInSea)
            { waiting = false; enteredSea = true; finishAt = Time.unscaledTimeAsDouble + .1; status = "拍摄要求已满足"; }
            Show(distance, settings.requiredSlideDistance, enteredSea, status, ShowTarget);
        }
        public void Show(float distance,float required,bool inSea,string status,bool showTarget)
        {
            if(distanceLabel)distanceLabel.text=showTarget ? (distance>=required?"✓ ":"○ ")+"滑行距离 "+distance.ToString("0.0")+" / "+required.ToString("0.0")+" 米" : "滑行距离 "+distance.ToString("0.0")+" 米";
            if(seaLabel)seaLabel.text=(inSea?"✓ ":"○ ")+"进入海中";
            if(statusLabel)statusLabel.text=status;
        }
    }
}
