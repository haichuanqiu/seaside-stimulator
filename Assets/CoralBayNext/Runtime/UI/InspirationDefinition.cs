using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Inspiration Task")]
    public sealed class InspirationDefinition:ScriptableObject
    {
        public enum Detection { PhotoSubjects, SlideToSea }
        public string id,title;
        [TextArea] public string description;
        public Sprite icon;
        public Detection detection;
        public PhotoTaskChecker photoCheckerPrefab;
        public SlideTaskPanel slidePanelPrefab;
        public float requiredSlideDistance=2,landingWindow=3,landingRadius=5;
    }
}
