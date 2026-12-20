using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class RecordingTask : MonoBehaviour
    {
        public abstract void BeginRecording(IslandWalkPlayer player, InspirationDefinition entry);
        public abstract void StopRecording();
        public abstract void Tick();
        public abstract bool Passed { get; }
        public abstract bool ReadyToFinish { get; }
        public abstract string Summary { get; }
        public virtual string Status => "";
        public virtual string RetakeCaption => GameText.Get("RecordingTask.RetakeCaption");
        public virtual bool EditOnRetake => false;
        public virtual IslandItemPlacement? CapturedItem => null;
    }
}
