using System;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class ItemFinishView : MonoBehaviour, IBuildingItemViewPart
    {
        [SerializeField] HouseFinishCatalog catalog;
        [SerializeField] Renderer[] framePieces = Array.Empty<Renderer>();
        [SerializeField] bool pool;
        [SerializeField] bool wholeFixture;
        static (string id,string label)[] cachedWholeFixtureSlots;
        static (string id,string label)[] WholeFixtureSlots => cachedWholeFixtureSlots ??= new (string, string)[] { ("frame",GameText.Get("ItemFinishView.ItemFinishView")) };
        static (string id,string label)[] cachedFrameSlots;
        static (string id,string label)[] FrameSlots => cachedFrameSlots ??= new (string, string)[] { ("frame",GameText.Get("ItemFinishView.ItemFinishView.2")) };
        static (string id,string label)[] cachedPoolSlots;
        static (string id,string label)[] PoolSlots => cachedPoolSlots ??= new (string, string)[] { ("bottom",GameText.Get("ItemFinishView.ItemFinishView.3")), ("inside",GameText.Get("ItemFinishView.ItemFinishView.4")), ("outside",GameText.Get("ItemFinishView.ItemFinishView.5")), ("rim",GameText.Get("ItemFinishView.ItemFinishView.6")) };
        internal (string id,string label)[] Slots => pool ? PoolSlots : wholeFixture ? WholeFixtureSlots : FrameSlots;
        internal RoofMaterialOption[] Options => catalog.surfaces;

        sealed class Target
        {
            public Renderer renderer;
            public Material original, applied;
            public int index;
            public string slot, tint;
        }
        readonly List<Target> targets = new();
        MaterialPropertyBlock paint;

        void Bind(string slot,Renderer renderer,int index=0)
        {
            var original=renderer.sharedMaterials[index];
            targets.Add(new Target { slot=slot,renderer=renderer,index=index,original=original,applied=original });
        }
        void EnsureTargets()
        {
            if(targets.Count>0)return;
            if(pool)
            {
                var geometry=GetComponent<CurvedPool>();
                if(!geometry)return;
                geometry.FinishTargets(out var floor,out var wall);
                Bind("bottom",floor);Bind("rim",wall);Bind("outside",wall,1);Bind("inside",wall,2);
            }
            else if (wholeFixture)
            {
                foreach (var piece in GetComponentsInChildren<MeshRenderer>(true))
                {
                    int count = piece.sharedMaterials.Length;
                    for (int i=0;i<count;i++) Bind("frame",piece,i);
                }
            }
            else foreach(var piece in framePieces) if(piece)Bind("frame",piece);
        }
        Material Source(ItemNode item,Target target)
        {
            if(item.surfaceMaterials.TryGetValue(target.slot,out var id))
                foreach(var option in Options)if(option.id==id && option.material)return option.material;
            return target.original;
        }
        internal Color Swatch(ItemNode item,string slot)
        {
            if(item.surfaceColors.TryGetValue(slot,out var hex) && ColorUtility.TryParseHtmlString("#"+hex,out var tint))return tint;
            EnsureTargets();
            var target=targets.Find(t=>t.slot==slot);
            return target!=null && Source(item,target) ? Source(item,target).color : Color.white;
        }
        public void ApplyItem(ItemNode item)
        {
            EnsureTargets();
            foreach(var target in targets)
            {
                var source=Source(item,target);
                item.surfaceColors.TryGetValue(target.slot,out var hex);
                if(target.applied==source && target.tint==hex)continue;
                if(target.applied!=source)
                {
                    var materials=target.renderer.sharedMaterials;
                    materials[target.index]=source;
                    target.renderer.sharedMaterials=materials;
                }
                if(hex!=null && ColorUtility.TryParseHtmlString("#"+hex,out var color))
                {
                    paint ??= new MaterialPropertyBlock();
                    paint.Clear();
                    paint.SetColor("_BaseColor",color);
                    paint.SetColor("_Color",color);
                    target.renderer.SetPropertyBlock(paint,target.index);
                }
                else target.renderer.SetPropertyBlock(null,target.index);
                target.applied=source;target.tint=hex;
            }
        }
    }
}
