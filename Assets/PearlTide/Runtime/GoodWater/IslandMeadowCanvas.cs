using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlWater
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class IslandMeadowCanvas : MonoBehaviour
    {
        public const int Size = 512;
        const int Tile = 32;
        public MeshCollider beach, garden;
        public MeshRenderer turf, blades;
        [SerializeField, HideInInspector] byte[] strokes;
        byte[] strokeStart;
        Texture2D map;
        readonly Dictionary<int, GameObject> tiles = new();
        MaterialPropertyBlock block;

        public Vector2 UV(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return new Vector2(p.x, p.z) * .5f + Vector2.one * .5f;
        }

        public bool Hit(Ray ray, out RaycastHit hit)
        {
            hit = default;
            bool sand = beach && beach.Raycast(ray, out hit, 2000);
            if (garden && garden.Raycast(ray, out var soil, 2000) && (!sand || soil.distance < hit.distance))
            { hit = soil; return true; }
            return sand;
        }

        void OnEnable() => Reload();

        void Bind(MeshRenderer renderer, bool additional)
        {
            if (!renderer) return;
            block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetTexture("_BrushMap", map ? map : Texture2D.blackTexture);
            block.SetFloat("_BrushFill", additional ? 1 : 0);
            renderer.SetPropertyBlock(block);
        }

        static void Release(UnityEngine.Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }

        void OnDisable()
        {
            foreach (var tile in tiles.Values) ReleaseTile(tile);
            tiles.Clear();
            Release(map); map = null;
            Bind(turf, false); Bind(blades, false);
        }

        static void ReleaseTile(GameObject tile)
        {
            if (!tile) return;
            foreach (var f in tile.GetComponentsInChildren<MeshFilter>()) Release(f.sharedMesh);
            Release(tile);
        }

        public void Reload()
        {
            if (!turf || !blades || !garden || !beach) return;
            if (strokes == null || strokes.Length != Size*Size)
            {
                if (!map) return;
                strokes = new byte[Size*Size];
            }
            if (!map) map = new Texture2D(Size, Size, UnityEngine.Experimental.Rendering.GraphicsFormat.R8_SNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                {name="Meadow brush preview", hideFlags=HideFlags.HideAndDontSave, wrapMode=TextureWrapMode.Clamp};
            Upload(new RectInt(0,0,Size,Size));
            Bind(turf,false); Bind(blades,false);
        }

        public byte[] CopyMask() => strokes?.Length == Size * Size
            ? (byte[])strokes.Clone() : new byte[Size * Size];

        public void RestoreMask(byte[] mask)
        {
            if (mask == null || mask.Length != Size * Size) throw new ArgumentException("Invalid meadow mask");
            strokes = (byte[])mask.Clone();
            Reload();
        }

        public byte[] BeginStroke()
        {
            if (strokes == null || strokes.Length != Size*Size) strokes = new byte[Size*Size];
            strokeStart = (byte[])strokes.Clone();
            return strokeStart;
        }

        public void Stroke(Vector3 start, Vector3 end, float radius, float feather, bool erase)
        {
            if (strokes == null || strokes.Length != Size*Size) strokes = new byte[Size*Size];
            if (!map) Reload();
            var a=UV(start)*Size; var b=UV(end)*Size;
            var metres=new Vector2(transform.TransformVector(Vector3.right).magnitude,
                transform.TransformVector(Vector3.forward).magnitude)*(2f/Size);
            var extent=new Vector2(radius/metres.x,radius/metres.y);
            var lo=Vector2.Max(Vector2.zero,Vector2.Min(a,b)-extent);
            var hi=Vector2.Min(Vector2.one*Size,Vector2.Max(a,b)+extent);
            var rect=new RectInt(Mathf.FloorToInt(lo.x),Mathf.FloorToInt(lo.y),0,0);
            rect.xMax=Mathf.CeilToInt(hi.x); rect.yMax=Mathf.CeilToInt(hi.y);
            var segment=(b-a)*metres;
            bool changed=false;
            for(int y=rect.yMin;y<rect.yMax;y++) for(int x=rect.xMin;x<rect.xMax;x++)
            {
                var delta=(new Vector2(x+.5f,y+.5f)-a)*metres;
                float t=Mathf.Clamp01(Vector2.Dot(delta,segment)/Mathf.Max(.000001f,segment.sqrMagnitude));
                float d=(delta-segment*t).magnitude/radius;
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1-feather,1,d));
                if(weight<=0) continue;
                int index=y*Size+x;
                int old=strokes[index];
                int initial=strokeStart[index];
                int signedStart=initial<128 ? initial : -(initial&127);
                int signedOld=old<128 ? old : -(old&127);
                int target=erase ? -127 : 127;
                int value=Mathf.RoundToInt(Mathf.Lerp(signedStart,target,weight*.30f));
                value=erase ? Mathf.Min(value,signedOld) : Mathf.Max(value,signedOld);
                byte next=(byte)(value<0 ? 128-value : value);
                if(next==old) continue;
                strokes[index]=next; changed=true;
            }
            if(changed) Upload(rect);
        }

        void Upload(RectInt rect)
        {
            if(rect.width<=0 || rect.height<=0) return;
            // Zero is neutral, positive strokes add turf, negative strokes thin the base.
            var pixels = map.GetPixelData<sbyte>(0);
            var needed=new HashSet<int>();
            for(int y=rect.yMin;y<rect.yMax;y++) for(int x=rect.xMin;x<rect.xMax;x++)
            {
                int v=strokes[y*Size+x];
                pixels[y*Size+x] = (sbyte)(v < 128 ? v : -(v & 127));
                if(v>0 && v<128) needed.Add((y/Tile)*(Size/Tile)+x/Tile);
            }
            map.Apply(false);
            foreach(int key in needed) if(!tiles.ContainsKey(key)) BuildTile(key);
            for(int ty=rect.yMin/Tile;ty<=(rect.yMax-1)/Tile;ty++)
            for(int tx=rect.xMin/Tile;tx<=(rect.xMax-1)/Tile;tx++)
            {
                int key=ty*(Size/Tile)+tx;
                if(needed.Contains(key) || !tiles.TryGetValue(key,out var tile)) continue;
                bool occupied=false;
                for(int y=ty*Tile;y<(ty+1)*Tile && !occupied;y++)
                for(int x=tx*Tile;x<(tx+1)*Tile;x++)
                    if(strokes[y*Size+x]>0 && strokes[y*Size+x]<128) { occupied=true; break; }
                if(!occupied) { tiles.Remove(key); ReleaseTile(tile); }
            }
        }

        void BuildTile(int key)
        {
            // Only brush-touched tiles need additional candidates on the sand.
            var parent=new GameObject("Painted meadow tile"){hideFlags=HideFlags.HideAndDontSave};
            parent.transform.SetParent(transform,false); tiles.Add(key,parent);
            int tileCount=Size/Tile;
            var origin=new Vector2(key%tileCount,key/tileCount)*(2f/tileCount)-Vector2.one;
            float span=2f/tileCount;
            var rng=new System.Random(1777+key);
            float Random01()=>(float)rng.NextDouble();
            Vector3 Surface(float x,float z)
            {
                var local=new Vector3(origin.x+x*span,0,origin.y+z*span);
                var world=transform.TransformPoint(local);
                float top=Mathf.Max(beach.bounds.max.y,garden.bounds.max.y)+2;
                if(Hit(new Ray(new Vector3(world.x,top,world.z),Vector3.down),out var h))
                    return transform.InverseTransformPoint(h.point+Vector3.up*.012f);
                return local;
            }
            var positions=new List<Vector3>(); var triangles=new List<int>();
            const int grid=18;
            for(int y=0;y<=grid;y++) for(int x=0;x<=grid;x++)
            {
                positions.Add(Surface(x/(float)grid,y/(float)grid));
                if(x==0 || y==0) continue;
                int i=positions.Count-1, a=i-grid-2;
                triangles.AddRange(new[]{a,i-1,i,a,i,a+1});
            }
            Mesh MakeMesh(string label,MeshRenderer source)
            {
                var go=new GameObject(label){hideFlags=HideFlags.HideAndDontSave};
                go.transform.SetParent(parent.transform,false);
                var mesh=new Mesh{name=label,hideFlags=HideFlags.HideAndDontSave};
                mesh.SetVertices(positions); mesh.SetTriangles(triangles,0);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>(); r.sharedMaterials=source.sharedMaterials;
                r.shadowCastingMode=source.shadowCastingMode;
                // New painted tiles inherit the island road mask along with the source renderer settings.
                block ??= new MaterialPropertyBlock();
                source.GetPropertyBlock(block);
                r.SetPropertyBlock(block);
                Bind(r,true);
                return mesh;
            }
            MakeMesh("Painted turf",turf);
            positions.Clear(); triangles.Clear();
            var tufts=new List<Vector4>(); var leaves=new List<Vector4>();
            int nx=Mathf.CeilToInt(transform.TransformVector(Vector3.right*span).magnitude/.22f);
            int nz=Mathf.CeilToInt(transform.TransformVector(Vector3.forward*span).magnitude/.22f);
            for(int z=0;z<nz;z++) for(int x=0;x<nx;x++)
            {
                var p=Surface((x+Random01())/nx,(z+Random01())/nz);
                var tuft=new Vector4(p.x+.5f,p.z+.5f,Random01(),Random01());
                for(int k=0;k<4;k++)
                {
                    float height=Mathf.Lerp(.18f,.36f,Random01());
                    int first=positions.Count;
                    for(int n=0;n<7;n++)
                    {
                        float t=n==6 ? 1 : n/2*.47f;
                        positions.Add(p);tufts.Add(tuft);leaves.Add(new Vector4(0,height*t,0,t));
                    }
                    foreach(int i in Ribbon) triangles.Add(first+i);
                }
            }
            var ribbons=MakeMesh("Painted blades",blades);
            ribbons.SetUVs(0,tufts); ribbons.SetUVs(1,leaves);
            var bounds=ribbons.bounds;
            // The shader raises the tallest tips about two metres at maximum material height.
            bounds.Expand(new Vector3(.65f,5f/transform.lossyScale.y,.65f));
            ribbons.bounds=bounds;
        }
        static readonly int[] Ribbon={0,2,1,1,2,3,2,4,3,3,4,5,4,6,5};
    }
}
