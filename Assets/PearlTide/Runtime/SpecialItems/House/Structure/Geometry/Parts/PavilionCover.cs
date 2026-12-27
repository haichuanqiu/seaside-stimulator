using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal sealed class PavilionCover : ISurfaceMaterialGenerator
    {
        readonly bool sail;
        public PavilionCover(bool sail)=>this.sail=sail;
        public string Id=>sail?"canvas":"trellis";
        public BuildingPartResult Generate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core)
        {
            if(part.SupportHeight<=0)return source;
            var faces=new List<PlanarSurface>();
            var key="roof:"+part.Id;
            foreach(var face in source.Surfaces)
                if(face.MaterialId!=key)faces.Add(face);
            float left=-part.Width*.5f-part.LeftExtension,right=part.Width*.5f+part.RightExtension;
            float back=-part.Length*.5f-part.BackExtension,front=part.Length*.5f+part.FrontExtension;
            Vector3 At(float x,float z,float h)=>part.Center+part.AxisX*x+part.AxisZ*z+part.AxisY*h;
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
            {
                faces.Add(GeometryMath.Patch(new[]{a,b,c,d},normal,key,"Canopy "+part.Id,source.FloorIndex,SurfaceKind.Roof));
            }
            if(sail)
            {
                // The tie beams meet directly over the posts. Use those same
                // spans, including the additional bays on a wide pavilion.
                float halfW=part.WallWidth*.5f,halfD=part.WallLength*.5f;
                float inset=(part.Width-part.WallWidth)*.5f;
                float Bay(float extension)=>part.RidgeHeight>0 && inset+extension>=1.15f
                    ? inset+extension-.36f:0;
                left=-halfW-Bay(part.LeftExtension);right=halfW+Bay(part.RightExtension);
                back=-halfD;front=halfD;
                float drop=Mathf.Clamp(Mathf.Min(right-left,front-back)*.076f,.13f,.49f);
                // A tensioned hem pulls inward on the unsupported spans. Keep
                // the four corners exactly over the posts of the wooden frame.
                float tuck=Mathf.Min(right-left,front-back)*.114f;
                Vector3 Pin(float u,float v)
                {
                    float x=2*u-1,z=2*v-1;
                    float warp=1-x*x,weft=1-z*z;
                    float h=-BuildingPartSolver.RoofDepth-.096f-drop*warp*weft;
                    return At(Mathf.Lerp(left,right,u)-x*weft*tuck,Mathf.Lerp(back,front,v)-z*warp*tuck,h);
                }
                void Panel(Vector3 a,Vector3 b,Vector3 c)
                {
                    var normal=Vector3.Cross(b-a,c-a).normalized;
                    foreach(var n in new[]{normal,-normal})
                        faces.Add(GeometryMath.Patch(new[]{a,b,c},n,key,"Sail "+part.Id,source.FloorIndex,SurfaceKind.Roof));
                }
                const int steps=18;
                for(int i=0;i<steps;i++)for(int j=0;j<steps;j++)
                {
                    float u=i/(float)steps,v=j/(float)steps,t=1f/steps;
                    var a=Pin(u,v);var b=Pin(u+t,v);var c=Pin(u+t,v+t);var d=Pin(u,v+t);
                    if((u<.5f)==(v<.5f)){Panel(a,b,c);Panel(a,c,d);}
                    else {Panel(a,b,d);Panel(b,c,d);}
                    // Doubled hem and a narrow fascia along every exposed edge.
                    void Hem(Vector3 p,Vector3 q)
                    {
                        var drop=part.AxisY*.048f;
                        Panel(p,q,q-drop);Panel(p,q-drop,p-drop);
                    }
                    if(i==0)Hem(d,a);
                    if(j==0)Hem(a,b);
                    if(i==steps-1)Hem(b,c);
                    if(j==steps-1)Hem(c,d);
                }
            }
            else
            {
                int count=Mathf.Clamp(Mathf.RoundToInt((right-left)/.31f),3,90);
                var x=part.AxisX*.068f;var y=part.AxisY*.085f;var z=part.AxisZ*((front-back)*.5f+.18f);
                for(int i=0;i<count;i++)
                {
                    var center=At(Mathf.Lerp(left,right,(i+.5f)/count),(back+front)*.5f,-.043f);
                    void Pair(Vector3 n,Vector3 s,Vector3 t)
                    {
                        foreach(int sign in new[]{-1,1})
                        {
                            var p=center+n*sign;
                            Face(p-s-t,p+s-t,p+s+t,p-s+t,n.normalized*sign);
                        }
                    }
                    Pair(x,y,z);Pair(y,z,x);Pair(z,x,y);
                }
            }
            return new BuildingPartResult(source.PartId,faces,source.FloorIndex);
        }
    }
}
