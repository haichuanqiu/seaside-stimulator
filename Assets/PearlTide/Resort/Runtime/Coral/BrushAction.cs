using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PearlResort
{
    [DisallowMultipleComponent, DefaultExecutionOrder(50)]
    public sealed class BrushAction : MonoBehaviour
    {
        [SerializeField, Min(.05f)] float duration = 1.25f;
        [SerializeField, Min(.05f)] float liftDuration = 1.6f;
        readonly CoralCleaning cleaning = new();
        IslandPlay owner;
        ReefGarden garden;
        // A transient action must never survive a reload without its UI bindings.
        [System.NonSerialized] Reef site;
        [System.NonSerialized] Plug part;
        VisualElement host;
        internal float Progress => elapsed;
        Transform model;
        Vector3 position, scale;
        float elapsed;
        bool lifting;
        internal bool Active => site != null;

        internal void Initialize(IslandPlay session, ReefGarden modelData, VisualElement root)
        {
            owner = session;
            garden = modelData;
            host = root.Q("act");
            host.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button==0 && !Active && owner.Ready)owner.StartHeldLift();
            });
        }

        internal void Begin(Reef reef, Plug selected, bool harvest)
        {
            if (!isActiveAndEnabled || !owner || !owner.Ready || host==null || Active || selected==null || !selected.surface ||
                !reef.plugs.Contains(selected) || !garden.sites.Contains(reef)) return;
            if (harvest)
            {
                if(garden.Supporting(reef)){owner.WarnSupported();return;}
                if (!reef.Mature || (reef.Rack && selected.days<2) || (!reef.Rack && !Holding)) return;
            }
            else if (!selected.patch || !cleaning.Start(reef,selected,garden.dawn)) return;
            site=reef;
            part=selected;
            lifting=harvest;
            elapsed=0;
            RefreshScrubSurfaces();
            host.AddToClassList("scrubbing");
        }

        static bool Holding => Mouse.current?.leftButton.isPressed==true ||
            Keyboard.current?.fKey.isPressed==true || Touchscreen.current?.primaryTouch.press.isPressed==true;

        internal void RefreshScrubSurfaces()
        {
            model=site.Rack || !lifting ? part.surface.transform : site.view.transform;
            position=model.localPosition;
            scale=model.localScale;
        }

        void Update()
        {
            if(!Active || !owner || !owner.Ready)return;
            if(!model || !part.surface || (lifting && !site.Rack && !Holding)){EndScrub();return;}
            float seconds=lifting?(site.Rack?.62f:liftDuration):duration*((site.stage is ReefStage.Colony or ReefStage.Giant) ? .62f : 1f);
            float step=Time.deltaTime/Mathf.Max(.05f,seconds);
            elapsed=Mathf.Clamp01(elapsed+step);
            if(lifting)
            {
                float lift=Mathf.SmoothStep(0,1,elapsed);
                model.localPosition=position+Vector3.up*(lift*(site.Rack?.55f:1.1f));
                model.localScale=scale*(1+.12f*Mathf.Sin(elapsed*Mathf.PI)-.92f*lift*lift);
                if(elapsed<1)return;
                var reef=site;
                var picked=part;
                EndScrub();
                owner.CollectReef(reef,picked);
                return;
            }
            bool finished=cleaning.Advance(step);
            if(part.patch)part.patch.Sweep(cleaning.Progress,true);
            if(!finished)return;
            var cleaned=site;
            bool wasBase=cleaned.stage==ReefStage.Base;
            var removed=part.patch;
            bool changed=cleaning.Commit(garden);
            EndScrub();
            if(!changed)return;
            if(removed)Destroy(removed.gameObject);
            if(cleaned.Rack||!cleaned.Dirty(garden.dawn))owner.DrawReef(cleaned);
            owner.RollEcho();owner.Save();
            if(wasBase)owner.ReportGrowth(cleaned);
        }

        void OnDisable()=>EndScrub();
        internal void EndScrub()
        {
            if(!Active)return;
            if(lifting && model){model.localPosition=position;model.localScale=scale;}
            cleaning.Reset();
            site=null;part=null;model=null;
            lifting=false;
            elapsed=0;
            host?.RemoveFromClassList("scrubbing");
            if(owner)owner.AimPlug(null);
        }
    }
}
