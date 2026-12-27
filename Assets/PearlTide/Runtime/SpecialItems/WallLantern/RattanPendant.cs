using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class RattanPendant : MonoBehaviour, IBuildingPlacementTool, ISuspensionView
    {
        public const float Drop=.78f;
        public int RequiredSupports=>1;
        public string Hint=>GameText.Get("RattanPendant.hint");
        WalkMountPoint mount;
        bool attached;

        public void Preview(IslandBuildingEditor editor,Vector2 pointer)=>editor.PreviewPendant(pointer);
        public void Place(IslandBuildingEditor editor,Vector2 pointer,bool repeat)=>editor.PlaceSingleMount(pointer,repeat);

        void ISuspensionView.BindSupports(BuildingMounts mounts,SuspensionAnchor[] ends)
        {
            if(ends.Length!=1)return;
            mount=mounts.WalkPoint(ends[0],mounts.BuildSpace,false);
            attached=true;
            LateUpdate();
        }

        void LateUpdate()
        {
            if(!attached)return;
            var bulb=mount.Position-Vector3.up*Drop;
            if((transform.position-bulb).sqrMagnitude>1e-8f)transform.position=bulb;
        }
    }


}
