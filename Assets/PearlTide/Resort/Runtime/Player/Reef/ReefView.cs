using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreReefViewController
    {
        readonly IslandPlay _owner;
        internal ShoreReefViewController(IslandPlay _owner) => this._owner = _owner;

        internal MeshRenderer Sculpture(Transform root,int mesh,int dye,Vector3 pos,Vector3 size,float spin,Mesh adult=null,ColonyPalette palette=default)
        {
            var obj=new GameObject("Reef",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(root,false);
            obj.transform.localPosition=pos;
            obj.transform.localRotation=Quaternion.Euler(0,spin,0);
            obj.transform.localScale=size;
            obj.GetComponent<MeshFilter>().sharedMesh=adult?adult:_owner.reefMeshes[mesh];
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=_owner.reefMaterials[dye];
            coating??=new MaterialPropertyBlock();
            coating.Clear();
            coating.SetFloat("_Kind",adult?mesh+10:mesh>=7?mesh-7:mesh);
            if(adult)palette.Apply(coating);
            renderer.SetPropertyBlock(coating);
            return renderer;
        }
        MaterialPropertyBlock coating;
        internal void Highlight(Renderer surface,bool focused=false,bool ready=false)
        {
            coating??=new MaterialPropertyBlock();
            surface.GetPropertyBlock(coating);
            coating.SetFloat("_Ready",ready?1:0);

            coating.SetFloat("_Focused",focused?1:0);
            surface.SetPropertyBlock(coating);
        }
    }
}
