using UnityEngine;


namespace PearlTide.Presentation
{
    // A short capsule follows each swimmer. Cull per seabed tile before uploading.
    internal sealed class AnemoneContact
    {
        const int Capacity = 5; // Four swimmers and one view corridor.
        static readonly int Count = Shader.PropertyToID("_ContactCount");
        static readonly int Region = Shader.PropertyToID("_ContactRegion");
        static readonly int Range = Shader.PropertyToID("_ContactRange");
        static readonly int Starts = Shader.PropertyToID("_ContactStarts");
        static readonly int Axes = Shader.PropertyToID("_ContactAxes");
        readonly Vector4[] starts = new Vector4[Capacity], axes = new Vector4[Capacity];
        readonly ShoreContact[] nearby = new ShoreContact[Capacity-1];
        int count;

        internal void Sample(ShoreContact[] sources,int length)
        {
            for(int i=0;i<count;i++)nearby[i]=null;
            count=0;
            for(int i=0;i<length && count<nearby.Length;i++)
                if(sources[i].Swimming)nearby[count++]=sources[i];
        }

        internal void Bind(MaterialPropertyBlock block, Bounds tile, Vector3 eye)
        {
            const float radius=.23f;
            int n=0;
            Bounds bounds=default;
            tile.Expand(new Vector3(3,1.2f,3));
            float largest=radius;
            void Add(Vector3 a, Vector3 d, float width)
            {
                var capsule=new Bounds(a,Vector3.zero);
                capsule.Encapsulate(a+d);
                if(!tile.Intersects(capsule))return;
                largest=Mathf.Max(largest,width);
                if(n==0)bounds=capsule;
                else bounds.Encapsulate(capsule);
                starts[n]=new Vector4(a.x,a.y,a.z,width);
                axes[n++]=new Vector4(d.x,d.y,d.z,1f/Mathf.Max(1e-8f,d.x*d.x+d.z*d.z));
            }
            for(int i=0;i<count;i++)
            {
                var source=nearby[i];
                Add(source.Position-source.Axis*.08f,source.Axis*.92f,radius);
                // Per-view only. A camera inside a bed must not simulate a swimmer.
                if(source!=ShoreContact.Current)continue;
                var line=eye-source.Position;
                if(line.sqrMagnitude<36f)Add(source.Position,line,.43f);
            }
            block.SetInteger(Count,n);
            if(n==0)return;
            var c=bounds.center;
            var e=bounds.extents;
            block.SetVector(Region,new Vector4(c.x,c.z,e.x,e.z));
            block.SetVector(Range,new Vector4(bounds.min.y,largest,0,0));
            block.SetVectorArray(Starts,starts);
            block.SetVectorArray(Axes,axes);
        }
    }
}
