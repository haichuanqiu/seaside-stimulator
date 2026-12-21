using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CoralBayNext.Editor
{
    // Bake shared guide meshes at import. The leaf shader opens and folds each blade in its local frame.
    [ScriptedImporter(6, "coconutpalm")]
    public sealed class CoconutPalmImporter : ScriptedImporter
    {
        [System.Serializable]
        sealed class Form { public int seed, fronds, leafletPairs; }

        sealed class Geometry
        {
            readonly List<Vector3> positions = new(), spans = new();
            readonly List<Color32> colors = new();
            readonly List<Vector4> blade = new();
            readonly List<Vector4> widthAxes = new();
            readonly List<Vector2> flex = new();
            readonly List<int> indices = new();
            public int Vertex(Vector3 position, Color color, Vector4 shape = default,
                Vector3 span = default, Vector2 movement = default, Vector3 widthAxis = default)
            {
                int i = positions.Count;
                positions.Add(position);
                colors.Add(color.linear);
                blade.Add(shape); spans.Add(span); flex.Add(movement);
                widthAxes.Add(new Vector4(widthAxis.x,widthAxis.y,widthAxis.z,1));
                return i;
            }
            public void Tri(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
            public void Quad(int a,int b,int c,int d) { Tri(a,b,c); Tri(a,c,d); }
            public void Join(int lower,int upper,int sides)
            {
                for (int i=0;i<sides;i++)
                {
                    int j=(i+1)%sides;
                    Quad(lower+i,upper+i,upper+j,lower+j);
                }
            }
            public Mesh Finish(string name, bool canopy=false, Mesh target=null)
            {
                var mesh=target ? target : new Mesh { name=name };
                mesh.Clear();
                mesh.SetVertices(positions); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
                if (canopy) { mesh.SetUVs(0,blade); mesh.SetUVs(1,spans); mesh.SetUVs(2,flex); mesh.SetTangents(widthAxes); }
                mesh.RecalculateNormals();
                if (canopy) { var bounds=mesh.bounds; bounds.Expand(new Vector3(.55f,.95f,.55f)); mesh.bounds=bounds; }
                return mesh;
            }
        }

        static readonly Vector3 Crown = new(-1.3513184f,2.9361138f,.029388428f);
        static Vector3 Axis(float t) => new(Crown.x*(t-.13f*Mathf.Sin(2*Mathf.PI*t)),
            Crown.y*t,Crown.z*t+.055f*Mathf.Sin(Mathf.PI*t));
        static float Radius(float t) => .102f+.063f*(1-t)+.057f*Mathf.Exp(-18*t)+.032f*Mathf.Pow(t,9);
        static Vector3 Radial(float a) => new(Mathf.Cos(a),0,Mathf.Sin(a));

        static Vector3 YoungStem(Geometry g)
        {
            const int sides=10;
            int previous=-1;
            var center=Vector3.zero;
            for(int ring=0;ring<=12;ring++)
            {
                float t=ring/12f;
                center=Vector3.up*Mathf.Lerp(-.04f,.68f,t)+Vector3.right*(.09f*t*t);
                float radius=Mathf.Lerp(.088f,.049f,t)+.024f*Mathf.Exp(-12*t);
                bool scar=ring%2==1;
                var tone=Color.Lerp(new Color(.55f,.36f,.19f),new Color(.52f,.64f,.23f),
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1,t)));
                int first=-1;
                for(int j=0;j<sides;j++)
                {
                    var n=Radial(j*2*Mathf.PI/sides);
                    int v=g.Vertex(center+n*(radius+(scar?.006f:0)),tone*(scar?.81f:1f));
                    if(j==0)first=v;
                }
                if(previous>=0)g.Join(previous,first,sides);
                previous=first;
            }
            int cap=g.Vertex(center+Vector3.up*.045f,new Color(.52f,.64f,.23f));
            for(int j=0;j<sides;j++)g.Tri(cap,previous+(j+1)%sides,previous+j);
            return center;
        }

        // Juvenile palms open split fans before developing pinnate fronds.
        internal static void YoungPalm(Mesh mesh,bool sprout)
        {
            var g=new Geometry();
            var up=Vector3.up;
            var root=sprout?up*.13f:YoungStem(g);
            if(sprout)
            {
                Ellipsoid(g,up*.075f-Vector3.right*.055f,new Vector3(.17f,.125f,.132f),
                    new Color(.54f,.35f,.16f),12,7);
                Ellipsoid(g,root,new Vector3(.069f,.119f,.067f),new Color(.47f,.57f,.18f),8,5);
            }
            var cuts=new System.Random(702);
            int count=sprout?3:5;
            for(int i=0;i<count;i++)
            {
                float tier=(float)i/(count-1), phase=(sprout?1.28f:.84f)+i*2.4f;
                var d=Radial(phase);
                var side=Vector3.Cross(up,d);
                var green=Color.Lerp(new Color(.19f,.51f,.22f),new Color(.68f,.81f,.23f),tier);
                float length=sprout?.36f:1f-.29f*tier;
                Vector3 Spine(float t)=>sprout
                    ? root+length*t*(d*(.83f-.72f*tier)+up*(1.18f+.24f*tier-t*(.94f-.65f*tier)))
                    : root+length*t*(d*(.99f-.52f*tier*tier)+up*(.98f+.32f*tier-t*(1.22f-.72f*tier)));
                int prev=-1;
                bool fan=sprout;
                int steps=fan?4:10;
                for(int j=0;j<=steps;j++)
                {
                    float t=(float)j/steps*(fan?.43f:1f);
                    var p=Spine(t);
                    var width=side*Mathf.Lerp(.014f,.003f,t);
                    int a=g.Vertex(p-width,green,movement:new Vector2(t,phase));
                    g.Vertex(p+width,green,movement:new Vector2(t,phase));
                    if(prev>=0)g.Quad(prev,prev+1,a+1,a);
                    prev=a;
                    if(fan && j==steps)
                    {
                        for(int k=-1;k<=1;k++)
                            Blade(g,p,(up*(.56f+tier*.43f)+d*(.86f-.75f*tier)+side*(k*.18f))*length,
                                side,.109f*length,.34f*length,t,phase,green,cuts,true);
                    }
                    else if(!fan && j>=3)
                    {
                        var tangent=(Spine(t+.01f)-p).normalized;
                        for(int k=-1;k<=1;k+=2)
                            Blade(g,p,length*(side*k*(.41f-.31f*t)+tangent*(.18f+.15f*t)+up*.06f),
                                tangent,.075f*length,.21f*length,t,phase,green,cuts);
                    }
                }
            }
            g.Finish(mesh.name,true,mesh);
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var form=JsonUtility.FromJson<Form>(File.ReadAllText(ctx.assetPath));
            var random=new System.Random(form.seed);
            float Range(float lo,float hi) => Mathf.Lerp(lo,hi,(float)random.NextDouble());
            var wood=new Geometry();
            int last=-1;
            const int sides=12, scars=24;
            for (int ring=0;ring<=scars;ring++)
            {
                float tone=Range(-.05f,.05f);
                for (int band=0;band<(ring==scars?1:3);band++)
                {
                    float t=(ring+(band==1?.10f:band==2?.24f:0))/scars;
                    var bark=Color.Lerp(new Color(.53f,.43f,.32f),new Color(.67f,.60f,.45f),t);
                    bark=Color.Lerp(bark,new Color(.51f,.54f,.31f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.83f,1,t)));
                    int start=-1;
                    for (int i=0;i<sides;i++)
                    {
                        float a=i*2*Mathf.PI/sides;
                        float skew=Mathf.Sin(a+ring*.37f)*.016f*Mathf.Sin(t*Mathf.PI);
                        float radius=Radius(t)*(1+.035f*Mathf.Sin(3*a+t*4))+(band==1?.0045f:0);
                        var p=Axis(t)+Radial(a)*radius+Vector3.up*skew;
                        float value=1+tone+(band==0?-.055f:band==1?.026f:0)+.035f*Mathf.Cos(3*a);
                        int index=wood.Vertex(p,bark*value);
                        if(i==0)start=index;
                    }
                    if(last>=0)wood.Join(last,start,sides);
                    last=start;
                }
            }
            int cap=wood.Vertex(Crown,new Color(.52f,.54f,.29f));
            for(int i=0;i<sides;i++) wood.Tri(cap,last+(i+1)%sides,last+i);
            for(int i=0;i<5;i++)
            {
                float a=i*2.4f+.3f, size=Range(.104f,.135f);
                var center=Crown+Radial(a)*Range(.13f,.22f)+Vector3.down*Range(.10f,.23f);
                Ellipsoid(wood,center,new Vector3(size,size*1.26f,size),Color.Lerp(
                    new Color(.43f,.48f,.20f),new Color(.64f,.51f,.26f),Range(0,1)),8,5);
            }

            var canopy=new Geometry();
            var tipCuts=new System.Random(form.seed ^ 0x4C454146);
            for(int f=0;f<form.fronds;f++)
            {
                float tier=(float)f/(form.fronds-1);
                float angle=f*2.399963f+Range(-.11f,.11f);
                Vector3 forward=Radial(angle), side=Vector3.Cross(Vector3.up,forward);
                float len=Mathf.Lerp(1.94f,.83f,tier*tier)*Range(.89f,1.08f);
                float rise=Mathf.Lerp(.40f,1.14f,tier)+Range(-.10f,.09f);
                float end=Mathf.Lerp(-.68f,.79f,tier*tier)+Range(-.14f,.13f);
                float sweep=Range(-.40f,.40f), phase=Range(0,6.28f);
                // Young fronds open on an upward diagonal. Older outer fronds carry a deeper arch.
                float young=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.82f,tier));
                float tipHeight=Mathf.Lerp(end,.88f*rise+.12f*end,young);
                float arch=Mathf.Lerp(rise*3.35f-end,.43f*len,young);
                Vector3 Spine(float t) => forward*(.035f+len*t)+side*(sweep*t*t)+
                    Vector3.up*(.03f+tier*.14f+tipHeight*t+arch*t*(1-t));
                Vector3 SpineTangent(float t) => (forward*len+side*(2*sweep*t)+
                    Vector3.up*(tipHeight+arch*(1-2*t))).normalized;
                var green=Color.Lerp(new Color(.22f,.48f,.31f),new Color(.51f,.67f,.32f),tier);
                green=Color.Lerp(green,new Color(.36f,.58f,.43f),Range(0,.30f));
                int previous=-1;
                for(int i=0;i<=12;i++)
                {
                    float t=i/12f, width=Mathf.Lerp(.037f,.004f,t);
                    var point=Spine(t);
                    int start=canopy.Vertex(point+side*width,green*1.08f,movement:new Vector2(t,phase));
                    canopy.Vertex(point+Vector3.up*width*.85f,new Color(.63f,.67f,.36f),movement:new Vector2(t,phase));
                    canopy.Vertex(point-side*width,green,movement:new Vector2(t,phase));
                    if(previous>=0) { canopy.Quad(previous,start,start+1,previous+1); canopy.Quad(previous+1,start+1,start+2,previous+2); }
                    previous=start;
                }
                int pairs=Mathf.RoundToInt(form.leafletPairs*Mathf.Lerp(1,.66f,tier*tier));
                for(int sign=-1;sign<=1;sign+=2)
                for(int i=0;i<pairs;i++)
                {
                    float station=(i+.32f+Range(-.15f,.15f)+(sign>0?.34f:0))/pairs;
                    float t=.075f+.915f*(station+.32f*station*(1-station));
                    float envelope=.44f+.56f*Mathf.Sin(Mathf.PI*t);
                    float length=len*envelope*Range(.31f,.40f);
                    Vector3 along=SpineTangent(t);
                    Vector3 axis=(side*sign*Mathf.Lerp(.98f,.57f,t)+along*(.26f+.55f*t+Range(-.10f,.10f))).normalized;
                    float lift=Mathf.Lerp(.24f+.18f*tier,.14f,young)+Range(-.09f,.09f);
                    var span=(axis+Vector3.up*lift)*length;
                    float drop=length*Range(.65f,1.0f)*Mathf.Lerp(1-.25f*tier,.24f,young);
                    float halfWidth=len*Range(.040f,.053f)*Mathf.Lerp(.68f,1,envelope);
                    var pigment=green*Range(.89f,1.09f);
                    if(tier<.3f) pigment=Color.Lerp(pigment,new Color(.61f,.58f,.29f),Range(.04f,.22f));
                    // The broad base follows the rachis, including its slope at the hanging tip.
                    Blade(canopy,Spine(t),span,along,halfWidth,drop,t,phase,pigment,tipCuts);
                }
                var tip=SpineTangent(1);
                Blade(canopy,Spine(1),tip*(len*.13f),Vector3.Cross(Vector3.up,tip).normalized,
                    len*.023f,len*Mathf.Lerp(.035f,.010f,young),1,phase,green,tipCuts);
            }
            var stemCollider=new Geometry();
            int prev=-1;
            for(int k=0;k<=6;k++)
            {
                float t=k/6f; int start=-1;
                for(int j=0;j<8;j++){int v=stemCollider.Vertex(Axis(t)+Radial(j*Mathf.PI*.25f)*Radius(t),Color.white); if(j==0)start=v;}
                if(prev>=0)stemCollider.Join(prev,start,8);prev=start;
            }
            var crownCollider=new Geometry();
            Ellipsoid(crownCollider,new Vector3(0,.22f,0),new Vector3(1.58f,.68f,1.55f),Color.white,10,5);
            var body=wood.Finish("Palm stem and fruit");
            ctx.AddObjectToAsset("stem",body); ctx.SetMainObject(body);
            ctx.AddObjectToAsset("leaves",canopy.Finish("Palm frond guides",true));
            ctx.AddObjectToAsset("stemHull",stemCollider.Finish("Palm stem hull"));
            ctx.AddObjectToAsset("crownHull",crownCollider.Finish("Palm crown hull"));
        }

        static void Blade(Geometry mesh,Vector3 root,Vector3 span,Vector3 across,float width,float drop,float t,float phase,
            Color color,System.Random tipCuts,bool spear=false)
        {
            // A narrow rest strip supplies a conservative pickable silhouette. UV0 carries the
            // coordinates across/along the blade and the dimensions for its final folded profile.
            if (Vector3.Cross(span,across).y<0) across=-across;
            // Cut across the tapered blade at a slight diagonal, keeping its central fold.
            float cutAt=Mathf.Lerp(.60f,.70f,(float)tipCuts.NextDouble());
            float cutAngle=Mathf.Lerp(15f,38f,(float)tipCuts.NextDouble())*Mathf.Deg2Rad;
            float tipHalfWidth=width*(1-cutAt)*(1+.45f*cutAt);
            float slant=Mathf.Min(.07f,Mathf.Tan(cutAngle)*tipHalfWidth/span.magnitude);
            if(tipCuts.Next(2)==0)slant=-slant;
            if(spear) { cutAt=.975f; slant=0; }
            int previous=-1;
            for(int row=0;row<4;row++)
            {
                int start=-1;
                for(int j=0;j<3;j++)
                {
                    float edge=j-1;
                    float u=row switch { 0=>0, 1=>.31f, 2=>(.31f+cutAt)*.5f, _=>cutAt+edge*slant };
                    var center=root+span*u;
                    float w=spear && row==0 ? width*.10f : width;
                    int index=mesh.Vertex(center+across*(edge*w*.24f),color,
                        new Vector4(u,edge,w,drop),span,new Vector2(t,phase),across);
                    if(j==0)start=index;
                }
                if(previous>=0){mesh.Quad(previous,start,start+1,previous+1);mesh.Quad(previous+1,start+1,start+2,previous+2);}
                previous=start;
            }
        }

        static void Ellipsoid(Geometry mesh,Vector3 center,Vector3 radius,Color color,int sides,int rows)
        {
            int previous=-1;
            for(int row=0;row<=rows;row++)
            {
                float lat=(row/(float)rows-.5f)*Mathf.PI; int start=-1;
                for(int j=0;j<sides;j++)
                {
                    var normal=Radial(j*2*Mathf.PI/sides)*Mathf.Cos(lat)+Vector3.up*Mathf.Sin(lat);
                    int v=mesh.Vertex(center+Vector3.Scale(radius,normal),color*(.94f+.06f*Mathf.Sin(lat)));
                    if(j==0)start=v;
                }
                if(previous>=0)mesh.Join(previous,start,sides); previous=start;
            }
        }
    }
}
