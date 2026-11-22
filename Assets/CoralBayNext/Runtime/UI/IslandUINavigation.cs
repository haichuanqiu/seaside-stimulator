using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandUINavigation : MonoBehaviour
    {
        public enum Section { Browse, Build, Walk, Map }
        [Serializable] public sealed class SectionView { public Section section; public GameObject root; }
        [SerializeField] SectionView[] sections;
        public Section Current {get;private set;}
        public event Action<Section> SectionChanged;
        public void Configure(SectionView[] views){sections=views;}
        public void Register(Section section,GameObject root)
        {
            if(sections==null)sections=Array.Empty<SectionView>();
            for(int i=0;i<sections.Length;i++)if(sections[i]!=null&&sections[i].section==section){sections[i].root=root;return;}
            Array.Resize(ref sections,sections.Length+1);sections[sections.Length-1]=new SectionView{section=section,root=root};
        }
        void OnEnable(){Show(Section.Browse);}
        public GameObject RootFor(Section section) => Array.Find(sections, v => v != null && v.section == section)?.root;
        public void Show(Section section)
        {
            if(sections==null)throw new InvalidOperationException("Island UI sections are not configured.");
            bool found=false;foreach(var view in sections){if(view==null||!view.root)continue;bool selected=view.section==section;view.root.SetActive(selected);found|=selected;}
            if(!found)throw new InvalidOperationException("Island UI section is missing: "+section);
            Current=section;
            SectionChanged?.Invoke(section);
        }
    }
}
