using UnityEngine;

namespace PearlTide.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Inspiration/Slide recording")]
    public sealed class SlideRecordingDefinition : InspirationDefinition
    {
        public bool coachSlideLength;
        public float requiredSlideDistance = 2, landingWindow = 3, landingRadius = 5;
    }
}
