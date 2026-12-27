using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using PearlTide.Presentation.BuildingGeometry;

namespace PearlTide.Presentation
{
    // Geometry snapshots are immutable. No Unity objects are touched by the worker.
    internal static class RoomLightField
    {
        static readonly HashSet<HouseRoomConnectivity> houses=new();
        static readonly List<(BuildingGeometryResult geometry, Matrix4x4 matrix)> buildings=new();
        static readonly List<(Vector3 position, Color color, float range)> lamps=new();
        static Texture3D texture;
        static Task<Grid> pending;
        static float nextCheck;
        static bool dirty;
        static readonly int Map=Shader.PropertyToID("_BayRoomLight");
        static readonly int Origin=Shader.PropertyToID("_BayRoomOrigin");
        static readonly int Scale=Shader.PropertyToID("_BayRoomScale");

        internal static void Register(HouseRoomConnectivity house)
        {
            houses.Add(house);
            dirty=true;
            nextCheck=0;
        }

        internal static void Remove(HouseRoomConnectivity house)
        {
            houses.Remove(house);
            dirty=true;
            if(houses.Count!=0)return;
            pending=null;
            buildings.Clear();
            lamps.Clear();
            Clear();
        }

        // The fast edit mesh bypasses the final solver. Never project a previous
        // roof into newly edited walls, even while a worker is still in flight.
        internal static void InvalidateStructure()
        {
            dirty=true;
            nextCheck=0;
            Shader.SetGlobalVector(Scale,Vector4.zero);
        }

        static void Clear()
        {
            Shader.SetGlobalVector(Scale,Vector4.zero);
            Shader.SetGlobalTexture(Map,null);
            if(texture)UnityEngine.Object.Destroy(texture);
            texture=null;
        }

        internal static void Tick()
        {
            if(pending!=null)
            {
                if(!pending.IsCompleted)return;
                var done=pending;
                pending=null;
                if(done.IsFaulted)Debug.LogException(done.Exception);
                else if(!dirty)Publish(done.Result);
            }
            if(Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.32f;
            int count=0;
            foreach(var house in houses)
            {
                if(house.LightGeometry==null)continue;
                var entry=(house.LightGeometry,house.transform.localToWorldMatrix);
                if(count==buildings.Count){buildings.Add(entry);dirty=true;}
                else if(buildings[count]!=entry){buildings[count]=entry;dirty=true;}
                count++;
            }
            if(count<buildings.Count){buildings.RemoveRange(count,buildings.Count-count);dirty=true;}
            count=0;
            foreach(var light in RoomLamp.Sources)
            {
                if(!light || !light.isActiveAndEnabled || light.intensity<=0)continue;
                // Wall lantern pivots sit on the wall. Seed on the bulb side.
                var p=light.transform.position;
                if(!light.TryGetComponent<RattanPendant>(out _))p+=light.transform.forward*.28f;
                var entry=(p,light.color.linear*light.intensity,light.range);
                if(count==lamps.Count){lamps.Add(entry);dirty=true;}
                else if(lamps[count]!=entry){lamps[count]=entry;dirty=true;}
                count++;
            }
            if(count<lamps.Count){lamps.RemoveRange(count,lamps.Count-count);dirty=true;}
            if(!dirty)return;
            dirty=false;
            var snapshot=buildings.ToArray();
            var lights=lamps.ToArray();
            pending=PearlTide.Simulation.PlayerWork.Run(()=>new Grid(snapshot,lights));
        }

        static void Publish(Grid g)
        {
            if(g.pixels==null){Clear();return;}
            if(!texture || texture.width!=g.w || texture.height!=g.h || texture.depth!=g.d)
            {
                if(texture)UnityEngine.Object.Destroy(texture);
                texture=new Texture3D(g.w,g.h,g.d,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                {name="Room daylight and lamp spill",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            }
            texture.SetPixelData(g.pixels,0);
            texture.Apply(false,false);
            Shader.SetGlobalTexture(Map,texture);
            Shader.SetGlobalVector(Origin,new Vector4(g.origin.x,g.origin.y,g.origin.z,g.cell));
            Shader.SetGlobalVector(Scale,new Vector4(1f/g.w,1f/g.h,1f/g.d,1));
        }

        sealed class Grid
        {
            public readonly int w,h,d;
            public readonly float cell;
            public readonly Vector3 origin;
            public readonly Color32[] pixels;
            readonly byte[] blocked;
            readonly int[] stride;
            // Each bit blocks a link between adjacent probes, so thin walls need no voxel thickness.
            void Barrier(Vector3 a,Vector3 b,Vector3 c)
            {
                a=(a-origin)/cell;
                b=(b-origin)/cell;
                c=(c-origin)/cell;
                Vector3 ab=b-a,ac=c-a,n=Vector3.Cross(ab,ac);
                var min=Vector3.Min(a,Vector3.Min(b,c));
                var max=Vector3.Max(a,Vector3.Max(b,c));
                for(int k=0;k<3;k++)
                {
                    if(Mathf.Abs(n[k])<1e-7f)continue;
                    int u=(k+1)%3,v=(k+2)%3;
                    for(int y=Mathf.CeilToInt(min[v]);y<=max[v];y++)
                    for(int x=Mathf.CeilToInt(min[u]);x<=max[u];x++)
                    {
                        float s=((x-a[u])*ac[v]-(y-a[v])*ac[u])/n[k];
                        float t=(ab[u]*(y-a[v])-ab[v]*(x-a[u]))/n[k];
                        if(s<-.00001f || t<-.00001f || s+t>1.00001f)continue;
                        int z=Mathf.FloorToInt(a[k]+s*ab[k]+t*ac[k]);
                        int i=x*stride[u]+y*stride[v]+z*stride[k];
                        blocked[i]|=(byte)(1<<(2*k));
                        blocked[i+stride[k]]|=(byte)(2<<(2*k));
                    }
                }
            }

            public Grid((BuildingGeometryResult geometry,Matrix4x4 matrix)[] buildings,
                (Vector3 position,Color color,float range)[] lights)
            {
                var points=new List<Vector3>();
                // A pavilion has no room floor. Its posts define the lower extent
                // of the volume but must not occlude light like full walls.
                var feet=new List<Vector3>();
                foreach(var (g,m) in buildings)
                {
                    void Add(IReadOnlyList<PlanarSurface> faces)
                    {
                        foreach(var face in faces)
                        {
                            if(face.Kind==SurfaceKind.PavilionPost)
                            {
                                foreach(var loop in face.Region.CopyPaths())
                                    foreach(var pt in loop)
                                        feet.Add(m.MultiplyPoint3x4(face.Plane.Unproject(GeometryMath.Vector(pt))));
                                continue;
                            }
                            if(face.Kind is SurfaceKind.Detail or SurfaceKind.RoofDecoration)continue;
                            foreach(var tri in GeometryMath.Triangulate(face.Region))
                                if(tri.Count==3)foreach(var pt in tri)
                                    points.Add(m.MultiplyPoint3x4(face.Plane.Unproject(GeometryMath.Vector(pt))));
                        }
                    }
                    Add(g.Walls.ExteriorWalls);
                    Add(g.Walls.InteriorWalls);
                    Add(g.FloorCeiling.Ceilings);
                    Add(g.FloorCeiling.Floors);
                    foreach(var part in g.Parts)Add(part.Surfaces);
                }
                if(points.Count==0)return;
                var bounds=new Bounds(points[0],Vector3.zero);
                foreach(var p in points)bounds.Encapsulate(p);
                foreach(var p in feet)bounds.Encapsulate(p);
                var size=bounds.size;
                cell=.36f;
                do
                {
                    w=Mathf.CeilToInt(size.x/cell)+8;
                    h=Mathf.CeilToInt(size.y/cell)+8;
                    d=Mathf.CeilToInt(size.z/cell)+8;
                    if(w<=512 && d<=512 && h<=128 && (long)w*h*d<=1800000)break;
                    cell*=1.18f;
                }while(true);
                origin=bounds.min-Vector3.one*(3.47f*cell);
                stride=new[]{1,w,w*h};
                int length=w*h*d;
                pixels=new Color32[length];
                blocked=new byte[length];
                for(int i=0;i<points.Count;i+=3)Barrier(points[i],points[i+1],points[i+2]);
                var sky=new float[length];
                var queue=new Queue<int>();
                var offsets=new[]{1,-1,w,-w,w*h,-w*h};
                for(int z=0;z<d;z++)
                for(int x=0;x<w;x++)
                {
                    bool exposed=true;
                    for(int y=h-1;y>=0;y--)
                    {
                        int i=x+w*(y+h*z);
                        exposed&=(blocked[i]&4)==0;
                        if(exposed)sky[i]=1;
                        if(x==0)blocked[i]|=2;
                        if(x==w-1)blocked[i]|=1;
                        if(y==0)blocked[i]|=8;
                        if(y==h-1)blocked[i]|=4;
                        if(z==0)blocked[i]|=32;
                        if(z==d-1)blocked[i]|=16;
                    }
                }

                // Only enqueue the sky boundary. Diffuse through windows and open sides.
                for(int i=0;i<length;i++)
                {
                    if(sky[i]==0)continue;
                    for(int k=0;k<6;k++)
                        if((blocked[i]&(1<<k))==0 && sky[i+offsets[k]]==0){queue.Enqueue(i);break;}
                }
                void Spread(float[] values,float loss,List<int> touched)
                {
                    while(queue.Count>0)
                    {
                        int i=queue.Dequeue();
                        float value=values[i]-loss;
                        if(value<=0)continue;
                        for(int k=0;k<6;k++)
                        {
                            if((blocked[i]&(1<<k))!=0)continue;
                            int j=i+offsets[k];
                            if(values[j]>=value)continue;
                            values[j]=value;
                            touched?.Add(j);
                            queue.Enqueue(j);
                        }
                    }
                }
                Spread(sky,cell/12f,null);
                // Count clear horizontal paths to open sky. A wide roof still
                // receives daylight across the entire deck, even far from eaves.
                var sides=new byte[length];
                foreach(int k in new[]{0,1,4,5})
                {
                    int offset=offsets[k];
                    for(int j=0;j<length;j++)
                    {
                        int i=offset>0 ? length-1-j : j;
                        if((blocked[i]&(1<<k))!=0)continue;
                        if(sky[i+offset]==1 || (sides[i+offset]&(1<<k))!=0)
                            sides[i]|=(byte)(1<<k);
                    }
                }
                // Relax the field across open links. Narrow apertures admit less light.
                var temp=(float[])sky.Clone();
                var shaded=new List<int>();
                for(int i=0;i<length;i++)
                    if(sky[i]>0 && sky[i]<1)shaded.Add(i);
                for(int pass=0;pass<36;pass++)
                {
                    foreach(int i in shaded)
                    {
                        float sum=sky[i]*2;
                        for(int k=0;k<6;k++)sum+=(blocked[i]&(1<<k))==0?sky[i+offsets[k]]:sky[i]*.68f;
                        temp[i]=sum*.125f;
                    }
                    (temp,sky)=(sky,temp);
                }
                for(int i=0;i<length;i++)
                {
                    // Neutral outdoor ambient is 0.5. Keep the signal continuous at eaves.
                    int mask=sides[i];
                    int open=(mask&1)+((mask>>1)&1)+((mask>>4)&1)+((mask>>5)&1);
                    temp[i]=sky[i]==1?.5f:Mathf.Max(.07f+.64f*sky[i],open*.192f);
                }

                // Soften the indirect field across open links only. The sun shadow
                // is the sole hard edge. Never transport light across a wall.
                int rounds=Mathf.Clamp(Mathf.RoundToInt(2.4f/(cell*cell)),2,20);
                for(int pass=0;pass<rounds;pass++)
                {
                    for(int i=0;i<length;i++)
                    {
                        float center=temp[i];
                        float sum=center*2;
                        for(int k=0;k<6;k++)
                            sum+=(blocked[i]&(1<<k))==0?temp[i+offsets[k]]:center;
                        sky[i]=sum*.125f;
                    }
                    (temp,sky)=(sky,temp);
                }
                for(int i=0;i<length;i++)pixels[i].a=(byte)Mathf.RoundToInt(255*temp[i]);
                Array.Clear(temp,0,length);
                var lit=new List<int>();
                foreach(var (position,color,range) in lights)
                {
                    var p=Vector3Int.RoundToInt((position-origin)/cell);
                    if(p.x<0||p.x>=w||p.y<0||p.y>=h||p.z<0||p.z>=d)continue;
                    int seed=p.x+w*(p.y+h*p.z);
                    temp[seed]=1;
                    lit.Add(seed);
                    queue.Enqueue(seed);
                    Spread(temp,cell/Mathf.Clamp(range*2.8f,3,16),lit);
                    foreach(int i in lit)
                    {
                        Color ambient=pixels[i];
                        float a=ambient.a;
                        ambient+=color*(.28f*temp[i]);
                        ambient.a=a;
                        pixels[i]=ambient;
                        temp[i]=0;
                    }
                    lit.Clear();
                }
            }
        }
    }
}
