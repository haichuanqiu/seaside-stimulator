using UnityEngine;

namespace PearlTide.Presentation
{
    // Explicit photography is the only caller. No layout, identifiers or transforms escape.
    public static class PostcardConditions
    {
        public static PostcardResult Inspect(PostcardSubject subject, IslandController island, Camera camera) =>
            BuildingViewfinder.Inspect(subject, island, camera);
        internal static bool SunInFrame(Camera camera, Vector3 dir) => BuildingViewfinder.SunInFrame(camera, dir);
    }
}
