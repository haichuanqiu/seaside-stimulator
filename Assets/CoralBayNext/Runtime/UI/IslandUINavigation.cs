using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandUINavigation : MonoBehaviour
    {
        public enum Section { Browse, Build, Walk }
        [Serializable] public sealed class SectionView { public Section section; public GameObject root; }
        [SerializeField] SectionView[] sections;
        public Section Current {get;private set;}
        public void Configure(SectionView[] views){sections=views;}
        void OnEnable(){Show(Section.Browse);}
        public void Show(Section section)
        {
            if(sections==null)throw new InvalidOperationException("Island UI sections are not configured.");
            bool found=false;foreach(var view in sections){if(view==null||!view.root)continue;bool selected=view.section==section;view.root.SetActive(selected);found|=selected;}
            if(!found)throw new InvalidOperationException("Island UI section is missing: "+section);
            Current=section;
        }
    }
}
