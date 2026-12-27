using UnityEngine;

namespace PearlResort
{
    public enum AdultShape { Thicket, Shelf, Maze, Scroll, Bloom, Antler, Rosette, Cascade,
        Forest, Diadem, Flowers, Atoll, Garden, Coppice, Terraces }

    public static class ColonyLayout
    {
        static readonly Mesh[] shared=new Mesh[System.Enum.GetValues(typeof(AdultShape)).Length];
        // Mature span, height and depth in metres, measured before the seeded yaw.
        // Flare changes the upper spread relative to the foot. Lean offsets the crown.
        readonly struct Profile
        {
            public readonly Vector3 metres;
            public readonly float flare,lean;
            public Profile(float width,float height,float depth,float flare,float lean)
            {
                metres=new Vector3(width,height,depth);
                this.flare=flare;this.lean=lean;
            }
        }

        static Profile Silhouette(AdultShape shape)=>shape switch
        {
            AdultShape.Thicket =>new(2.55f,4.65f,2.25f,-.10f,.13f),
            AdultShape.Shelf   =>new(8.85f,3.25f,6.15f,.24f,-.07f),
            AdultShape.Maze    =>new(6.45f,5.40f,6.10f,-.16f,.04f),
            AdultShape.Scroll  =>new(4.75f,7.45f,4.10f,.30f,-.14f),
            AdultShape.Bloom   =>new(3.95f,1.95f,3.25f,.12f,.05f),
            AdultShape.Antler  =>new(4.35f,2.95f,1.95f,.38f,.11f),
            AdultShape.Terraces=>new(4.85f,1.62f,2.55f,-.09f,-.04f),
            AdultShape.Flowers =>new(3.35f,3.45f,2.70f,.42f,-.08f),
            AdultShape.Diadem  =>new(3.55f,5.10f,2.15f,-.27f,.03f),
            AdultShape.Forest  =>new(4.85f,11.6f,3.85f,-.18f,.16f),
            AdultShape.Cascade =>new(10.8f,5.85f,5.10f,.10f,-.18f),
            AdultShape.Rosette =>new(6.85f,8.75f,5.90f,.46f,-.12f),
            AdultShape.Atoll   =>new(11.2f,4.25f,8.60f,-.14f,.06f),
            AdultShape.Garden  =>new(4.05f,1.72f,2.50f,.10f,.06f),
            AdultShape.Coppice =>new(3.10f,3.20f,2.75f,-.08f,-.11f),
            _=>throw new System.ArgumentOutOfRangeException(nameof(shape))
        };

        // One shared mesh per silhouette. The same surface drives picking and rendering.
        static Mesh Sculpt(AdultShape shape)
        {
            var source=Resources.Load<Mesh>("PearlResort/"+shape);
            var mesh=Object.Instantiate(source);
            mesh.hideFlags=HideFlags.HideAndDontSave;
            var profile=Silhouette(shape);
            var vertices=mesh.vertices;
            float top=Mathf.Max(.01f,source.bounds.max.y);
            for(int i=0;i<vertices.Length;i++)
            {
                var p=vertices[i];
                float t=Mathf.Clamp01(p.y/top);
                float spread=1+profile.flare*t*(2-t);
                p.x=p.x*spread+profile.lean*t*t;
                p.z*=spread;
                vertices[i]=p;
            }
            mesh.vertices=vertices;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        public readonly struct Specimen
        {
            public readonly AdultShape mesh;
            public readonly Vector3 size;
            public readonly Quaternion rotation;
            public Mesh Surface
            {
                get
                {
                    int i=(int)mesh;
                    if(!shared[i])shared[i]=Sculpt(mesh);
                    return shared[i];
                }
            }

            internal Specimen(AdultShape shape,int seed)
            {
                mesh=shape;
                var rng=new System.Random(seed);
                rotation=Quaternion.Euler(0,360*(float)rng.NextDouble(),0);
                size=Vector3.one;
                var bounds=Surface.bounds;
                var dims=Silhouette(shape).metres;
                size=new Vector3(dims.x/bounds.size.x,
                    dims.y/Mathf.Max(.01f,bounds.max.y)*(.96f+.08f*(float)rng.NextDouble()),
                    dims.z/bounds.size.z*(.94f+.12f*(float)rng.NextDouble()));
            }
        }

        public static Specimen Compose(Reef reef)=>new Specimen(ShapeOf(reef),reef.seed);
        public static float Height(Reef reef)=>Silhouette(ShapeOf(reef)).metres.y*1.04f;
        public static float Height(Form form)=>Height(new Reef{form=form});
        public static float Reach(Reef reef)=>Silhouette(ShapeOf(reef)).metres.x*.56f;

        static AdultShape ShapeOf(Reef reef)
        {
            switch(reef.form)
            {
                case Form.Stag:return AdultShape.Thicket;
                case Form.Table:return AdultShape.Shelf;
                case Form.Brain:return AdultShape.Maze;
                case Form.Leaf:return AdultShape.Scroll;
                case Form.Bush:return AdultShape.Bloom;
                case Form.Elk:return AdultShape.Antler;
                case Form.Terrace:return AdultShape.Terraces;
                case Form.Bouquet:return AdultShape.Flowers;
                case Form.Crown:return AdultShape.Diadem;
                case Form.Forest:return AdultShape.Forest;
                case Form.Layers:return AdultShape.Cascade;
                case Form.Rose:return AdultShape.Rosette;
                case Form.Mass:return AdultShape.Atoll;
                default:
                    int rounded=0;
                    foreach(int sample in reef.stock)if(sample/4 is 2 or 3 or 4)rounded++;
                    return rounded>=3||rounded==2&&(reef.seed&1)==0?AdultShape.Garden:AdultShape.Coppice;
            }
        }
    }
}
