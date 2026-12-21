using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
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

    public sealed partial class IslandBuildingEditor
    {
        internal void PreviewPendant(Vector2 pointer)
        {
            if(!PointerInWorld(pointer) || !SingleMountPose(pointer,out _,out var anchor,out var drop))
            {
                if(suspensionPreview)suspensionPreview.SetActive(false);
                return;
            }
            if(!suspensionPreview)
            {
                var lamp=CreateSuspensionPreview<RattanPendant>();
                lamp.GetComponent<Light>().enabled=false;
            }
            suspensionPreview.transform.position=anchor-Vector3.up*drop;
            suspensionPreview.SetActive(true);
        }
    }
}
