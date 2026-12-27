#if UNITY_EDITOR
using UnityEngine;

namespace PearlTide.Presentation
{
    public static class PottedMonstera
    {
        public static Mesh Bake(bool distant) => VineGeometry.BakeFoliage(g =>
        {
            // Stagger the petioles around a short climbing stem. Keep younger
            // leaves upright, with the broad older blades spilling over the rim.
            var basePoint = new Vector3(0,.476f,0);
            var crown = new Vector3(-.035f,.96f,.012f);
            Color32 olive = new(58,96,37,255), lime = new(149,184,63,255);
            g.Reed(basePoint,crown,.028f,.014f,olive,lime);
            void Leaf(float azimuth,float height,float spread,float lift,float size,float twist,float maturity=1f)
            {
                var dir=Quaternion.Euler(0,azimuth,0)*Vector3.forward;
                var axis=(dir+Vector3.up*lift).normalized;
                var start=Vector3.Lerp(basePoint,crown,Mathf.InverseLerp(.55f,1.28f,height)*.89f);
                var elbow=new Vector3(0,height,0)+dir*spread;
                var mid=Vector3.Lerp(start,elbow,.62f)-dir*.025f;
                g.Reed(start,mid,.013f,.010f,olive,new Color32(88,141,46,255));
                g.Reed(mid,elbow,.010f,.008f,new Color32(88,141,46,255),olive);
                MonsteraBlade.Grow(g,elbow+axis*size,axis,size,twist,distant,maturity);
            }
            Leaf(5,.607f,.095f,.33f,.18f,2.9f,.31f);
            Leaf(132,.616f,.087f,.64f,.19f,6.16f,.5f);
            Leaf(245,.65f,.095f,.61f,.206f,3.32f,.2f);
            Leaf(64,.715f,.106f,.52f,.267f,6.38f);
            Leaf(185,.746f,.082f,.41f,.269f,3.28f);
            Leaf(302,.812f,.066f,.69f,.268f,6.53f);
            Leaf(107,.88f,.065f,.75f,.287f,3.37f);
            Leaf(220,.931f,.06f,.52f,.281f,5.95f);
            Leaf(350,.98f,.062f,.64f,.238f,3.46f);
            Leaf(144,1.056f,.056f,.51f,.244f,6.42f,.68f);
            Leaf(261,1.13f,.037f,.16f,.183f,2.71f,.24f);
        });
    }
}
#endif
