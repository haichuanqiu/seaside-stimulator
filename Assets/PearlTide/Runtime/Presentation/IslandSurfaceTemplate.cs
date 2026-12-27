using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // Scene tiles share a single index pattern and root table, including in the editor.
    [ExecuteAlways, DefaultExecutionOrder(-9000), RequireComponent(typeof(MeshFilter))]
    public sealed class IslandSurfaceTemplate : MonoBehaviour
    {
        [SerializeField] TextAsset pattern;
        sealed class Surface
        {
            internal Mesh mesh;
            internal Texture2D roots;
            internal int users;
            internal string slot;
        }
        static readonly Dictionary<TextAsset,Surface> cache=new();
        [System.NonSerialized] Surface current;
        [System.NonSerialized] TextAsset key;

        void OnEnable()
        {
            if(!pattern || current!=null)return;
            key=pattern;
            if(!cache.TryGetValue(key,out current))
                cache.Add(key,current=Create(key));
            current.users++;
            GetComponent<MeshFilter>().sharedMesh=current.mesh;
            if(current.roots)Shader.SetGlobalTexture(current.slot,current.roots);
        }

        void OnDisable()
        {
            if(current==null)return;
            var filter=GetComponent<MeshFilter>();
            if(filter && filter.sharedMesh==current.mesh)filter.sharedMesh=null;
            if(--current.users==0)
            {
                cache.Remove(key);
                Release(current.mesh);
                Release(current.roots);
            }
            current=null;
        }

        static void Release(Object value)
        {
            if(!value)return;
            if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);
        }

        static Surface Create(TextAsset data)
        {
            using var input=new BinaryReader(new MemoryStream(data.bytes,false));
            int kind=input.ReadInt32();
            Vector3 ReadPoint()=>new(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            var bounds=new Bounds(ReadPoint(),ReadPoint()*2);
            int count=input.ReadInt32();
            var result=new Surface();
            Vector3[] points;
            int[] triangles;
            if(kind==0)
            {
                // Preserve the non-linear spacing used for water displacement and caustics.
                int original=count;
                int stride=PearlWebProfile.LowMemory ? 2 : 1;
                count=(original-2+stride)/stride+1;
                float[] Axis()
                {
                    var axis=new float[count];
                    for(int i=0;i<original;i++)
                    {
                        float value=input.ReadSingle();
                        if(i%stride==0)axis[i/stride]=value;
                        if(i==original-1)axis[count-1]=value;
                    }
                    return axis;
                }
                var x=Axis();
                var depth=Axis();
                points=new Vector3[count*count];
                triangles=new int[(count-1)*(count-1)*6];
                int w=0;
                for(int row=0;row<count;row++)
                {
                    float z=depth[row];
                    for(int col=0;col<count;col++)
                    {
                        int a=row*count+col;
                        points[a]=new Vector3(x[col],0,z);
                        if(row==count-1 || col==count-1)continue;
                        triangles[w++]=a;triangles[w++]=a+count;triangles[w++]=a+1;
                        triangles[w++]=a+1;triangles[w++]=a+count;triangles[w++]=a+count+1;
                    }
                }
            }
            else
            {
                int roots=input.ReadInt32();
                result.slot=kind==1?"_PearlIslandRoots":"_PearlTileRoots";
                const int width=256;
                var texels=new Color[width*((2*roots+width-1)/width)];
                for(int i=0;i<roots;i++)
                {
                    var p=ReadPoint();
                    texels[2*i]=new Color(p.x,p.y,p.z,1);
                    texels[2*i+1]=new Color(input.ReadSingle(),input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                }
                result.roots=new Texture2D(width,texels.Length/width,TextureFormat.RGBAFloat,false,true)
                    {name=data.name+" roots",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};
                result.roots.SetPixels(texels);
                result.roots.Apply(false,true);
                // The vertex shader expands each lookup into the original moving ribbon.
                // Keep full ribbons and sample across the entire field, not just its first patch.
                int stride=PearlWebProfile.LowMemory ? 4 : 1;
                int sourceCount=count;
                count=(sourceCount+stride-1)/stride;
                points=new Vector3[count*7];
                triangles=new int[count*15];
                int w=0;
                for(int i=0;i<count;i++)
                {
                    if(stride>1 && i>0) input.BaseStream.Seek((stride-1)*(sizeof(ushort)+3*sizeof(float)),SeekOrigin.Current);
                    int root=input.ReadUInt16();
                    for(int j=0;j<7;j++)
                    {
                        float height=(j==2 || j==4 || j==6)?input.ReadSingle():0;
                        points[i*7+j]=new Vector3(root,height,-65536-kind);
                    }
                    for(int j=0;j<5;j++)
                    {
                        int a=i*7+j;
                        triangles[w++]=a;
                        triangles[w++]=a+2-(j&1);
                        triangles[w++]=a+1+(j&1);
                    }
                }
            }
            var mesh=new Mesh{name=data.name,hideFlags=HideFlags.HideAndDontSave,
                indexFormat=points.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=points;
            mesh.SetIndices(triangles,MeshTopology.Triangles,0,false);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            result.mesh=mesh;
            return result;
        }
    }
}
