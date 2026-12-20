using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class PhotoSubjectChecker:PhotoTaskChecker
    {
        public PhotoSubject.Kind requiredSubject;
        public int requiredCount=1;
        public bool excludeSubject;
        public PhotoSubject.Kind excludedSubject;
        public float maxDistance=350;
        public Text requiredLabel,excludedLabel;
        public string requiredTextKey = "ui.target";
        public string requiredText => GameText.Get(requiredTextKey);
        public string excludedTextKey = "photo.without";
        public string excludedText => GameText.Get(excludedTextKey);
        public Color metColor=new Color(.24f,.8f,.55f),unmetColor=new Color(1,.72f,.52f);
        public override bool Evaluate(Camera camera)
        {
            var found=new HashSet<NodeView>();
            if(camera)for(int y=0;y<30;y++)for(int x=0;x<48;x++)
            {
                var ray=camera.ViewportPointToRay(new Vector3((x+.5f)/48,(y+.5f)/30,0));
                var hits=Physics.RaycastAll(ray,maxDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
                System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                foreach(var hit in hits)
                {
                    if(!PhotoSight.Participates(hit.collider))continue;
                    for(var current=hit.collider.transform;current;current=current.parent)
                    {
                        var node=current.GetComponent<NodeView>();
                        if(node&&node.Definition)found.Add(node);
                    }
                    if (PhotoSight.IsOpaque(hit.collider)) break;
                }
            }
            int count=0;bool excluded=false;foreach(var node in found){if(Matches(node.Definition,requiredSubject))count++;if(excludeSubject&&Matches(node.Definition,excludedSubject))excluded=true;}
            bool met=camera&&count>=requiredCount,exclusionMet=camera&&!excluded;
            if(requiredLabel){requiredLabel.text=(met?"✓ ":"○ ")+requiredText+"   "+count+" / "+requiredCount;requiredLabel.color=met?metColor:unmetColor;}
            if(excludedLabel){excludedLabel.gameObject.SetActive(excludeSubject);if(excludeSubject){excludedLabel.text=(exclusionMet?"✓ ":"○ ")+excludedText;excludedLabel.color=exclusionMet?metColor:unmetColor;}}
            return met&&(!excludeSubject||exclusionMet);
        }
        static bool Matches(BuildingDefinition definition,PhotoSubject.Kind subject)
        {
            if(!definition)return false;
            if(subject==PhotoSubject.Kind.House)return definition is HouseDefinition;
            string type=subject==PhotoSubject.Kind.Bed?"bed":subject==PhotoSubject.Kind.Plant?"plant":null;
            return type!=null&&(string.Equals(definition.itemType,type,System.StringComparison.OrdinalIgnoreCase)||definition.HasTag(type));
        }
    }
}
