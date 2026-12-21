using System.Collections.Generic;
using System.IO;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace CoralBayNext.Editor
{
    // Editor-only, one shared vertex-coloured mesh per species. No per-plant scripts.
    public static class TropicalGarden
    {
        const string Root = "Assets/CoralBayNext/";
        const string Folder = Root + "Runtime/SpecialItems/TropicalGarden/";
        static readonly string[] Ids = { "rain-tree", "frangipani", "sea-grape", "croton", "hibiscus", "heliconia" };

        // Draw whole sprigs into a shared cutout atlas at bake time. Each tile has a
        // transparent gutter and its own vein, fold and tip colours.
        static Texture2D Sprigs()
        {
            const int size=256;
            var pixels=new Color32[size*size*16];
            int tile=0;
            void Leaf(Vector2 a, Vector2 b, float width, int rgb, float curl=0, float round=.68f)
            {
                Vector2 d=b-a;
                float length=d.magnitude;
                Vector2 side=new(-d.y/length,d.x/length);
                float pad=width+Abs(curl);
                Color color=Tint(rgb);
                int x0=Max(3,FloorToInt((Min(a.x,b.x)-pad)*size)), x1=Min(size-3,CeilToInt((Max(a.x,b.x)+pad)*size));
                int y0=Max(3,FloorToInt((Min(a.y,b.y)-pad)*size)), y1=Min(size-3,CeilToInt((Max(a.y,b.y)+pad)*size));
                for(int y=y0;y<y1;y++)
                for(int x=x0;x<x1;x++)
                {
                    var p=new Vector2(x+.5f,y+.5f)/size-a;
                    float t=Vector2.Dot(p,d)/(length*length);
                    if(t<=0 || t>=1) continue;
                    float sin=Sin(PI*t);
                    float s=(Vector2.Dot(p,side)-curl*sin)/(width*Pow(sin,round));
                    if(Abs(s)>1) continue;
                    float vein=1-SmoothStep(0,1,Abs(s)*13);
                    float shade=tile==4 || tile==5 || tile==6
                        ? .76f+.26f*t+.055f*s+.085f*vein
                        : .91f+.085f*t+.024f*s+.035f*vein;
                    var c=color*shade;
                    c.a=1;
                    pixels[(tile/4*size+y)*size*4+tile%4*size+x]=c;
                }
            }
            var root=new Vector2(.5f,.04f);
            for(tile=0;tile<4;tile++)
            {
                if(tile==1) continue; // Reserved for tree foliage below.
                int pairs=3;
                Leaf(root,new Vector2(.5f,.83f),.014f,0xc5c996);
                for(int k=0;k<pairs;k++)
                for(int j=-1;j<=1;j+=2)
                {
                    float t=(float)k/pairs;
                    var p=root+new Vector2(0,.06f+t*.56f+j*.02f);
                    var q=p+new Vector2(j*(.44f-.15f*t),.2f+.14f*t+.043f*j);
                    int color=tile==2 ? (k==0?0x579441:j==1?0xf99534:0xc73b28) : 0xffffff;
                    Leaf(p,q,tile==3?.086f:.124f,color,j*.045f,tile==0?.43f:.73f);
                }
                Leaf(new(.5f,.54f),new(.55f,.96f),.113f,tile==2?0xffaf42:0xffffff,.034f);
            }
            tile=4;
            {
                Vector2 center=Vector2.one*.5f;
                for(int i=0;i<5;i++)
                {
                    var d=new Vector2(Cos(i*PI*.4f),Sin(i*PI*.4f));
                    Leaf(center-d*.045f,center+d*.46f,.186f,0xff5341,.088f,.42f);
                    Leaf(center,center+d*.23f,.063f,0xb91c37,.033f);
                }
            }
            // A single plumeria petal. Its mesh widens from the throat, so only
            // the rounded shoulders and the asymmetric tip need cutting out.
            tile=5;
            for(int y=3;y<size-3;y++)
            for(int x=3;x<size-3;x++)
            {
                float t=(y+.5f)/size, s=2*(x+.5f)/size-1;
                float u=s+.09f*t*t;
                float cap=Max(0,(t-.66f)/.32f);
                float width=.95f*Pow(Clamp01(1-cap*cap),.58f);
                if(Abs(u)>=width) continue;
                float edge=Abs(u)/width;
                float fade=t+.34f*edge*edge+.065f*s;
                float gold=1-SmoothStep(0,1,InverseLerp(.3f,.86f,fade));
                var yellow=Color.Lerp(Tint(0xe89209),Tint(0xffdf0c),SmoothStep(0,1,t*3));
                var pigment=Color.Lerp(Tint(0xfffef6),yellow,gold);
                pigment=Color.Lerp(pigment,Color.white,SmoothStep(0,1,InverseLerp(.76f,1,edge))*t);
                pixels[(size+y)*size*4+size+x]=pigment;
            }
            tile=6;
            Leaf(root,new(.5f,.92f),.029f,0xf59a20);
            for(int j=0;j<7;j++)
            {
                float y=.04f+j*.105f;
                Leaf(new(.5f,y),new(.5f+(j%2==0?1:-1)*(.44f-.046f*j),y+.31f),
                    .088f,j<4?0xff4917:0xffad19,(j%2==0?1:-1)*.076f);
            }
            tile=7;
            Leaf(root,new(.28f,.89f),.128f,0xb4d987,.071f);
            Leaf(root,new(.82f,.76f),.126f,0xd2e998,-.041f);
            Leaf(root,new(.5f,.97f),.15f,0xffffff,.033f);
            // Each map carries an entire branching spray. Leave sky between leaf
            // pairs, as several maps overlap in projection even on a single twig.
            void Cluster(int index)
            {
                tile=index;
                var rng=new System.Random(371+index);
                float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
                var leader=new Vector2(.5f,.85f);
                Leaf(root,leader,.008f,0x9d9562);
                int count=8;
                for(int i=0;i<count;i++)
                {
                    float t=(i+Range(.12f,.82f))/count;
                    int sign=(i%2==0?1:-1)*(index%2==0?1:-1);
                    var start=root+Vector2.up*(.045f+.59f*t);
                    var axis=new Vector2(sign*Range(.27f,.36f)*(1-.51f*t*t),Range(.13f,.24f));
                    var side=new Vector2(-axis.y,axis.x).normalized;
                    Leaf(start,start+axis,.005f,0xb8b67d);
                    int pairs=3;
                    for(int k=0;k<pairs;k++)
                    for(int j=-1;j<=1;j+=2)
                    {
                        var p=start+axis*((k+Range(.32f,.94f))/pairs*.88f);
                        var q=p+axis*Range(.14f,.32f)+side*(j*Range(.072f,.124f));
                        Leaf(p,q,Range(.023f,.035f),rng.Next(3)==0?0xe1edcb:0xffffff,
                             j*Range(.002f,.016f),.46f);
                    }
                    Leaf(start+axis*.84f,start+axis*1.23f,.036f,0xffffff);
                }
                Leaf(leader-Vector2.up*.07f,leader+Vector2.up*.12f,.044f,0xffffff);
            }
            Cluster(1);
            for(int index=8;index<12;index++) Cluster(index);
            // Paired, paddle-shaped leaves emerge from the same terminal bud.
            for(tile=12;tile<16;tile++)
            {
                float shift=(tile-13.5f)*.045f;
                for(int s=-1;s<=1;s+=2)
                {
                    var tip=new Vector2(.5f+s*.26f+shift,.88f+s*shift);
                    var petiole=Vector2.Lerp(root,tip,.085f);
                    Leaf(root,petiole,.012f,0xb1bf72);
                    Leaf(petiole,tip,.167f,s==1?0xffffff:0xddebbf,-s*.021f,.6f);
                }
            }
            var texture=new Texture2D(size*4,size*4,TextureFormat.RGBA32,false);
            texture.SetPixels32(pixels);
            string path=Folder+"GardenSprigs.png";
            File.WriteAllBytes(path,texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled=true;
            importer.mipMapsPreserveCoverage=true;
            importer.alphaTestReferenceValue=.4f;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Linear packed masks, periodic on both axes. Keep noise out of the fragment loop.
        static Texture2D BarkMasks()
        {
            const int size=256;
            var pixels=new Color32[size*size];
            float Hash(int x,int y)
            {
                uint h=unchecked((uint)x*73856093u^(uint)y*19349663u);
                h=unchecked((h^(h>>16))*0x7feb352du);
                return ((h^(h>>15))&65535)/65535f;
            }
            float Noise(float u,float v,int w,int h)
            {
                float x=Repeat(u,1)*w,y=Repeat(v,1)*h;
                int i=FloorToInt(x),j=FloorToInt(y);
                float dx=SmoothStep(0,1,x-i),dy=SmoothStep(0,1,y-j);
                int r=(i+1)%w,b=(j+1)%h;
                return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(r,j),dx),Mathf.Lerp(Hash(i,b),Hash(r,b),dx),dy);
            }
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;
                // Two broad paint tones. No pore noise or simulated bevel highlights.
                float warp=Noise(u,v,5,4)-.5f;
                float s=u+.072f*warp;
                float wash=Noise(s,v,5,3);
                float patches=SmoothStep(0,1,InverseLerp(.50f,.57f,wash));
                // Rain tree: long, broken plates with a few tapered dark splits.
                float plate=Noise(s,v,12,4);
                float split=SmoothStep(0,1,InverseLerp(.69f,.76f,Noise(s,v,18,3)));
                float ridges=.46f+.22f*SmoothStep(0,1,InverseLerp(.54f,.61f,plate))-.34f*split;
                // Plumeria: a few flat brush marks following spiral leaf scars.
                float row=v*9;
                int j=FloorToInt(row);
                float col=u*3+Hash(j,31);
                int i=FloorToInt(col);
                float dx=(col-i-.5f)*(2.8f+Hash(i,j));
                float dy=row-j-.28f-.38f*Hash(i,j)+.12f*dx*dx;
                float scar=SmoothStep(0,1,(1-dx*dx-Abs(dy)*15)*2);
                float mark=Hash(i+3,j+9);
                float smoothBark=.5f+scar*(mark<.37f?0:mark<.8f?-.28f:.19f);
                pixels[y*size+x]=new Color(ridges,smoothBark,patches,1);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGB24,false,true);
            tex.SetPixels32(pixels);
            string path=Folder+"BarkMasks.png";
            File.WriteAllBytes(path,tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.mipmapEnabled=true;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Color Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        sealed class Shape
        {
            readonly List<Vector3> vertices=new(), normals=new(), uvs=new();
            // TEXCOORD2 stores a card bend vector, or a scaled petal axis with w=1.
            readonly List<Vector4> forms=new();
            readonly List<Vector3> brushSites=new();
            void BindBrushSite(Vector3 site)
            {
                while(brushSites.Count<vertices.Count) brushSites.Add(site);
            }
            readonly List<Color32> colors=new();
            readonly List<int> indices=new();
            readonly System.Random random;
            public Shape(int seed) => random=new System.Random(seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            static Vector3 Ring(float angle)=>new(Cos(angle),0,Sin(angle));

            void Vertex(Vector3 p,Vector3 n,Color c,int tile=-1,float x=0,float y=0,Vector4 form=default)
            {
                vertices.Add(p);
                forms.Add(form);
                normals.Add(n.normalized);
                c.a=.45f;
                colors.Add(c.linear);
                uvs.Add(new Vector3((tile%4+x)*.25f,(tile/4+y)*.25f,tile<0?0:1+tile/4));
            }

            void Quad(int a,int b,int c,int d)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(a); indices.Add(c); indices.Add(d);
            }

            void Branch(Vector3 a,Vector3 b,float r,float s,int bark)
            {
                var axis=(b-a).normalized;
                var side=Cross(axis,forward).normalized;
                var front=Cross(axis,side);
                int first=vertices.Count;
                for(int j=0;j<10;j++)
                {
                    float t=j*.2f*PI;
                    var n=side*Cos(t)+front*Sin(t);
                    Vertex(a+n*r,n,Tint(bark)*.9f);
                    Vertex(b+n*s,n,Tint(bark));
                    int i=first+2*j,k=first+2*((j+1)%10);
                    Quad(i,k,k+1,i+1);
                }
            }

            // The gradient of an ellipsoid gives a radial normal that also works for
            // flat umbrella crowns. All leaves at the same position share this field.
            readonly List<(Vector3 center,Vector3 radii)> lobes=new();
            readonly List<int> foliage=new();
            Vector3 crownCenter,crownRadii;
            void ShadeCanopy()
            {
                foreach(int i in foliage)
                {
                    var p=vertices[i];
                    var delta=p-crownCenter;
                    Vector3 Gradient(Vector3 v,Vector3 r) =>
                        new(v.x/(r.x*r.x),v.y/(r.y*r.y),v.z/(r.z*r.z));
                    var whole=Gradient(delta,crownRadii).normalized;
                    var local=zero;
                    float cover=0;
                    foreach(var lobe in lobes)
                    {
                        var offset=p-lobe.center;
                        var gradient=Gradient(offset,lobe.radii);
                        // Blend overlapping lobes instead of changing normals at their seams.
                        local+=gradient*Exp(-1.7f*Dot(offset,gradient));
                        // Approximate the depth of foliage above this vertex in lobe units.
                        float horizontal=offset.x*gradient.x+offset.z*gradient.z;
                        cover+=Exp(-1.65f*horizontal)*Clamp01(.5f-.5f*offset.y/lobe.radii.y);
                    }
                    float localWeight=lobes.Count>10?.56f:.34f;
                    var radial=Vector3.Lerp(whole,local.normalized,localWeight);
                    normals[i]=(radial+up*.22f).normalized;
                    var pigment=colors[i];
                    pigment.a=(byte)RoundToInt(255*Exp(-1.15f*cover));
                    colors[i]=pigment;
                }
            }

            void Spray(Vector3 p,Vector3 axis,Vector3 side,Vector3 n,Color tint,int tile,float bend=.13f,Vector3? spineArc=null)
            {
                int start=vertices.Count;
                var arc=spineArc??Cross(side,axis).normalized*bend*axis.magnitude;
                int segments=tile>=12?5:2;
                for(int j=0;j<=segments;j++)
                {
                    float t=(float)j/segments;
                    var mid=p+axis*t;
                    for(int k=0;k<2;k++)
                    {
                        var edge=side*(k-.5f);
                        bool leaf=tile<4 || tile>=7;
                        if(leaf) foliage.Add(vertices.Count);
                        Vertex(mid+edge,n,leaf?tint:tint*(.72f+.34f*t),tile,k,t,arc);
                    }
                    if(j==0) continue;
                    int a=start+2*(j-1);
                    Quad(a,a+1,a+3,a+2);
                }
            }
            void HibiscusBloom(Vector3 site,Vector3 n,float size)
            {
                var p=site+n*.09f;
                var x=Cross(n,forward).normalized;
                var y=Cross(x,n).normalized;
                var axis=(x*R(-.7f,.7f)+y).normalized;
                const float bend=.06f;
                Spray(p-axis*size*.5f,axis*size,Cross(n,axis)*size,n,Color.white,4,bend);

                // Match the petal card's displaced midpoint at t = 0.5.
                var throat=p-n*(bend*size);
                var tip=throat+(n*.31f+up*.055f)*size;
                Branch(site,throat,.005f,size*.042f,0x568338);
                Branch(throat-n*.004f,tip,size*.023f,size*.014f,0xffab37);
                for(int i=0;i<5;i++)
                {
                    float angle=i*2*PI/5;
                    var radial=x*Cos(angle)+y*Sin(angle);
                    var center=tip+size*(radial*.024f-n*(i%2)*.032f);
                    int first=vertices.Count;
                    var gold=Tint(i%2==0?0xffdf54:0xffbe29);
                    Vertex(center-n*(size*.037f),-n,gold);
                    Vertex(center+n*(size*.037f),n,gold);
                    for(int j=0;j<4;j++)
                    {
                        var side=Quaternion.AngleAxis(90*j,n)*radial;
                        Vertex(center+side*(size*.025f),side,gold);
                        int a=first+2+j,b=first+2+(j+1)%4;
                        Quad(first,b,first+1,a);
                    }
                }
                BindBrushSite(site);
            }

            readonly List<(Vector3 direction,Vector3 point)> bloomSites=new();
            Vector3 BloomSite(Vector3 face)
            {
                float best=float.NegativeInfinity;
                Vector3 point=zero;
                foreach(var site in bloomSites)
                {
                    float score=Dot(site.direction,face);
                    if(score<=best) continue;
                    best=score;
                    point=site.point;
                }
                return point;
            }

            void Crown(Vector3 center,float r,float h,int tile,int count,int low,int high)
            {
                var scale=new Vector3(r,h,r);
                lobes.Add((center,scale));
                bloomSites.Clear();
                float start=R(0,6);
                for(int i=0;i<count;i++)
                {
                    float z=(i+.5f)*2/count-1;
                    var n=Ring(start+i*2.4f)*Sqrt(1-z*z)+up*z;
                    var tangent=Cross(n,up).normalized;
                    // Lay the sprig across the surface, lifting its tip just past the shell.
                    var side=Quaternion.AngleAxis(R(-24,24),n)*tangent;
                    var meridian=Cross(n,side);
                    var mid=center+Scale(n,scale)*R(.81f,1.09f);
                    var axis=Scale(meridian*R(.8f,1.06f)+n*.36f,scale);
                    var width=Scale(side,scale)*R(.83f,1.04f);
                    int first=vertices.Count;
                    Spray(mid-axis*.5f,axis,width,n,Color.white,tile,.075f);
                    BindBrushSite(mid+(Vector3)forms[first]);
                    bloomSites.Add((n,brushSites[first]));
                    for(int v=first;v<vertices.Count;v++)
                    {
                        var position=vertices[v];
                        float level=(position.y-crownCenter.y)/crownRadii.y;
                        float local=(position.y-center.y)/h;
                        colors[v]=(Color.Lerp(Tint(low),Tint(high),Clamp01(.51f+.37f*level+.1f*local))*.93f).linear;
                    }
                }
            }

            // Continuous tapered rings follow a bent limb. Forks start on the
            // parent centreline, so the collars stay embedded when viewed from below.
            void Limb(Vector3[] path,float start,float end,int bark,int sides)
            {
                var side=Cross((path[1]-path[0]).normalized,forward);
                if(side.sqrMagnitude<.01f) side=right;
                int first=vertices.Count;
                bool woody=bark==PlumeriaBark || bark==RainBark;
                int stride=sides+(woody?1:0);
                float distance=0;
                float phase=Repeat(path[0].y*.73f+path[0].x*.42f,1);
                // Static silhouette changes belong in the bake. Keep fork anchors
                // fixed and avoid consuming the foliage random sequence.
                float seed=Dot(path[path.Length-1],new Vector3(7,13,19));
                bool trunk=woody && start>.15f;
                float relief=woody?SmoothStep(0,1,start/.07f):0;
                for(int j=0;j<path.Length;j++)
                {
                    var axis=(path[Min(j+1,path.Length-1)]-path[Max(0,j-1)]).normalized;
                    side=ProjectOnPlane(side,axis).normalized;
                    var front=Cross(axis,side);
                    float t=(float)j/(path.Length-1);
                    float radius=Mathf.Lerp(start,end,t);
                    if(j>0) distance+=Distance(path[j-1],path[j]);
                    float baseFlare=trunk?Clamp01(1-path[j].y/.39f):0;
                    float collar=trunk?SmoothStep(0,1,(t-.66f)/.21f):0;
                    // Hide the open end inside the Y fork instead of exposing a flat rim.
                    if(trunk && bark==PlumeriaBark && j==path.Length-1) radius*=.75f;
                    float swelling=relief*(.075f*Sin(seed+j*2.63f)+.22f*baseFlare+.21f*collar);
                    float twist=seed+distance*2.7f;
                    for(int k=0;k<stride;k++)
                    {
                        float angle=2*PI*(k%sides)/sides;
                        var n=side*Cos(angle)+front*Sin(angle);
                        float oval=Cos(2*angle+twist);
                        float lobe=Sin(3*angle-.6f*twist);
                        float ridge=Max(0,lobe)*baseFlare;
                        float profile=1+swelling+relief*(.092f*oval+.064f*lobe+.23f*ridge);
                        // Keep smooth shading while letting light catch the asymmetric shoulders.
                        float slope=-.184f*Sin(2*angle+twist)+.192f*Cos(3*angle-.6f*twist);
                        var normal=n-Cross(axis,n)*(.55f*relief*slope);
                        Vertex(path[j]+n*radius*profile,normal,
                            Tint(bark)*(.98f+.036f*lobe-.06f*t-.12f*baseFlare));
                        // Duplicate only the UV seam. Negative z distinguishes timber
                        // from stems (0) and atlas cutouts (positive).
                        if(woody) uvs[vertices.Count-1]=new Vector3(phase+(float)k/sides,
                            phase+distance/(1.16f+start*3),bark==PlumeriaBark?-1:-2);
                        if(j==0 || k>=sides) continue;
                        int a=first+(j-1)*stride+k,b=first+(j-1)*stride+(k+1)%stride;
                        Quad(a,b,b+stride,a+stride);
                    }
                }
            }

            // The texture carries the fine ramification. Only the supporting twigs
            // are geometry. Every spray begins on a terminal instead of a canopy shell.
            void Shoot(Vector3 fork, Vector3 outwards, float size, int bark)
            {
                var center=fork+up*size*.42f+outwards*size*.13f;
                lobes.Add((center,new Vector3(1,.85f,1)*size));
                float phase=R(0,6);
                for(int i=0;i<5;i++)
                {
                    var dir=Ring(phase+i*2.4f);
                    var tip=fork+size*(dir*(i==4?.09f:R(.27f,.5f))+outwards*.1f+
                        up*(i==4?.62f:R(.12f,.45f)));
                    var joint=Vector3.Lerp(fork,tip,.51f)-up*(.052f*size);
                    Limb(new[]{fork,joint,tip},size*.026f,size*.008f,bark,4);
                    // Two forked sprays per terminal. Both planes of a cross share
                    // the same curved midrib, including the deformation in wind.
                    for(int k=0;k<2;k++)
                    {
                        var ray=Ring(phase+i*2.4f+(k==0?-1:1)*R(.72f,1.31f));
                        var aim=(ray+dir*.42f+outwards*.25f+up*(R(-.32f,.47f)+(i==4?.33f:0))).normalized;
                        var side=Quaternion.AngleAxis(R(-43,43),aim)*Cross(aim,up).normalized;
                        var root=Vector3.Lerp(joint,tip,k==0?.63f:1);
                        var axis=aim*size*R(.87f,1.18f);
                        float width=size*R(.99f,1.24f);
                        int first=vertices.Count;
                        var arc=up*(.105f*axis.magnitude);
                        int map=random.Next(4);
                        for(int plane=0;plane<2;plane++)
                        {
                            int tile=8+(map+plane)%4;
                            if(plane==1 && i==4) tile=1;
                            Spray(root,axis,side*width,aim,Color.white,tile,spineArc:arc);
                            if(plane==0) side=Quaternion.AngleAxis(R(76,104),aim)*side;
                        }
                        for(int v=first;v<vertices.Count;v++)
                        {
                            var pos=vertices[v];
                            float level=(pos.y-crownCenter.y)/crownRadii.y;
                            float local=(pos.y-center.y)/size;
                            colors[v]=Color.Lerp(Tint(0x345b2c),Tint(0xa3c151),
                                Clamp01(.53f+.31f*level+.18f*local)).linear;
                        }
                    }
                }
            }

            public void RainTree()
            {
                int bark=RainBark;
                float h=2.32f,w=.185f;
                crownCenter=up*h*1.78f;
                crownRadii=new Vector3(1.48f,.79f,1.48f)*h;
                var spine=new[]{down*.14f,up*h*.22f+left*w*.24f,up*h*.65f+right*w*.42f,
                    up*h*.86f+right*w*.6f,up*h*1.04f+forward*w*.47f,
                    up*h*1.22f+left*w*.65f,up*h*1.45f+left*w*1.18f+forward*w*.7f};
                Limb(new[]{spine[0],up*.18f+right*.019f,spine[1],
                    up*.92f+left*.047f+forward*.036f,spine[2],spine[3],spine[4],spine[5],spine[6]},
                    w*1.39f,w*.34f,bark,9);
                for(int i=0;i<5;i++)
                    Limb(new[]{spine[1],Ring(i*1.257f)*w*.91f+up*.15f,
                        Ring(i*1.257f)*w*R(1.8f,2.7f)-up*.09f},w*.61f,w*.24f,bark,6);

                // Lower scaffolds spread sideways, higher ones compete for the open sky.
                for(int i=0;i<7;i++)
                {
                    float t=i/6f;
                    var d=Ring(i*2.4f+.28f+R(-.17f,.17f));
                    var side=Cross(up,d);
                    var basePoint=Vector3.Lerp(spine[3+i/2],spine[Min(6,4+i/2)],(i%2)*.54f);
                    float reach=.78f*(1-.67f*t*t);
                    var end=up*h*(1.39f+.53f*t+R(-.06f,.06f))+d*h*reach;
                    var bend=Vector3.Lerp(basePoint,end,.36f)+side*h*R(-.12f,.12f);
                    var elbow=Vector3.Lerp(bend,end,.54f)-up*h*.057f;
                    float girth=w*Mathf.Lerp(.58f,.32f,t);
                    Limb(new[]{basePoint,bend,elbow,end},girth,girth*.32f,bark,7);
                    for(int j=0;j<3;j++)
                    {
                        var origin=j==0?elbow:end;
                        var dir=Quaternion.AngleAxis((j-1)*64+R(-18,18),up)*d;
                        var fork=origin+h*(dir*R(.23f,.41f)+up*R(.12f,.28f));
                        var knee=Vector3.Lerp(origin,fork,.56f)+h*(side*R(-.07f,.07f)-up*.034f);
                        Limb(new[]{origin,knee,fork},girth*(j==0?.43f:.31f),w*.083f,bark,5);
                        Shoot(fork,dir,h*R(.36f,.475f),bark);
                    }
                }
                // A central leader fills the gap above the trunk. Stagger the
                // laterals so there is still space for daylight below the crown.
                var apex=spine[6]+h*(up*.64f+right*.17f);
                var crook=Vector3.Lerp(spine[6],apex,.55f)+forward*h*.09f;
                Limb(new[]{spine[6],crook,apex},w*.33f,w*.105f,bark,6);
                for(int i=0;i<3;i++)
                {
                    var dir=Ring(2.1f*i+.5f);
                    var source=i==0?crook:apex;
                    var end=source+h*(dir*.24f+up*.15f);
                    Limb(new[]{source,end},w*.13f,w*.062f,bark,5);
                    Shoot(end,dir,h*.43f,bark);
                }
            }

            const int RainBark=0x89613f;
            const int PlumeriaBark=0xb39776;

            // Five rolled petals around a common throat. One edge lifts above
            // its neighbour, the opposite edge tucks underneath.
            void PlumeriaFlower(Vector3 basePoint,Vector3 face,float diameter)
            {
                var x=Cross(face,forward).normalized;
                var y=Cross(face,x);
                float phase=R(0,2*PI);
                float radius=diameter*.5f;
                for(int i=0;i<5;i++)
                {
                    float angle=phase+i*2*PI/5;
                    var radial=x*Cos(angle)+y*Sin(angle);
                    var lateral=Cross(face,radial);
                    int first=vertices.Count;
                    for(int j=0;j<=4;j++)
                    {
                        float t=j*.25f;
                        for(int k=0;k<3;k++)
                        {
                            var p=radial*t+lateral*((k-1)*.46f);
                            Vector4 form=radial*radius;
                            form.w=1;
                            Vertex(basePoint+p*radius,face,Color.white,5,k*.5f,t,form);
                            if(j==0 || k==0) continue;
                            int a=first+3*(j-1)+k-1;
                            Quad(a,a+3,a+4,a+1);
                        }
                    }
                }
            }
            void Rosette(Vector3 tip,Vector3 outward,bool flowering)
            {
                float scale=R(.88f,1.14f);
                lobes.Add((tip+up*.1f,new Vector3(.48f,.24f,.48f)*scale));
                float phase=R(0,6);
                // Older leaves arch down around the outside, new leaves stand up.
                for(int i=0;i<6;i++)
                {
                    var d=Ring(phase+i*2.4f);
                    float rise=i<4?R(-.39f,.05f):R(.55f,1.17f);
                    var axis=(d+up*rise+outward*.19f).normalized*(scale*R(.45f,.61f));
                    var side=Quaternion.AngleAxis(R(-21,21),axis.normalized)*Cross(d,up);
                    var tint=Color.Lerp(Tint(0x267043),Tint(0xa9cf49),i*.15f+R(0,.18f));
                    Spray(tip,axis,side*(scale*.39f),up,tint,12+random.Next(4),.17f);
                }
                if(!flowering) return;
                var stalk=tip+scale*(up*.265f+outward*.16f);
                Limb(new[]{tip,stalk},.016f,.009f,0x8e9d48,5);
                for(int i=0;i<4;i++)
                {
                    var dir=Ring(phase+i*2.0944f);
                    var offset=i==3?up*.1f:dir*.133f;
                    var face=(offset*9+outward*.43f+up*.36f).normalized;
                    Limb(new[]{stalk,stalk+offset*scale},.009f,.006f,0x91a347,4);
                    PlumeriaFlower(stalk+offset*scale,face,scale*R(.24f,.29f));
                }
            }

            public void Frangipani()
            {
                crownCenter=up*2.94f;
                crownRadii=new Vector3(1.83f,1.05f,1.83f);
                var crotch=new Vector3(.04f,1.04f,.02f);
                Limb(new[]{down*.12f,up*.1f+right*.014f,up*.34f+back*.021f,
                    new Vector3(-.08f,.62f,.04f),up*.83f+left*.027f+forward*.046f,
                    crotch-up*.019f,crotch+up*.065f},
                    .165f,.086f,PlumeriaBark,8);
                // Stout Y forks with bare elbows and only terminal leaf rosettes.
                for(int i=0;i<3;i++)
                {
                    var d=Ring(.28f+i*2.1f);
                    var side=Cross(up,d);
                    var fork=crotch+d*(i==1?.36f:.66f)+up*(.69f+i*.16f);
                    var knee=crotch+d*.37f+up*.32f+side*.09f;
                    Limb(new[]{crotch-(knee-crotch).normalized*.035f,knee,fork},.084f,.057f,PlumeriaBark,8);
                    for(int j=-1;j<=1;j++)
                    {
                        var dir=Quaternion.AngleAxis(j*56+R(-10,10),up)*d;
                        var end=fork+dir*(j==0?.16f:.62f)+up*(j==0?1.12f:R(.46f,.86f));
                        var elbow=Vector3.Lerp(fork,end,.48f)+dir*.12f+side*R(-.14f,.14f);
                        Limb(new[]{fork-(elbow-fork).normalized*.032f,elbow,end},.043f,.028f,PlumeriaBark,7);
                        for(int k=-1;k<=1;k+=2)
                        {
                            var reach=Quaternion.AngleAxis(k*68,up)*dir;
                            var tip=end+reach*R(.27f,.43f)+up*R(.24f,.54f);
                            var bend=Vector3.Lerp(end,tip,.46f)+reach*.09f;
                            Limb(new[]{end-(bend-end).normalized*.018f,bend,tip},.025f,.016f,PlumeriaBark,6);
                            Rosette(tip,dir,k==1 || i==j);
                        }
                    }
                }
            }
            public void Shrub(bool blooms)
            {
                float r=blooms?.35f:.46f;
                crownCenter=up*r*.56f;
                crownRadii=new Vector3(2.1f,1.35f,2.1f)*r;
                for(int i=0;i<7;i++)
                {
                    var d=Ring(i*PI/3);
                    var c=i==6?up*r*1.08f:d*r*R(.83f,1.12f)+up*r*R(.39f,.75f);
                    Crown(c,r,r*.78f,blooms?3:0,43,blooms?0x175336:0x246435,blooms?0x89b933:0x9ec647);
                    if(!blooms) continue;
                    for(int j=-1;j<=1;j++)
                    {
                        var face=Ring(i*PI/3+j*.83f);
                        var outward=(face+up*R(.5f,.86f)).normalized;
                        var site=BloomSite(outward);
                        HibiscusBloom(site,outward,R(.17f,.237f));
                    }
                }
            }

            public void Border(bool spikes)
            {
                crownCenter=up*(spikes?.38f:.23f);
                crownRadii=new Vector3(1,spikes?1.2f:.69f,1);
                for(int i=0;i<6;i++)
                {
                    var p=Ring(i*2.4f)*(i==5?0:.31f);
                    lobes.Add((p+crownCenter,crownRadii*.67f));
                    for(int j=0;j<14;j++)
                    {
                        var d=Ring(j*2.4f+i);
                        float t=j/14f;
                        var aim=d*(.79f-t*.64f)+up*(.18f+t*R(.9f,1.37f));
                        var side=Quaternion.AngleAxis(R(-14,14),aim)*Cross(d,up);
                        var c=Color.Lerp(Tint(0x27603a),Tint(0x94b93d),t);
                        bool red=!spikes && j>=7 && i%3!=1;
                        Spray(p+down*.055f,aim*(spikes?1:.69f),side*(spikes?.45f:.54f),d+up*.93f,
                            red?Color.white*.84f:c,red?2:spikes?7:0,.115f);
                        BindBrushSite(p+aim*(spikes?.55f:.38f));
                    }
                    if(!spikes) continue;
                    var top=p+up*R(1.06f,1.51f);
                    Branch(p,top,.015f,.011f,0x73993d);
                    Spray(top-up*.04f,up*.55f,Ring(i)*.41f,up,Color.white,6);
                    Spray(top-up*.04f,up*.53f,Ring(i+1.57f)*.37f,up,Color.white,6);
                    BindBrushSite(top);
                }
            }

            public void YoungTree(bool plumeria,bool sprout)
            {
                float height=sprout?.20f:plumeria?.92f:1.26f;
                float girth=sprout?.015f:plumeria?.059f:.037f;
                int bark=sprout?0x91ab46:plumeria?PlumeriaBark:RainBark;
                var bend=(up*.51f+right*.064f)*height;
                var tip=(up+right*.015f+forward*.058f)*height;
                Limb(new[]{down*.035f,bend,tip},girth,girth*.48f,bark,7);
                crownCenter=up*height;
                crownRadii=one*(sprout?.24f:.62f);
                int forks=sprout?1:plumeria?3:5;
                for(int i=0;i<forks;i++)
                {
                    var outward=Ring(i*2.4f+.47f);
                    var end=tip;
                    if(i>0)
                    {
                        var fork=Vector3.Lerp(bend,tip,(i-1f)/forks);
                        var joint=fork+outward*.19f+up*.12f;
                        end=joint+outward*R(.09f,.22f)+up*R(.13f,.29f);
                        Limb(new[]{fork,joint,end},girth*.61f,girth*.28f,bark,6);
                    }
                    float size=sprout?.225f:plumeria?.43f:.49f;
                    lobes.Add((end+up*size*.22f,one*size*.69f));
                    int sprays=sprout?4:plumeria?6:8;
                    for(int j=0;j<sprays;j++)
                    {
                        var d=Ring(j*2.4f+i);
                        float t=(float)j/sprays;
                        var aim=(d*(1-t*.67f)+up*(.12f+t*.88f))*size*R(.83f,1.14f);
                        var side=Quaternion.AngleAxis(R(-24,24),aim)*Cross(d,up);
                        var pigment=Color.Lerp(Tint(plumeria?0x28754b:0x377837),Tint(0xb5d94a),t);
                        // Root of a sprig sits above the transparent atlas gutter.
                        var arc=up*(aim.magnitude*.15f);
                        Branch(end,end+aim*.14f+arc*.48f,.005f,.002f,0x75943c);
                        Spray(end-aim*.04f,aim,side*size*(plumeria?.49f:.87f),up,pigment,
                            (plumeria?12:8)+random.Next(4),spineArc:arc);
                    }
                }
            }

            public void Seedling(string species)
            {
                bool shrub=species=="sea-grape" || species=="hibiscus";
                bool tall=species=="heliconia";
                float size=tall?.62f:shrub?.29f:.36f;
                crownCenter=up*size*.55f;
                crownRadii=one*size;
                lobes.Add((crownCenter,crownRadii));
                int count=shrub?3:1;
                for(int i=0;i<count;i++)
                {
                    var p=zero;
                    if(shrub)
                    {
                        p=i==0?up*.27f:Ring(i*2.4f)*.14f+up*.15f;
                        Branch(down*.025f,p,.012f,.005f,0x779140);
                        BindBrushSite(p);
                    }
                    int sprays=shrub?5:8;
                    for(int j=0;j<sprays;j++)
                    {
                        var d=Ring(j*2.4f+i+.25f);
                        float t=(float)j/sprays;
                        var aim=(d*(.94f-.71f*t)+up*(.18f+t*1.05f))*size*R(.84f,1.12f);
                        var side=Quaternion.AngleAxis(R(-18,18),aim)*Cross(d,up);
                        int tile=species=="hibiscus"?3:tall?7:species=="croton" && j>=5?2:0;
                        var pigment=Color.Lerp(Tint(0x307340),Tint(0xafd744),t);
                        Spray(p,aim,side*size*(tall?.49f:.78f),up,tile==2?Color.white:pigment,tile,.13f);
                        BindBrushSite(p+aim*.5f);
                    }
                    if(species=="hibiscus" && i==0)
                    {
                        HibiscusBloom(p+up*.105f,(up+back).normalized,.118f);
                        BindBrushSite(p+up*.15f);
                    }
                }
            }

            public void Finish(Mesh mesh,bool brushable)
            {
                ShadeCanopy();
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uvs);
                // Negative w marks flexible ground cover. Positive w is reserved for petals.
                if(brushable)
                    for(int i=0;i<forms.Count;i++)
                    {
                        var f=forms[i];
                        f.w=-1;
                        forms[i]=f;
                    }
                if(brushable) mesh.SetUVs(3,brushSites);
                mesh.SetUVs(2,forms);
                mesh.SetNormals(normals);
                mesh.SetTriangles(indices,0);
                var bounds=mesh.bounds;
                float padding=0;
                foreach(var f in forms) padding=Max(padding,((Vector3)f).magnitude);
                bounds.Expand(.26f+2*padding+(brushable?.36f:0));
                mesh.bounds=bounds;
            }
        }

        [MenuItem("Coral Bay Next/Art/Bake tropical garden")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder(Root+"Runtime/SpecialItems","TropicalGarden");
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
            const string matPath=Folder+"GardenCanopy.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material)
            {
                material=new Material(Shader.Find("CoralBayNext/Garden Canopy")) { enableInstancing=true };
                AssetDatabase.CreateAsset(material,matPath);
            }
            material.mainTexture=Sprigs();
            material.SetTexture("_BarkMasks",BarkMasks());
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            BakeItems(catalog,material,false);
            BakeYoungPlants();
        }

        [MenuItem("Coral Bay Next/Art/Bake young plants")]
        public static void BakeYoungPlants()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"GardenCanopy.mat");
            bool asyncShaders=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                BakeItems(catalog,material,true);
            }
            finally { ShaderUtil.allowAsyncCompilation=asyncShaders; }
        }

        static void BakeItems(BuildingItemCatalog catalog,Material garden,bool young)
        {
            var palm=AssetDatabase.LoadAssetAtPath<Material>(Root+"Runtime/SpecialItems/PalmTree/CoconutPalm.mat");
            for(int i=young?-1:0;i<Ids.Length;i++)
            for(int stage=young?(i<2?1:2):0;stage<=(young?2:0);stage++)
            {
                string species=i<0?"palm-tree":Ids[i];
                string id=species+(stage==1?"-sprout":stage==2?"-seedling":""), path=Folder+id;
                var material=i<0?palm:garden;
                var shape=new Shape(371+i);
                if(young)
                {
                    if(i>=2) shape.Seedling(species);
                    else if(i>=0) shape.YoungTree(i==1,stage==1);
                }
                else if(i==0) shape.RainTree();
                else if(i==1) shape.Frangipani();
                else if(i==2 || i==4) shape.Shrub(i==4);
                else shape.Border(i==5);
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path+"-mesh.asset");
                if(!mesh) mesh=new Mesh {name=id+"-mesh"};
                if(i<0) CoconutPalmImporter.YoungPalm(mesh,stage==1);
                else shape.Finish(mesh,i>=2);
                if(!AssetDatabase.Contains(mesh)) AssetDatabase.CreateAsset(mesh,path+"-mesh.asset");
                else EditorUtility.SetDirty(mesh);
                var go=new GameObject(id);
                GameObject prefab;
                try
                {
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial=material;
                    if(!young && i<2)
                    {
                        var body=go.AddComponent<CapsuleCollider>();
                        body.radius=i==0?.19f:.13f;
                        body.height=i==0?2.5f:1.55f;
                        body.center=Vector3.up*(body.height*.5f);
                        var mount=new SerializedObject(go.AddComponent<MountableSurface>());
                        var surfaces=mount.FindProperty("surfaces");
                        surfaces.arraySize=1;
                        surfaces.GetArrayElementAtIndex(0).objectReferenceValue=body;
                        mount.ApplyModifiedPropertiesWithoutUndo();
                    }
                    prefab=PrefabUtility.SaveAsPrefabAsset(go,Root+"Prefabs/"+id+".prefab");
                }
                finally { Object.DestroyImmediate(go); }
                var item=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(path+".asset");
                if(!item)
                {
                    item=ScriptableObject.CreateInstance<BuildingItemDefinition>();
                    item.id=id;
                    item.displayNameKey="item."+id;
                    item.constructionPrice=young?(stage==1?10:i<2?40:20):new[]{150,120,45,40,60,65}[i];
                    item.tags=new[]{"lighting-and-plants","plant"};
                    item.shortcutTags=new[]{"garden","terrace"};
                    item.itemType=i<0?"palm-tree":i<2?"garden-tree":"garden-border";
                    AssetDatabase.CreateAsset(item,path+".asset");
                }
                item.prefab=prefab;
                item.icon=ItemMeshThumbnail.Bake(id,mesh,material);
                EditorUtility.SetDirty(item);
                catalog.Register(item);
                AssetDatabase.SaveAssetIfDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(item);
            }
            catalog.Validate();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
    }
}
