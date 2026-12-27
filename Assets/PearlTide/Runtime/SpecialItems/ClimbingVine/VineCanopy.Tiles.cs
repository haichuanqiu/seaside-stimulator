using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{

    internal sealed class VineTile
    {
        internal readonly MeshRenderer renderer;
        readonly Mesh mesh;
        internal VineTile(MeshRenderer source)
        {
            var go=new GameObject("Bougainvillea foliage"){layer=source.gameObject.layer};
            go.transform.SetParent(source.transform,false);
            mesh=new Mesh{name="Bougainvillea foliage"};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=source.sharedMaterial;
            renderer.shadowCastingMode=source.shadowCastingMode;
            renderer.receiveShadows=source.receiveShadows;
            renderer.renderingLayerMask=source.renderingLayerMask;
        }

        internal void Upload(VineGeometry geometry)
        {
            geometry.Upload(mesh,levels);
            flowers=geometry.Flowers;
            hasPetals=geometry.HasPetals;
            activeLevel=-1;
            SelectLevel(mesh,0);
        }

        internal void Dispose()
        {
            if(renderer)
            {
                renderer.enabled=false;
                Object.Destroy(renderer.gameObject);
            }
            if(mesh)Object.Destroy(mesh);
        }
        readonly SubMeshDescriptor[] levels=new SubMeshDescriptor[3];
        int activeLevel;
        bool hasPetals;
        Bounds flowers;

        void SelectLevel(Mesh mesh,int level)
        {
            if(activeLevel==level)return;
            mesh.SetSubMesh(0,levels[level],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            activeLevel=level;
        }

        static readonly int Morph=Shader.PropertyToID("_VineMorph");
        static MaterialPropertyBlock block;
        float lastMorph=-1,lastFade;
        internal void UpdateDetail(Vector3 eye,float zoom,bool orthographic,float fade)
        {
            if(!renderer || !renderer.enabled)return;
            float d=orthographic?zoom:Mathf.Sqrt(flowers.SqrDistance(eye))*zoom;
            float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,1.82f,d))+
                         Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.86f,4.68f,d));
            // Switch only inside the fully collapsed plateaus. Small hysteresis
            // also prevents index range churn when the player stands still.
            // Only the permanent row of the bract has final fold targets.
            int level=fade>0 || d>=(activeLevel==2?4.69f:4.87f)?2:
                      d>=(activeLevel==0?2.02f:1.84f)?1:0;
            if(hasPetals)SelectLevel(mesh,level);
            else amount=0;
            if(amount==lastMorph && lastFade==fade)return;
            lastMorph=amount;
            lastFade=fade;
            block??=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetFloat(Morph,amount);
            block.SetFloat(VineCanopy.Fade,fade);
            renderer.SetPropertyBlock(block);
        }
    }
}
