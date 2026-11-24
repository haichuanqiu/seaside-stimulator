using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Inspiration Task")]
    public sealed class InspirationDefinition:ScriptableObject
    {
        public enum Detection { PhotoSubjects, SlideToSea }
        public string id,title;
        [TextArea] public string description;
        public Sprite icon, illustration;
        [Min(0)] public int publicationIncome;
        [Min(0)] public int publicationViews, publicationBookings;
        public Detection detection;
        public bool enterWalkForCapture;
        public PhotoTaskChecker photoCheckerPrefab;
        public SlideTaskPanel slidePanelPrefab;
        public bool coachSlideLength;
        public float requiredSlideDistance=2,landingWindow=3,landingRadius=5;
    }
}
