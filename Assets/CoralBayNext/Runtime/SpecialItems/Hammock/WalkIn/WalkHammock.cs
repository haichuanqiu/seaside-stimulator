using CoralBayNext.Model.Buildings;
using System.Collections.Generic;
using UnityEngine;


namespace CoralBayNext.Presentation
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
        [SerializeField] Transform firstAnchor, secondAnchor;
        [SerializeField, HideInInspector] bool bound;
        public override bool Configured => bound;

        protected override void Start()
        {
            if (bound) RefreshShape();
            else if (firstAnchor && secondAnchor)
                Bind(new WalkMountPoint { support = firstAnchor, fixedPoint = firstAnchor.position },
                    new WalkMountPoint { support = secondAnchor, fixedPoint = secondAnchor.position });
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

        void Rope(Vector3 start,Vector3 end,float radius)
        {
            const int sides=6;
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
                Quad(faces[2],a,b,b+1,a+1);
            }
        }

        void OnDestroy(){if(fabric)Destroy(fabric);}
    }
}
