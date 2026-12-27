using PearlTide.Model.Buildings;
using System.Collections.Generic;
using UnityEngine;


namespace PearlTide.Presentation
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public sealed class WalkHammock : SuspendedSeat, IBuildingPlacementTool, ISuspensionView
    {
        void ISuspensionView.BindSupports(BuildingMounts mounts, SuspensionAnchor[] ends)
        {
            if (ends.Length == 2) Bind(mounts.WalkPoint(ends[0],transform.parent,true),
                mounts.WalkPoint(ends[1],transform.parent,true));
        }

        string IBuildingPlacementTool.Hint => GameText.Get("WalkHammock.Hint");
        int IBuildingPlacementTool.RequiredSupports => 2;
        void IBuildingPlacementTool.Preview(IslandBuildingEditor editor,Vector2 pointer) => editor.DrawHammockPlacement(pointer);
        void IBuildingPlacementTool.Place(IslandBuildingEditor editor,Vector2 pointer,bool repeat) => editor.PickHammockEnd(pointer,repeat);
        const int Rows = 24, Columns = 8;
        readonly List<Vector3> vertices = new List<Vector3>(400);
        readonly List<int>[] faces = { new List<int>(), new List<int>(), new List<int>() };
        Mesh fabric;
        BoxCollider bed;
        [SerializeField, HideInInspector] WalkMountPoint left, right;
        Vector3 previousA, previousB;
        float previousAngle = float.NaN;
        [SerializeField] bool ropeNet;
        [SerializeField, HideInInspector] bool bound;
        public override bool Configured => bound;

        protected override void Start()
        {
            if (bound) RefreshShape();
            base.Start();
        }
        internal bool EditingEnd { get; set; }
        internal Vector3 EndPoint(int index) => index == 0 ? previousA : previousB;
        internal Vector3 ResolvePoint(int index) => (index == 0 ? left : right).Position;
        public override string SeatName => GameText.Get("item.hammock");

        public override WalkMotion Motion => WalkMotion.Lie;
        public override Quaternion RiderRotation => transform.rotation * Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.forward);
        public override Vector3 RiderHips => Seat + RiderRotation * Vector3.up * .18f;

        void EnsureMesh()
        {
            if (fabric) return;
            fabric = new Mesh { name = "Suspended hammock", hideFlags = HideFlags.DontSave };
            fabric.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = fabric;
            bed = GetComponent<BoxCollider>();
        }

        public void Bind(WalkMountPoint first, WalkMountPoint second)
        {
            left = first;
            right = second;
            bound = true;
            RefreshShape();
        }

        public void Preview(Vector3 a, Vector3 b) => Draw(a,b);
        void LateUpdate() { if (bound && !EditingEnd) UpdateSuspension(); }

        protected override void RefreshShape()
        {
            Draw(ResolvePoint(0), ResolvePoint(1));
        }

        void Draw(Vector3 a, Vector3 b)
        {
            EnsureMesh();
            if (!transform.hasChanged && a == previousA && b == previousB && Mathf.Abs(angle-previousAngle) < .0001f) return;
            previousA = a; previousB = b; previousAngle = angle;
            var axis = b-a;
            float length = Mathf.Max(.02f,axis.magnitude);
            var forward = axis.sqrMagnitude > .00001f ? axis.normalized : Vector3.forward;
            var up = Mathf.Abs(forward.y) > .99f ? Vector3.forward : Vector3.up;
            transform.SetPositionAndRotation((a+b)*.5f,Quaternion.LookRotation(forward,up));
            transform.hasChanged = false;
            float half = length*.5f;
            float bedHalf = Mathf.Min(1.6f, half*.78f);
            float width = Mathf.Min(.59f, bedHalf*.55f);
            float sag = Mathf.Min(1.15f, half*.48f);
            var roll = Quaternion.AngleAxis(angle*Mathf.Rad2Deg,Vector3.forward);
            // Work in world metres even if the item's parent has been scaled.
            Vector3 Local(Vector3 v) => transform.InverseTransformVector(transform.rotation * (roll*v));
            vertices.Clear();
            foreach (var indices in faces) indices.Clear();
            if(ropeNet)
            {
                // Net knots on staggered rows, suspended from two spreader bars.
                const int count=10;
                Vector3 Knot(int i,int j)
                {
                    float t=i*2f/Rows-1;
                    float u=Mathf.Clamp((j*2f+(i&1))/count-1,-1,1);
                    return Local(new Vector3(u*width*(.92f+.08f*t*t),-sag*(1-.64f*t*t)+width*.31f*u*u*(1-t*t),t*bedHalf));
                }
                for(int i=0;i<Rows;i++)
                {
                    for(int j=0;j<count+(1-(i&1));j++)
                    {
                        var p=Knot(i,j);
                        for(int k=j-1+(i&1);k<=j+(i&1);k++)
                            if(k>=0 && k<=count-1+(i&1))Rope(p,Knot(i+1,k),.007f,0,4);
                    }
                    Rope(Knot(i,-1),Knot(i+1,-1),.015f,0);
                    Rope(Knot(i,count),Knot(i+1,count),.015f,0);
                }
                foreach(int row in new[]{0,Rows})
                {
                    var pin=Local(Vector3.forward*(row==0?-half:half));
                    var eye=Vector3.Lerp(pin,Knot(row,count/2),.16f);
                    Rope(pin,eye,.024f);
                    Rope(Knot(row,0),Knot(row,count),.036f);
                    for(int j=0;j<=count;j++)Rope(eye,Knot(row,j),.008f,0,4);
                    for(int i=0;i<4;i++)
                    {
                        Vector3 Loop(int k)=>pin+Local(new Vector3(.114f*Mathf.Sin(k*.523599f),i*.032f,
                            (row==0?-1:1)*(.092f+.114f*Mathf.Cos(k*.523599f))));
                        for(int k=0;k<12;k++)Rope(Loop(k),Loop(k+1),.016f,1,5);
                    }
                }
            }
            else
            {
            for (int row=0; row<=Rows; row++)
            {
                float t=2f*row/Rows-1;
                float bowl=1-t*t;
                for(int col=0; col<=Columns; col++)
                {
                    float u=2f*col/Columns-1;
                    vertices.Add(Local(new Vector3(u*width*(.72f+.28f*bowl),
                        -sag*(.52f+.48f*bowl)+width*.38f*u*u,t*bedHalf)));
                    if(row==Rows || col==Columns) continue;
                    int index=row*(Columns+1)+col;
                    Quad(faces[col==1 || col==Columns-2 ? 1 : 0],index,index+Columns+1,index+Columns+2,index+1);
                }
            }
            for(int end=0;end<2;end++)
            {
                var pin=Local(new Vector3(0,0,(end==0?-1:1)*half));
                for(int col=0;col<=Columns;col+=2)
                    Rope(pin,vertices[(end==0?0:Rows)*(Columns+1)+col],.014f);
            }
            }
            fabric.Clear();
            fabric.SetVertices(vertices);
            fabric.subMeshCount=3;
            for(int k=0;k<3;k++)fabric.SetTriangles(faces[k],k,false);
            fabric.RecalculateNormals();
            fabric.RecalculateBounds();
            var middle=Local(new Vector3(0,-sag,0));
            pivot = transform.TransformPoint(middle);
            bed.center=middle + Local(new Vector3(0,.12f,0));
            var scale=transform.lossyScale;
            bed.size=new Vector3(width*1.85f/Mathf.Max(.001f,Mathf.Abs(scale.x)),.32f/Mathf.Max(.001f,Mathf.Abs(scale.y)),
                bedHalf*1.85f/Mathf.Max(.001f,Mathf.Abs(scale.z)));
        }

        static void Quad(List<int> tris,int a,int b,int c,int d)
        {
            tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(a);tris.Add(c);tris.Add(d);
        }

        void Rope(Vector3 start,Vector3 end,float radius,int material=2,int sides=6)
        {
            var along=(end-start).normalized;
            var x=Vector3.Cross(along,Mathf.Abs(along.y)>.9f?Vector3.right:Vector3.up).normalized;
            var y=Vector3.Cross(along,x);
            int first=vertices.Count;
            for(int k=0;k<sides;k++)
            {
                float phi=k*Mathf.PI*2/sides;
                var offset=(Mathf.Cos(phi)*x+Mathf.Sin(phi)*y)*radius;
                vertices.Add(start+offset);vertices.Add(end+offset);
            }
            for(int k=0;k<sides;k++)
            {
                int a=first+k*2,b=first+((k+1)%sides)*2;
                Quad(faces[material],a,b,b+1,a+1);
            }
        }

        void OnDestroy(){if(fabric)Destroy(fabric);}
    }
}
