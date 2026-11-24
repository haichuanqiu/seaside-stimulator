using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public enum PostcardSubject { Cottage, Parasol, Window, ShoreAndWater = 4, BranchHouses = 5 }
    public sealed class PostcardPhotoChecker : PhotoTaskChecker
    {
        public PostcardSubject subject;
        public Text siteLabel, framingLabel;

        public override bool Evaluate(Camera camera)
        {
            var result = PostcardConditions.Inspect(subject, IslandController.Instance, camera);
            siteLabel.text = result.SiteLine;
            framingLabel.text = result.FrameLine;
            return result.Prepared && result.Framed;
        }
    }

    public readonly struct PostcardResult
    {
        public readonly bool Prepared, Framed;
        public readonly string SiteLine, FrameLine;
        public PostcardResult(bool site, string siteText, bool frame, string frameText, string firstLine=null)
        {
            Prepared = site;
            Framed = frame;
            SiteLine = (firstLine == null ? "" : firstLine + "\n") + (site ? "✓  " : "○  ") + siteText;
            FrameLine = (frame ? "✓  " : "○  ") + frameText;
        }
    }
}
