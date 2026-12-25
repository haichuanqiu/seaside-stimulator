using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using Sample=PearlTide.Model.Buildings.ClimbingVinePart.Sample;

namespace PearlTide.Presentation
{
    internal sealed partial class VineGeometry
    {
        // Derived only on mesh rebuild. Parents precede their children in the save,
        // including separate subtrees left attached to the wall by the shears.
        struct Joint
        {
            public float load, radius;
            public int leader;
            public bool canLift;
            public Vector3 center, tangent;
            public Ring end;
        }
        struct Ring
        {
            public int first, sides;
            public Vector3 axis;
        }
        Joint[] wood;
        readonly Vector3[] curve=new Vector3[5];
        readonly float[] widths=new float[5];
        const float StemClearance=.016f; // radius already swept by VineGrowth

        void PrepareStems(List<Sample> tree)
        {
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                wood[i]=new Joint { leader=-1, center=s.point, canLift=s.parent>=0 && s.foliage>0 };
            }
            // Pipe-model approximation. A long shoot and a leafy fork both
            // contribute, even when the brush has thinned the last segment.
            for(int i=tree.Count-1;i>=0;i--)
            {
                var s=tree[i];
                if(s.parent<0)continue;
                ref var node=ref wood[i];
                ref var parent=ref wood[s.parent];
                var p=tree[s.parent];
                node.load+=Mathf.Clamp((s.point-p.point).magnitude,.03f,.35f)
                           +s.Strength*(s.foliage>0?.78f:.12f);
                parent.load+=node.load;
                if(parent.leader<0 || node.load>wood[parent.leader].load)parent.leader=i;
                if(s.foliage==0 || Vector3.Dot(s.normal,p.normal)<.93f)parent.canLift=false;
            }
            bool atPot=(tree[0].point-ClimbingVine.Bud).sqrMagnitude<=.0001f;
            // The seed's own normal is arbitrary. Its only outgoing branch
            // supplies the checked free space above the lip of the pot.
            if(atPot && children[0]==1)wood[0].canLift=tree[wood[0].leader].foliage>0;
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                ref var j=ref wood[i];
                float radius=.0023f+.00285f*Mathf.Sqrt(j.load/(1+j.load/106f));
                if(j.leader<0)radius*=.48f;
                if(children[i]>1)radius*=1.04f;
                if(s.parent>=0)radius=Mathf.Min(radius,wood[s.parent].radius*1.045f);
                // Only move out into a saved crown when all incident surfaces
                // agree. At corners the original swept stem is the safe bound.
                if(j.canLift && radius>.012f)
                {
                    float lift=Mathf.Min(.042f,radius*1.25f);
                    var outward=i==0?tree[j.leader].normal:s.normal;
                    j.center+=outward.normalized*lift;
                    radius=Mathf.Min(radius,.005f+lift*.80f);
                }
                else radius=Mathf.Min(radius,StemClearance);
                j.radius=radius;
            }
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                ref var j=ref wood[i];
                var incoming=s.parent>=0?(j.center-wood[s.parent].center).normalized:Vector3.zero;
                var outgoing=j.leader>=0?(wood[j.leader].center-j.center).normalized:Vector3.zero;
                j.tangent=(incoming+outgoing).normalized;
                if(j.tangent.sqrMagnitude<.5f)j.tangent=s.parent>=0?incoming:outgoing;
            }
            if(atPot && wood[0].radius>StemClearance)
            {
                // A mature plant grows a continuous foot around the baked seedling.
                ref var root=ref wood[0];
                var soil=ClimbingVine.Bud-Vector3.up*.145f;
                var bottom=Section(soil,Vector3.up,Vector3.right,root.radius*1.32f);
                var waist=Section(Vector3.Lerp(soil,root.center,.54f),Vector3.up,Vector3.right,root.radius*1.04f);
                root.tangent=(Vector3.up+root.tangent).normalized;
                root.end=Section(root.center,root.tangent,waist.axis,root.radius);
                Join(bottom,waist);Join(waist,root.end);
            }
            else if(!atPot)
            {
                Vector3 p=tree[0].point;
                var bottom=Section(p-Vector3.up*.15f,Vector3.up,Vector3.right,.016f);
                Join(bottom,Section(p,Vector3.up,Vector3.right,wood[0].radius));
            }
        }

        // Clamp the entire ring, not just the centreline. The original stem
        // capsule overlaps the outward crown capsule at each support sample.
        static Vector3 Fit(Vector3 delta,Vector3 n,float capacity,float radius)
        {
            var narrow=Vector3.ClampMagnitude(delta,Mathf.Max(0,StemClearance-radius));
            if(capacity<=0)return narrow;
            var c=n*capacity;
            var lifted=c+Vector3.ClampMagnitude(delta-c,capacity+.004f-radius);
            return radius<=StemClearance && (narrow-delta).sqrMagnitude<(lifted-delta).sqrMagnitude?narrow:lifted;
        }

        Vector3 OnStem(int spans,float u)
        {
            float f=u*spans;
            int k=Mathf.Min((int)f,spans-1);
            return Vector3.LerpUnclamped(curve[k],curve[k+1],f-k);
        }

        int Sweep(List<Sample> tree,int i,int parentSlot,int branchSlot)
        {
            var s=tree[i];
            ref var from=ref wood[s.parent];
            ref var to=ref wood[i];
            var a=from.center;var b=to.center;
            var dir=(b-a).normalized;
            float length=(b-a).magnitude;
            bool continuing=from.leader==i && from.end.sides!=0;
            var start=continuing?from.tangent:(dir+from.tangent*.38f).normalized;
            float r0=continuing?from.radius:Mathf.Min(from.radius,to.radius*1.32f+.0014f);
            float r1=to.radius;
            float bend=1-Mathf.Min(Vector3.Dot(start,dir),Vector3.Dot(to.tangent,dir));
            bool woody=Mathf.Max(r0,r1)>.012f;
            int spans=length<.066f?1:woody && bend>.13f?4:bend>.12f?3:woody || bend>.025f?2:1;
            curve[0]=a;curve[spans]=b;
            widths[0]=r0;widths[spans]=r1;
            var n=s.normal.normalized;
            float room=ClimbingVine.Reach(s.foliage);
            var side=Vector3.Cross(n,dir).normalized;
            // A slow sideways wander breaks up ruler-straight runs without
            // consuming any of the random sequence used for flowers.
            float drift=Mathf.Sin(b.x*6.7f+b.y*4.3f-b.z*5.8f)*Mathf.Min(length*.065f,.017f);
            float handle=length*.42f;
            for(int j=1;j<spans;j++)
            {
                float u=j/(float)spans,v=1-u;
                float belly=4*u*v;
                float r=Mathf.LerpUnclamped(r0,r1,u)*(1-.045f*belly);
                var rest=Vector3.LerpUnclamped(tree[s.parent].point,s.point,u);
                var point=Vector3.LerpUnclamped(a,b,u*u*(3-2*u))+
                          (start*v-to.tangent*u)*(3*u*v*handle)+side*(drift*belly);
                widths[j]=r;
                curve[j]=rest+Fit(point-rest,n,room,r);
            }
            slot=parentSlot;
            var ring=continuing?from.end:Section(a,start,Side(start),r0);
            var first=ring;
            var across=side.sqrMagnitude>.5f?side:ring.axis;
            if(Vector3.Dot(across,ring.axis)<0)across=-across;
            if(!continuing || vertices[ring.first].endNormal.a==0)
                FlattenRing(ring,a,across*r0,n,vertices[ring.first].color);
            slot=branchSlot;
            for(int j=1;j<=spans;j++)
            {
                var tangent=j==spans?to.tangent:(curve[j+1]-curve[j-1]).normalized;
                var next=Section(curve[j],tangent,ring.axis,widths[j]);
                FlattenRing(next,b,across*r1,n,vertices[next.first].color);
                Join(ring,next);
                ring=next;
            }
            to.end=ring;
            DistantFace(first.first,first.first+first.sides/2,ring.first);
            DistantFace(ring.first,first.first+first.sides/2,ring.first+ring.sides/2);
            if(to.leader<0)
                for(int j=2;j<ring.sides;j++)Face(ring.first,ring.first+j-1,ring.first+j);
            return spans;
        }

        static readonly Vector2[][] rings={null,null,null,UnitRing(3),UnitRing(4),null,UnitRing(6)};
        static Vector2[] UnitRing(int sides)
        {
            var result=new Vector2[sides];
            for(int k=0;k<sides;k++)
            {
                float t=k*6.2831853f/sides;
                result[k]=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
            }
            return result;
        }

        // Project the previous ring axis onto the new cross-section to avoid
        // abrupt twists. Only the older, thicker branches need extra sides.
        Ring Section(Vector3 p,Vector3 tangent,Vector3 axis,float radius)
        {
            if(tangent.sqrMagnitude<.5f)tangent=Vector3.up;
            var x=Vector3.ProjectOnPlane(axis,tangent);
            x=x.sqrMagnitude<.001f?Side(tangent):x.normalized;
            var y=Vector3.Cross(tangent,x);
            int sides=radius>.016f?6:radius>.005f?4:3;
            int first=vertexCount;
            var bark=Color32.Lerp(Ink(0x839333),Ink(0x834934),Mathf.InverseLerp(.002f,.008f,radius));
            bark=Color32.Lerp(bark,Ink(0x553324),Mathf.InverseLerp(.008f,.032f,radius));
            var unit=rings[sides];
            var ridge=Color32.Lerp(bark,Ink(0xd79a63),.16f);
            for(int k=0;k<sides;k++)
            {
                var radial=x*unit[k].x+y*unit[k].y;
                var tone=k%3==0?ridge:bark;
                Vertex(p+radial*radius,radial,tone);
            }
            return new Ring{first=first,sides=sides,axis=x};
        }

        // Stitch unlike resolutions without duplicating the ring at each joint.
        void Join(Ring a,Ring b)
        {
            int i=0,j=0;
            while(i<a.sides || j<b.sides)
            {
                int u=a.first+i%a.sides,v=b.first+j%b.sides;
                if((i+1)*b.sides<=(j+1)*a.sides)
                    Face(u,a.first+(++i)%a.sides,v);
                else Face(u,b.first+(++j)%b.sides,v);
            }
        }
    }
}
