using UnityEngine;
using UnityEngine.SceneManagement;

namespace PearlTide.Presentation
{
    // Samples only the volume around a school. A clear cell permits the whole
    // swept fish, even on bends, anywhere inside the half-cell cube.
    internal sealed class ShoalWater
    {
        const int Width=17, Layer=Width*Width, Levels=5;
        const float Step=.72f, Clearance=.52f, Half=Step*.5f+Clearance;
        public const float Depth=1.08f;
        static readonly Vector3 Extent=Vector3.one*Half;
        static readonly int[] Strides={1,-1,Width,-Width,Layer,-Layer};
        readonly bool[] clear=new bool[Layer*Levels];
        static readonly Collider[] hits=new Collider[24];
        static readonly RaycastHit[] terrain=new RaycastHit[16];
        readonly Scene scene;
        readonly System.Collections.Generic.List<Bounds> dryAreas=new();
        readonly PhysicsScene physics;
        readonly Vector3 home;
        int cursor, nearest=-1;
        public bool Ready=>cursor==clear.Length;
        public int Start=>nearest;

        public ShoalWater(Scene scene,Vector3 anchor)
        {
            this.scene=scene;
            physics=scene.GetPhysicsScene();
            home=anchor;
            home.y=WalkWater.MeanSeaLevel-Depth;
            var region=new Bounds(home-Vector3.up*1.44f,new Vector3(14,5,14));
            var volumes=WalkDryVolume.InScene(scene);
            for(int i=0;i<volumes.Count;i++)
                if(volumes[i].TryGetWorldBounds(out var bounds) && bounds.Intersects(region))dryAreas.Add(bounds);
        }

        public Vector3 At(int i)=>home+Step*new Vector3(i%Width-Width/2,-(i/Layer),i%Layer/Width-Width/2);

        static bool Open(Scene scene,PhysicsScene physics,Vector3 p,ShoalWater bake=null)
        {
            if(WalkWater.PoolSurface(p,out _))return false;
            if(bake==null || p.y>=bake.home.y-.01f)
            {
                // Opaque sand meshes have no interior. Test the top of each
                // column from above so a steep bank cannot hide a dry cavity.
                int count=physics.Raycast(p+Vector3.up*48,Vector3.down,terrain,48,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(count==terrain.Length)return false;
                for(int i=0;i<count;i++)
                {
                    var c=terrain[i].collider;
                    if(c is not (MeshCollider or TerrainCollider) || c.GetComponentInParent<NodeView>())continue;
                    if(terrain[i].normal.y>.35f)return false;
                }
            }
            // A dry room can have no interior colliders at all.
            var cell=new Bounds(p,Extent*2);
            if(bake!=null)
            {
                foreach(var bounds in bake.dryAreas)if(cell.Intersects(bounds))return false;
            }
            else
            {
                var dry=WalkDryVolume.NearWaterline(scene,p);
                for(int i=0;i<dry.Count;i++)
                    if(dry[i].TryGetWorldBounds(out var bounds) && cell.Intersects(bounds))return false;
            }
            var n=physics.OverlapBox(p,Extent,hits,Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==hits.Length)return false;
            for(int i=0;i<n;i++)
            {
                var hit=hits[i];
                if(hit is CharacterController || hit.attachedRigidbody && !hit.attachedRigidbody.isKinematic)continue;
                if(!hit.GetComponentInParent<ShoalSwimmer>())return false;
            }
            return true;
        }

        public static bool CanPlace(Scene scene,Vector3 anchor)
        {
            var physics=scene.GetPhysicsScene();
            anchor.y=WalkWater.MeanSeaLevel-Depth;
            if(!Open(scene,physics,anchor))return false;
            int exits=0;
            for(int d=0;d<4;d++)
                if(Open(scene,physics,anchor+Step*(d<2?Vector3.right:Vector3.forward)*(d%2==0?1:-1)) && ++exits>=2)return true;
            return false;
        }

        // Build top down. A mesh collider is hollow, so stop at the first
        // obstruction in each column instead of finding "water" under the sand.
        public void Bake(int budget)
        {
            int end=Mathf.Min(clear.Length,cursor+budget);
            while(cursor<end)
            {
                int i=cursor++;
                if(i>=Layer && !clear[i-Layer])continue;
                var p=At(i);
                if((p-home).sqrMagnitude>36 || !Open(scene,physics,p,this))continue;
                clear[i]=true;
            }
            if(!Ready)return;
            // If a new building covered the anchor, restart in nearby water
            // with room to turn, never in an isolated pocket.
            float best=float.PositiveInfinity;
            for(int i=0;i<Layer;i++)
            {
                if(!clear[i])continue;
                float distance=(At(i)-home).sqrMagnitude;
                if(distance>=best)continue;
                int exits=0;
                for(int d=0;d<4;d++)
                    if(Linked(i,i+Strides[d]))exits++;
                if(exits>=2){best=distance;nearest=i;}
            }
        }

        bool Linked(int cell,int next)=>next>=0 && next<clear.Length && clear[next] &&
            (At(next)-At(cell)).sqrMagnitude<Step*Step*1.1f;

        // Six face neighbours. No diagonal jumps through corners or across
        // disconnected caves. Prefer long level runs, occasionally dive or turn.
        public int Next(int cell,int prior,System.Random random)
        {
            int next=cell;
            float total=0;
            foreach(int stride in Strides)
            {
                int i=cell+stride;
                if(i==prior || !Linked(cell,i))continue;
                float weight=Mathf.Abs(stride)==Layer?.24f:1;
                if(stride==cell-prior)weight*=4.6f;
                total+=weight;
                if(random.NextDouble()*total<weight)next=i;
            }
            return next==cell && prior>=0?prior:next;
        }
    }
}
