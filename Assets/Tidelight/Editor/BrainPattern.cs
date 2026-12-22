using UnityEngine;
using UnityEditor;
using static UnityEngine.Mathf;

namespace Tidelight.Editor
{
    // Gray-Scott field on a disk around the crown. The disk avoids a
    // longitude seam and pinching at the pole of the visible hemisphere.
    sealed class BrainPattern
    {
        readonly int N;
        readonly float scale;
        float[] v;
        public BrainPattern(int resolution=160)
        {
            N=resolution;scale=N*.206f;v=new float[N*N];
            var a=new float[N*N];var b=new float[N*N];var w=new float[N*N];
            System.Array.Fill(a,1f);
            var rng=new System.Random(142);
            for(int k=0;k<310*N*N/25600;k++)
            {
                int p=rng.Next(5,N-5)+N*rng.Next(5,N-5);
                for(int j=-2;j<=2;j++)
                for(int i=-2;i<=2;i++){v[p+j*N+i]=.28f;a[p+j*N+i]=.48f;}
            }
            // Wrap the simulation so that the fine relief tiles on large heads.
            void Wrap(float[] f)
            {
                for(int j=1;j<N-1;j++)
                {
                    f[j*N]=f[j*N+N-2];f[j*N+N-1]=f[j*N+1];
                    f[j]=f[(N-2)*N+j];f[(N-1)*N+j]=f[N+j];
                }
            }
            for(int t=0;t<1700;t++)
            {
                Wrap(a);Wrap(v);
                for(int j=1;j<N-1;j++)
                for(int i=j*N+1;i<(j+1)*N-1;i++)
                {
                    float x=a[i],y=v[i],transfer=x*y*y;
                    b[i]=x+.16f*(a[i-1]+a[i+1]+a[i-N]+a[i+N]-4*x)-transfer+.037f*(1-x);
                    w[i]=y+.08f*(v[i-1]+v[i+1]+v[i-N]+v[i+N]-4*y)+transfer-.097f*y;
                }
                (a,b)=(b,a);(v,w)=(w,v);
            }
        }
        public void BakeRelief()
        {
            const string path="Assets/Tidelight/Reef/Art/Labyrinth.asset";
            int size=N-2;
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!tex)
            {
                tex=new Texture2D(size,size,TextureFormat.R8,true,true){name="Labyrinth",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
                AssetDatabase.CreateAsset(tex,path);
            }
            var bytes=new byte[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)bytes[i+size*j]=(byte)(255*Clamp01(v[i+1+(j+1)*N]*3.15f));
            tex.SetPixelData(bytes,0);tex.Apply();EditorUtility.SetDirty(tex);
            AssetDatabase.SaveAssetIfDirty(tex);
            tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            foreach(string name in new[]{"Pink","Purple","Yellow","Teal"})
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Tidelight/Reef/Art/"+name+".mat");
                if(!tex||!mat||!mat.HasProperty("_Maze"))throw new System.InvalidOperationException("Missing brain coral relief or material: "+name);
                mat.SetTexture("_Maze",tex);EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                if(mat.GetTexture("_Maze")!=tex)throw new System.InvalidOperationException("Unbound brain coral relief: "+name);
            }
        }
        public float Sample(float angle,float latitude)
        {
            float r=scale*(PI/2-latitude);
            float x=N/2+Cos(angle)*r,z=N/2+Sin(angle)*r;
            int i=(int)x+N*(int)z;
            return Clamp01(3.2f*Lerp(Lerp(v[i],v[i+1],x%1),Lerp(v[i+N],v[i+N+1],x%1),z%1));
        }
    }
}
