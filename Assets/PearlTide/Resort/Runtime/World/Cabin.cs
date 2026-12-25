using UnityEngine;

namespace PearlResort
{
    public sealed class Cabin
    {
        readonly Transform root,hinge;
        readonly Renderer[] surfaces;
        readonly string[] sides;
        public Cabin(Transform root)
        {
            this.root=root;
            surfaces=root.GetComponentsInChildren<Renderer>();
            sides=new string[surfaces.Length];
            for(int i=0;i<surfaces.Length;i++)
                for(var part=surfaces[i].transform;part!=root;part=part.parent)
                {
                    var n=part.name;
                    if(n=="Canopy"||n.StartsWith("East")||n=="West wall"||n=="North wall"||n=="South wall")
                    {sides[i]=n;break;}
                }
            foreach(var t in root.GetComponentsInChildren<Transform>())
                if(t.name=="Door hinge")hinge=t;
        }
        bool inside;
        internal bool guestRoom;
        public Vector3 Slide(Vector3 before,Vector3 proposed)
        {
            if(!Blocks(proposed))return proposed;
            var from=root.InverseTransformPoint(before);
            var to=root.InverseTransformPoint(proposed);
            // Slide along the jamb, including when approaching the opening diagonally.
            var edge=new Vector3(from.x,to.y,to.z);
            if(Mathf.Abs(from.x-2.205f)<.48f && Mathf.Abs(from.z)<.78f &&
                Mathf.Abs(to.z-from.z)<.001f && (from.x-2.205f)*(to.x-from.x)<0)
                edge.z=Mathf.MoveTowards(from.z,0,(to-from).magnitude);
            var tangent=root.TransformPoint(edge);
            if((tangent-before).sqrMagnitude>.000001f&&!Blocks(tangent))return tangent;
            tangent=root.TransformPoint(new Vector3(to.x,to.y,from.z));
            return Blocks(tangent)?before:tangent;
        }
        public bool Blocks(Vector3 point)
        {
            var p=root.InverseTransformPoint(point);
            float z=Mathf.Abs(p.z);
            if(z<2.1f && Mathf.Abs(p.x+2.205f)<.23f)return true;
            if(z<2.1f && Mathf.Abs(p.x-2.205f)<.23f && z>.55f)return true;
            if(Mathf.Abs(p.x)<2.43f && Mathf.Abs(z-1.91f)<.23f)return true;
            var bed=BedOffset(p);
            return !guestRoom && bed.x<0 && bed.y<0;
        }
        static Vector2 BedOffset(Vector3 local) =>
            new Vector2(Mathf.Abs(local.x+1.08f)-1.19f,Mathf.Abs(local.z-.43f)-1.04f);
        public bool AtBed(Vector3 point)
        {
            var p=root.InverseTransformPoint(point);
            // Use the same bed footprint as Blocks, including the corners along the wall.
            if(guestRoom||Mathf.Abs(p.x)>=1.98f||Mathf.Abs(p.z)>=1.69f||Mathf.Abs(p.y-.14f)>.65f)return false;
            return Vector2.Max(BedOffset(p),Vector2.zero).sqrMagnitude<=.9f*.9f;
        }
        public bool Present(Vector3 player,bool build,float yaw,bool firstPerson=false,bool cutaway=false)
        {
            var p=root.InverseTransformPoint(player);
            float range=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(2.205f,0));
            inside=!build && Mathf.Abs(p.z)<1.91f && p.x>=-2.21f &&
                p.x < (inside?2.20f:1.93f);
            if(hinge)
                hinge.localRotation=Quaternion.RotateTowards(hinge.localRotation,
                    Quaternion.Euler(0,!build&&range<1.62f?-96:0,0),Time.deltaTime*540);
            var camera=root.InverseTransformDirection(Quaternion.Euler(0,yaw,0)*Vector3.back);
            for(int i=0;i<surfaces.Length;i++)
            {
                var r=surfaces[i];
                if(!inside||firstPerson){r.forceRenderingOff=cutaway&&sides[i]=="Canopy";continue;}
                var n=sides[i]??r.name;
                bool front=n.StartsWith("East")||(hinge && r.transform.IsChildOf(hinge.parent));
                r.forceRenderingOff=n=="Canopy" || (front&&camera.x>.05f)
                    || (n=="West wall"&&camera.x<-.05f) || (n=="North wall"&&camera.z>.05f)
                    || (n=="South wall"&&camera.z<-.05f);
            }
            return inside;
        }
    }
}
