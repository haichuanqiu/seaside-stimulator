#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // Generate the large static index buffer in Unity's import cache, never in Play.
    [ScriptedImporter(17, "surfgrid")]
    public sealed class SurfSheetImporter : ScriptedImporter
    {
        [System.Serializable]
        sealed class Grid
        {
            public int countX=254, countZ=377;
            public float centerZ=-9, spacingX=.21f, spacingZ=.125f;
        }

        // Single welded surface all the way to the horizon. More samples in the
        // direction that folds. The swell never crosses a separate patch boundary.
        static List<float> Axis(float center, int half,float spacing)
        {
            var values=new List<float>();
            for(int i=-half;i<=half;i++)values.Add(center+spacing*i);
            float d=spacing*half;
            while(d<10000){
                spacing=Min(spacing*1.1f,.63f+d*.012f);
                if(d>130) spacing=.122f*d;
                d+=spacing;values.Insert(0,center-d);values.Add(center+d);
            }
            return values;
        }
        public const string SprayMesh = "Breaker spray";
        internal const int CrownKind = 8;

        // A single, shared index buffer for the whole reef. The shader evaluates
        // ballistic trajectories from birth, including when scrubbing the clock.
        static Mesh SpraySeeds()
        {
            // Only the flying edge sheds free drops. The splash at
            // touchdown is built from continuous sheets below.
            var positions=new List<Vector3>();
            var texcoords=new List<Vector2>();
            var random=new List<Vector4>();
            var indices=new List<int>();
            var rng=new System.Random(8819);
            float Next()=>(float)rng.NextDouble();
            const int dropCount=2600;
            void Quad(Vector3 origin,Vector4 seed)
            {
                int a=positions.Count;
                for(int k=0;k<4;k++)
                {
                    positions.Add(origin);
                    texcoords.Add(new Vector2((k&1)*2-1,(k>>1)*2-1));
                    random.Add(seed);
                }
                indices.Add(a);indices.Add(a+2);indices.Add(a+1);
                indices.Add(a+1);indices.Add(a+2);indices.Add(a+3);
            }
            for(int j=0;j<dropCount;j++)
            {
                var seed=new Vector4(Next(),Next(),Next(),Next());
                float x=120*((j+Next())/dropCount-.5f);
                var origin=new Vector3(x,5,Next());
                if(seed.x<.48f || seed.x>=.81f)Quad(origin,seed);
            }
            // Keep each splash separate so its width, launch time and
            // forward curl are independent of the next strike on the reef.
            void Fan(float station,Vector4 shape,int kind,int columns,int rows)
            {
                for(int j=0;j<=columns;j++)
                for(int k=0;k<=rows;k++)
                {
                    int a=positions.Count;
                    positions.Add(new Vector3(station,kind,k/(float)rows));
                    texcoords.Add(new Vector2(2f*j/columns-1f,0));
                    random.Add(shape);
                    if(k==0||j==0)continue;
                    indices.Add(a-rows-2);indices.Add(a-1);indices.Add(a);
                    indices.Add(a-rows-2);indices.Add(a);indices.Add(a-rows-1);
                }
            }
            var droplets=indices;
            indices=new List<int>();
            // Each box owns a disjoint x interval. Neighbours evaluate
            // the same implicit foam surface at their shared boundary.
            const int halfCount=132;
            const float spacing=.44f;
            // A separate proxy preserves already impacted stations on reset.
            for(int previous=0;previous<=1;previous++)
            for(int j=-halfCount;j<halfCount;j++)
            {
                int first=positions.Count;
                for(int v=0;v<8;v++)
                {
                    positions.Add(new Vector3(j*spacing,CrownKind,((v>>2)&1)*2-1));
                    texcoords.Add(new Vector2((v&1)*2-1,((v>>1)&1)*2-1));
                    random.Add(new Vector4(j,spacing,previous,0));
                }
                foreach(int corner in BoxTriangles)indices.Add(first+corner);
            }
            for(int j=-25;j<=25;j++)
            {
                float station=2.28f*j+.62f*(Next()-.5f);
                var shape=new Vector4(Next(),Next(),Next(),Next());
                Fan(station,shape,10,32,19); // landing wash
            }
            // Jitter three sectors of one crown per strike. Each connected
            // sheet keeps a single launch direction across all of its rows.
            for(int j=-halfCount;j<halfCount;j+=3)
            {
                float x=j*spacing;
                float phase=Next();
                for(int k=0;k<3;k++)
                {
                    float angle=Repeat(phase+(k+.65f*Next())/3f,1f);
                    Fan(x,new Vector4(Next(),Next(),angle,Next()),11+k,24,12);
                }
            }
            indices.AddRange(droplets);
            var mesh=new Mesh{name=SprayMesh,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(positions);
            mesh.SetUVs(0,texcoords);
            mesh.SetUVs(1,random);
            mesh.SetTriangles(indices,0);
            mesh.bounds=new Bounds(new Vector3(0,4,0),new Vector3(144,24,144));
            return mesh;
        }

        // Bit 0 = +X, bit 1 = +Y, bit 2 = +Z. Outward-facing winding.
        static readonly int[] BoxTriangles={
            0,2,1, 1,2,3, 4,5,6, 5,7,6,
            0,4,2, 2,4,6, 1,3,5, 3,7,5,
            0,1,4, 1,5,4, 2,6,3, 3,6,7
        };

        public override void OnImportAsset(AssetImportContext context)
        {
            var grid=JsonUtility.FromJson<Grid>(System.IO.File.ReadAllText(context.assetPath));
            if(grid.spacingX<=0 || grid.spacingZ<=0 || grid.countX<1 || grid.countZ<1 ||
               grid.countX>512 || grid.countZ>512)
                throw new System.ArgumentException("Invalid surf grid resolution.");
            var x=Axis(0,grid.countX,grid.spacingX);
            var z=Axis(grid.centerZ,grid.countZ,grid.spacingZ);
            var v=new Vector3[x.Count*z.Count];var tri=new int[(x.Count-1)*(z.Count-1)*6];int p=0;
            for(int j=0;j<z.Count;j++) for(int i=0;i<x.Count;i++)
            {
                int k=j*x.Count+i; v[k]=new Vector3(x[i],0,z[j]-32);
                if(i==0||j==0)continue;
                int a=k-x.Count-1;
                tri[p++]=a;tri[p++]=k-1;tri[p++]=a+1;
                tri[p++]=a+1;tri[p++]=k-1;tri[p++]=k;
            }
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32,vertices=v,triangles=tri};
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(26000,30,26000));
            mesh.name="Continental shelf";
            context.AddObjectToAsset("ocean",mesh);
            context.AddObjectToAsset("aerosol",SpraySeeds());
            context.SetMainObject(mesh);
        }

    }
}
#endif
