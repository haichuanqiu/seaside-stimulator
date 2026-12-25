using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // One set of meshes per source asset, shared by the grove and by planted copies.
    // Keep the original filter and renderer so picking, shadows and sorting stay intact.
    [DisallowMultipleComponent]
    internal sealed class GardenDetail : MonoBehaviour
    {
        sealed class Levels
        {
            public Mesh source,folded,distant,joining,ribbons;
            public float span;
            public int users;
        }

        // Keep the original material on both steady meshes. Only the
        // transition variant reads the extra attributes and evaluates wind
        // on the folding guides.
        sealed class Transition
        {
            public Material material;
            public int users;
        }

        static readonly Dictionary<Material,Transition> transitions=new();

        static readonly Dictionary<Mesh,Levels> cache=new();
        static readonly List<GardenDetail> active=new();
        static readonly int Eye=Shader.PropertyToID("_PearlGardenEye");
        MeshFilter filter;
        MeshRenderer surface;
        Levels levels;
        Material original;
        Transition transition;
        int index;
        enum Detail { Near, Fold, Far, Join, Ribbon }
        Detail last;

        internal static void Attach(GameObject root)
        {
            if(!Application.isPlaying)return;
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!mf.TryGetComponent<MeshRenderer>(out var r) || !r.sharedMaterial ||
                   r.sharedMaterial.shader.name is not ("PearlTide/Coconut Palm" or "PearlTide/Garden Canopy") ||
                   !mf.sharedMesh || mf.sharedMesh.vertexCount<300 || mf.TryGetComponent<GardenDetail>(out _))continue;
                mf.gameObject.AddComponent<GardenDetail>();
            }
        }

        void OnEnable()
        {
            filter=GetComponent<MeshFilter>();
            surface=GetComponent<MeshRenderer>();
            var source=filter.sharedMesh;
            if(!source || !source.isReadable || source.subMeshCount!=1)return;
            if(!cache.TryGetValue(source,out levels))
            {
                float span=Mathf.Clamp(source.bounds.size.magnitude*.55f,1.25f,4f);
                var builder=new GardenFoldMesh(source,surface.sharedMaterial.shader.name=="PearlTide/Coconut Palm");
                if(!builder.Build(span,out var folded,out var distant))return;
                levels=new Levels{source=source,folded=folded,distant=distant};
                levels.span=span;
                builder.JoinFronds(distant,span,out levels.joining,out levels.ribbons);
                cache.Add(source,levels);
            }
            levels.users++;
            original=surface.sharedMaterial;
            if(!transitions.TryGetValue(original,out transition))
            {
                var material=new Material(original){name=original.name+" (fold)"};
                material.EnableKeyword("_PEARL_GARDEN_FOLD");
                transition=new Transition{material=material};
                transitions.Add(original,transition);
            }
            transition.users++;
            last=Detail.Near;
            index=active.Count;
            if(index==0)RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            active.Add(this);
        }

        void OnDisable()
        {
            if(levels==null)return;
            var tail=active[active.Count-1];
            active[index]=tail;
            tail.index=index;
            active.RemoveAt(active.Count-1);
            if(active.Count==0)RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            if(filter && surface)Apply(Detail.Near);
            if(--transition.users==0)
            {
                transitions.Remove(original);
                Destroy(transition.material);
            }
            transition=null;
            if(--levels.users==0)
            {
                cache.Remove(levels.source);
                Destroy(levels.folded);
                Destroy(levels.distant);
                if(levels.joining)Destroy(levels.joining);
                if(levels.ribbons)Destroy(levels.ribbons);
            }
            levels=null;
        }

        static void BeforeCamera(ScriptableRenderContext context,Camera cam)
        {
            if(cam.cameraType!=CameraType.Game)return;
            Vector3 eye=cam.transform.position;
            float zoom=1/(Mathf.Abs(cam.projectionMatrix.m11)*IslandGameSession.DetailScale);
            bool ortho=cam.orthographic;
            Shader.SetGlobalVector(Eye,new Vector4(eye.x,eye.y,eye.z,ortho?-zoom:zoom));
            foreach(var part in active)
                if(part.surface.enabled)part.UpdateDetail(eye,zoom,ortho);
        }

        void UpdateDetail(Vector3 eye,float zoom,bool ortho)
        {
            // Same object-space centre and vertical scale as GardenFold.hlsl.
            // Switch only on the flat ends of the blend. Hysteresis avoids
            // changing mesh every frame when hovering at the boundary.
            var matrix=transform.localToWorldMatrix;
            Vector3 center=matrix.MultiplyPoint3x4(levels.source.bounds.center);
            float span=levels.span*matrix.MultiplyVector(Vector3.up).magnitude;
            float extent=ortho?zoom:zoom*Vector3.Distance(center,eye);
            float near=last==Detail.Near?2f:1.92f;
            if(levels.ribbons)
            {
                float begin=last==Detail.Join?5.05f:5.2f;
                float end=last==Detail.Ribbon?7.6f:7.75f;
                if(extent>begin*span)
                {
                    Apply(extent>=end*span?Detail.Ribbon:Detail.Join);
                    return;
                }
            }
            float far=last==Detail.Far?4.4f:4.48f;
            Apply(extent<=near*span?Detail.Near:extent>=far*span?Detail.Far:Detail.Fold);
        }

        void Apply(Detail value)
        {
            if(value==last)return;
            bool moving=value is Detail.Fold or Detail.Join;
            if(moving && surface.sharedMaterial==original)surface.sharedMaterial=transition.material;
            else if(!moving && surface.sharedMaterial==transition.material)surface.sharedMaterial=original;
            filter.sharedMesh=value switch
            {
                Detail.Near=>levels.source,
                Detail.Fold=>levels.folded,
                Detail.Far=>levels.distant,
                Detail.Join=>levels.joining,
                _=>levels.ribbons
            };
            last=value;
        }
    }
}
