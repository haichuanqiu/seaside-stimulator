using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PearlTide.Editor
{
    // Bake in place so construction prefabs, colony picking and Resources share the same geometry.
    public sealed class CoralBaker
    {
        const string Folder = "Assets/PearlTide/Resort/Reef/Resources/PearlResort/";
        readonly List<Vector3> points = new();
        readonly List<Color32> colors = new();
        readonly List<Vector2> uv = new();
        readonly List<int> indices = new();
        readonly System.Random rng;
        readonly string form;
        int site;
        float R(float a,float b) => Lerp(a,b,(float)rng.NextDouble());
        static Vector3 Rad(float a) => new(Cos(a),0,Sin(a));
        static readonly Vector3 Up = Vector3.up;

        CoralBaker(string name)
        {
            form=name;
            int seed=17;
            foreach(char c in name) seed=unchecked(seed*31+c);
            rng=new System.Random(seed);
        }

        // Each lobe is an independent closed sweep. Alpha identifies an inherited
        // pigment per triangle; the stone pedestal occupies the low alpha range.
        void Sweep(int sides,int steps,System.Func<float,float,Vector3> surface,bool stone=false)
        {
            int start=points.Count;
            byte pigment=stone?(byte)0:(byte)(240+site++%16);
            for(int j=0;j<=steps;j++)
            {
                float t=(float)j/steps;
                bool pole=j==0||j==steps;
                int row=points.Count;
                for(int i=0;i<(pole?1:sides);i++)
                {
                    float a=2*PI*i/sides;
                    var p=surface(t,a);
                    points.Add(p);
                    float light=Clamp01(.24f+.51f*p.y+.32f*t);
                    colors.Add(new Color32((byte)(255*t),(byte)(130+125*light),(byte)(255*light),pigment));
                    uv.Add(new Vector2(.5f+.56f*p.x,.5f+.56f*p.z));
                }
                if(j==0)continue;
                for(int i=0;i<sides;i++)
                {
                    int k=(i+1)%sides;
                    int a=j==1?start:row-sides+i, b=row-sides+k;
                    int c=pole?row:row+i, d=row+k;
                    if(!pole){indices.Add(a);indices.Add(c);indices.Add(d);}
                    if(j>1){indices.Add(a);indices.Add(pole?row:d);indices.Add(b);}
                }
            }
        }

        void Mound(Vector3 centre,Vector3 radii,bool stone=false)
        {
            float phase=R(0,6);
            Sweep(stone?18:26,stone?8:12,(t,a)=>{
                float h=(t-.5f)*PI;
                float r=Cos(h)*(1+.074f*Sin(5*a+phase+2*t)+.037f*Sin(9*a-3*t));
                return centre+Vector3.Scale(radii,Rad(a)*r+Up*Sin(h));
            },stone);
        }

        void Branch(Vector3 root,Vector3 delta,float width,int depth)
        {
            var axis=delta.normalized;
            var x=Vector3.Cross(axis,Vector3.forward).normalized;
            var z=Vector3.Cross(x,axis);
            var bend=Rad(R(0,6.28f))*delta.magnitude*.11f;
            Vector3 Centre(float t)=>root+delta*t+bend*Sin(t*PI);
            Sweep(depth==0?6:8,depth==0?5:8,(t,a)=>{
                float radius=width*(1-.55f*t)*Min(1,Min(t*7,(1-t)*7));
                return Centre(t)+(x*Cos(a)+z*Sin(a))*radius;
            });
            if(depth==0)return;
            float phase=R(0,6);
            for(int i=0;i<4;i++)
            {
                float t=.28f+.17f*i+R(-.05f,.05f);
                Vector3 side=Rad(phase+i*2.4f);
                if(form=="Antler")side.z*=.18f;
                var dir=(axis*.42f+Up*.57f+side*R(.5f,1.24f)).normalized;
                Branch(Centre(t),dir*delta.magnitude*R(.35f,.62f),width*.54f,depth-1);
            }
        }

        // A folded dish has a lower skin, a rounded lip and a recessed top.
        void Dish(Vector3 centre,float radius,float cup,float angle,float tilt)
        {
            float phase=R(0,6);
            var rot=Quaternion.Euler(0,angle,tilt);
            Sweep(28,10,(t,a)=>{
                float r=Sin(t*PI);
                float ripple=Sin(6*a+phase)+.53f*Sin(11*a+2*phase);
                float y=cup*r*r+.074f*r*r*r*ripple-.082f*Cos(t*PI);
                var p=Rad(a)*(r*(1+.055f*ripple+.11f*Sin(3*a+phase)));
                p.z*=.78f;
                return centre+rot*(p+Up*y)*radius;
            });
        }

        void Grow()
        {
            Mound(new Vector3(0,-.075f,0),new Vector3(.48f,.19f,.39f),true);
            switch(form)
            {
                case "Maze":
                    Mound(Up*.28f,new Vector3(.72f,.54f,.65f));
                    break;
                case "Atoll": case "Garden": case "Bloom":
                    int lobes=form=="Bloom"?23:14;
                    for(int i=0;i<lobes;i++)
                    {
                        float d=Sqrt((i+.5f)/lobes);
                        float r=R(.16f,.28f);
                        var pos=Rad(i*2.4f)*(.53f*d);
                        if(form=="Atoll")pos=Rad(i*2.4f)*R(.39f,.56f);
                        Mound(pos+Up*.10f,new Vector3(r,r*(form=="Garden"?1.5f:.93f)*(1.6f-d*.6f),r));
                    }
                    break;
                case "Scroll": case "Rosette": case "Shelf": case "Cascade": case "Terraces":
                    bool rose=form=="Rosette", scroll=form=="Scroll";
                    int count=rose?17:scroll?12:form=="Shelf"?6:10;
                    Branch(-Up*.08f,Up*.86f,.145f,0);
                    for(int i=0;i<count;i++)
                    {
                        float t=(float)i/count, a=i*137.51f;
                        float tilt=rose?Lerp(20,68,t):scroll?R(42,68):R(-9,9);
                        float r=form=="Shelf"?.68f:rose?.51f:scroll?.44f:.49f;
                        var joint=Up*(.02f+t*.55f);
                        var centre=Up*(.09f+t*.61f)+Rad(-a*Deg2Rad)*(form=="Cascade"?.31f:.15f);
                        Branch(joint,centre-joint,.061f,0);
                        Dish(centre,r*R(.78f,1.1f),rose||scroll?.48f:.16f,a,tilt);
                    }
                    break;
                case "Antler": case "Thicket": case "Forest": case "Coppice": case "Flowers": case "Diadem":
                    int stems=form=="Forest"?15:form=="Antler"?6:form=="Thicket"?13:9;
                    for(int i=0;i<stems;i++)
                    {
                        var side=Rad(i*2.4f)*Sqrt((i+.5f)/stems);
                        if(form=="Antler")side.z*=.18f;
                        var root=side*.34f-Up*.04f;
                        float spread=form=="Antler"?.68f:form=="Forest"?.12f:.39f;
                        float height=form=="Diadem"?.4f+.7f*side.magnitude:R(.56f,1.14f);
                        var delta=side*spread+Up*height;
                        Branch(root,delta,form=="Coppice"?.112f:.068f,2);
                        if(form=="Flowers")Dish(root+delta,.22f,.63f,i*137,R(0,32));
                    }
                    break;
                default:throw new System.ArgumentException(form);
            }
        }

        void Bake(Mesh mesh)
        {
            Grow();
            var old=mesh.bounds;
            var bounds=new Bounds(points[0],Vector3.zero);
            foreach(var p in points)bounds.Encapsulate(p);
            // Preserve the seabed plane as well as the prefab's exact local extents.
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];
                p.x=old.center.x+(p.x-bounds.center.x)*old.size.x/bounds.size.x;
                p.z=old.center.z+(p.z-bounds.center.z)*old.size.z/bounds.size.z;
                p.y*=p.y<0?old.min.y/bounds.min.y:old.max.y/bounds.max.y;
                points[i]=p;
            }
            mesh.Clear(false);
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            if(form=="Maze")mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }

        [MenuItem("PearlTide/Rebuild procedural corals")]
        public static void Rebuild()
        {
            foreach(string guid in AssetDatabase.FindAssets("t:Mesh",new[]{Folder.TrimEnd('/')}))
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                new CoralBaker(mesh.name).Bake(mesh);
            }
        }
    }
}
