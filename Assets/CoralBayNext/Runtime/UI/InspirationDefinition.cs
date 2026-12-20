using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Inspiration Task")]
    public class InspirationDefinition:ScriptableObject
    {
        public enum Detection { PhotoSubjects, Recording }
        public string id;
        public string titleKey;
        public string title => GameText.Get(titleKey);
        public string descriptionKey;
        public string description => GameText.Get(descriptionKey);
        public Sprite icon, illustration;
        [Min(0)] public int publicationIncome;
        [Min(0)] public int publicationViews, publicationBookings;
        public Detection detection;
        public bool enterWalkForCapture;
        public PhotoTaskChecker photoCheckerPrefab;
        public RecordingTask recordingPrefab;
    }
}
