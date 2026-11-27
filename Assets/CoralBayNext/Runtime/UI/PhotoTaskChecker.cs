using UnityEngine;
namespace CoralBayNext.Presentation
{
    // A photo task prefab owns its checks and presentation.
    public abstract class PhotoTaskChecker:MonoBehaviour
    {
        public abstract bool Evaluate(Camera camera);
        public virtual IslandItemPlacement? CapturedItem => null;
    }
}
