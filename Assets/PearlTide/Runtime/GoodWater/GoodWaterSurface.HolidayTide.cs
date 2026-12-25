using UnityEngine;
using System;

namespace PearlWater
{
    public sealed partial class GoodWaterSurface
    {
        MeshRenderer rewardSand, rewardOcean;
        Material[] originalWater, originalShore;
        FireflyStrandHistory afterglow;

        // Only touch the current environment instance. Preserve all existing material slots.
        void PearlTide.Presentation.IHolidayTide.SetTide(bool active, Material tide, Material strand)
        {
            if(!active) { ClearHolidayTide(); return; }
            if(rewardOcean || !tide || !strand) return;
            var ocean=GetComponent<MeshRenderer>();
            if(!ocean || Array.IndexOf(ocean.sharedMaterials,tide)>=0)return;
            originalWater=ocean.sharedMaterials;
            rewardOcean=ocean;
            Append(ocean,tide);
            if(!shorelineTerrain)return;
            var beach=shorelineTerrain.GetComponentInChildren<MeshRenderer>();
            if(!beach || beach.GetComponent<FireflyStrandHistory>())return;
            var mats=beach.sharedMaterials;
            int i=Array.FindIndex(mats,m=>m && m.FindPass("SandElevation")>=0);
            if(i<0)return;
            originalShore=mats;
            rewardSand=beach;
            Append(beach,strand);
            afterglow=beach.gameObject.AddComponent<FireflyStrandHistory>();
            afterglow.water=this;
            afterglow.sand=beach;
            afterglow.sandSlot=i;
            afterglow.overlaySlot=mats.Length;
        }

        static void Append(Renderer target,Material overlay)
        {
            var mats=target.sharedMaterials;
            Array.Resize(ref mats,mats.Length+1);
            mats[mats.Length-1]=overlay;
            target.sharedMaterials=mats;
        }
        void ClearHolidayTide()
        {
            if(afterglow){afterglow.enabled=false;Destroy(afterglow);}
            if(rewardSand)rewardSand.sharedMaterials=originalShore;
            if(rewardOcean)rewardOcean.sharedMaterials=originalWater;
            originalShore=originalWater=null;
            afterglow=null;rewardSand=rewardOcean=null;
        }
    }
}
