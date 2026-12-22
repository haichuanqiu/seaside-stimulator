using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Tidelight.Editor
{
    // Adult surfaces are baked once. Red = new skeleton, green = cavity light,
    // blue = tissue variation. The renderer only places shared assets.
    public sealed class ColonySculpt
    {
        readonly List<Vector3> points=new();
        readonly List<Vector2> mazeUV=new();
        readonly List<Color32> tone=new();
        readonly List<int> faces=new();
        readonly System.Random rng=new(381);
        float R()=>(float)rng.NextDouble();
        static readonly Vector3 Y=Vector3.up;
        static Vector3 Dir(float a)=>new Vector3(Cos(a),0,Sin(a));

        void Grid(int sides,int rows,System.Action<float,float> emit,bool wrap=true)
        {
            int start=points.Count, stride=wrap?sides:sides+1;
            for(int j=0;j<=rows;j++)
            for(int i=0;i<stride;i++)
            {
                emit((float)i/sides,(float)j/rows);
                if(j==0||i==sides)continue;
                int a=start+(j-1)*stride+i,b=start+(j-1)*stride+(i+1)%stride;
                faces.Add(a);faces.Add(a+stride);faces.Add(b);
                faces.Add(b);faces.Add(a+stride);faces.Add(b+stride);
            }
        }

        void Vertex(Vector3 p,float rim,float light,float tint)
        {
            points.Add(p);
            tone.Add(new Color(Clamp01(rim),Clamp01(light),Clamp01(tint),1));
        }

        // One closed contour from the buried foot, round each lip, to the crown.
        // Height is a function of actual radius (not fraction along a leaf).
        // Applying the same warp to adjacent layers preserves their clearance.
        void Whorls(AdultShape shape,bool lettuce=false)
        {
            bool rose=shape==AdultShape.Rosette;
            int layers=lettuce?(detail==1?13:7):rose?9:5;
            int sides=lettuce&&detail==1?190:detail==1?120:76;
            int steps=detail==1?20:14;
            float pitch=lettuce?(detail==1?.041f:.074f):rose?.046f:.082f;
            float core=.075f;
            int origin=points.Count;
            void Ring(int layer,float u,float height,float light,float lip,bool cap=false)
            {
                int start=points.Count;
                float f=Clamp01(layer/(layers-1f));
                float phase=layer*1.55f+.52f*Sin(layer*1.32f);
                for(int i=0;i<sides;i++)
                {
                    float a=i*2*PI/sides;
                    float scallop=.049f*Sin(7*a+phase)+.022f*Cos(15*a-phase)+.01f*Sin(34*a+phase)+.005f*Cos(63*a-phase);
                    float reach=(.862f-.663f*Pow(f,1.4f))*(1+.172f*Sin(3*a+.6f*phase)+.095f*Sin(5*a-phase)+scallop);
                    // Growth stalls locally in the shadow of neighbouring shelves.
                    float front=Sin(2*a+phase+.6f*Sin(3*a))+ .66f*Cos(3*a-phase)+.24f*Sin(a+2*phase);
                    float spread=SmoothStep(0,1,InverseLerp(-1.45f,.62f,front));
                    float baseReach=lettuce?.61f:rose?.32f:.21f;
                    reach=Lerp(core+.018f,reach,Lerp(baseReach,1,spread));
                    float r=cap?0:Lerp(core,reach,u);
                    float ripple=.038f*Sin(5*a+2*r)+.026f*Sin(9*a-3*r)+.013f*Sin(21*a+r*6)+.006f*Sin(44*a);
                    // Correlated undulations change the height of several lips together.
                    ripple+=.046f*Sin(2*a+3*r)+.021f*Sin(12*a+7*r)+.012f*Cos(17*a-8*r);
                    float bend=r*(.12f+.30f*r);
                    // Higher layers curl inwards. A common warp lifts whole
                    // groups of ridges, keeping the ordering at a given radius.
                    bend+=.58f*Min(r,.42f)*f+Min(r,.32f)*(.32f*Sin(3*a+r)+.18f*Cos(5*a-2*r));
                    float elevation=height+bend+r*1.32f*ripple;
                    elevation+=r*.008f*Sin(6*a+phase)*u;
                    if(lettuce)elevation=height+.47f*(elevation-height)+r*(.037f*Sin(13*a+r*3)+.019f*Cos(28*a+4*r)+.015f*Sin(39*a));
                    var p=Dir(a)*r+Y*elevation;
                    p.x+=.146f*elevation+.087f*p.z;
                    p.z*=rose?.93f:.84f;
                    Vertex(p,lip,light,.35f+.29f*f+.14f*Sin(4*a+3*r)+scallop);
                    if(start==origin)continue;
                    int b=start-sides+i,c=start-sides+(i+1)%sides;
                    faces.Add(b);faces.Add(b+sides);faces.Add(c);
                    faces.Add(c);faces.Add(b+sides);faces.Add(c+sides);
                }
            }
            Ring(0,0,-.14f,.21f,0,true);
            Ring(0,0,-.14f,.25f,0);
            for(int j=0;j<layers;j++)
            {
                float y=.018f+pitch*j;
                for(int k=0;k<=steps;k++)
                {
                    float u=Sin(PI*k/steps);
                    float sign=k<steps/2?-1:1;
                    float h=y+sign*(.004f+.012f*(1-u));
                    if(k==steps/2)h=y;
                    Ring(j,u,h,(.27f+.67f*u)*(.91f+.09f*sign),Pow(u,lettuce?13:26));
                }
            }
            Ring(layers-1,0,pitch*(layers-1)+.038f,.56f,0,true);
        }

        BranchSkin skin;
        void Stem(Vector3 from,Vector3 to,float width,float end,float flatten=1,bool terminal=false)
        {
            skin??=new BranchSkin(detail==1?121:83);
            var elbow=Vector3.Lerp(from,to,.47f)+Dir(R()*6.28f)*(.58f*width);
            float middle=Lerp(width,end,.43f);
            skin.Limb(from,elbow,width,middle,flatten,0);
            skin.Limb(elbow,to,middle,end,flatten,terminal?1:0);
        }

        sealed class Shoot
        {
            public Vector3 p, direction;
            public int parent, tips;
            public float Radius=>Min(.143f,.016f*Pow(Max(1,tips),.42f));
        }

        // Compete for open space. A target is claimed by only its nearest
        // growing tip. A second pass sizes the branches from the tips inward.
        void Staghorn(bool forest)
        {
            var targets=new List<Vector3>();
            var nodes=new List<Shoot>{new Shoot{p=Y*.04f,parent=-1}};
            Stem(-Y*.11f,Y*.08f,.188f,.14f);
            // Start a stand on spreading basal runners, not a single trunk.
            int runners=forest?16:7;
            for(int i=0;i<runners;i++)
            {
                var d=Dir(i*2.4f+.24f*R());
                var foot=d*(.15f+.54f*Sqrt((i+.2f)/runners))+Y*(.035f+.085f*R());
                Stem(Y*.02f,foot,.094f,.058f);
                nodes.Add(new Shoot{p=foot,parent=0});
                nodes.Add(new Shoot{p=foot+Y*(.1f+.11f*R())+d*.041f,parent=nodes.Count-1});
            }
            int patches=forest?34:19;
            for(int j=0;j<patches;j++)
            {
                float a=j*2.4f+.68f*R(), r=Sqrt(j/(float)patches);
                Vector3 centre=Dir(a)*r*.76f+Y*((forest?.95f:.78f)-r*.32f+.23f*(R()-.5f));
                for(int k=0;k<28;k++)
                    targets.Add(centre+Dir(R()*2*PI)*(.21f*Sqrt(R()))+Y*(R()-.58f)*(forest?.62f:.39f));
            }
            for(int step=0;step<31;step++)
            {
                int count=nodes.Count;
                for(int j=targets.Count-1;j>=0;j--)
                {
                    float best=float.MaxValue;
                    Shoot tip=null;
                    for(int k=0;k<count;k++)
                    {
                        var offset=targets[j]-nodes[k].p;
                        if(offset.y<-.018f)continue;
                        float d=offset.sqrMagnitude;
                        if(d<best){best=d;tip=nodes[k];}
                    }
                    if(tip==null||best<.0074f){targets.RemoveAt(j);continue;}
                    tip.direction+=(targets[j]-tip.p).normalized;
                }
                for(int j=0;j<count;j++)
                {
                    var b=nodes[j];
                    if(b.direction.sqrMagnitude<.001f)continue;
                    var v=(b.direction.normalized+Y*.14f+Dir(R()*6.28f)*.17f).normalized;
                    b.direction=Vector3.zero;
                    nodes.Add(new Shoot{p=b.p+v*.082f,parent=j});
                }
                if(count==nodes.Count)break;
            }
            for(int i=nodes.Count-1;i>0;i--)
            {
                var b=nodes[i];
                nodes[b.parent].tips+=Max(1,b.tips);
            }
            for(int i=1;i<nodes.Count;i++)
            {
                var b=nodes[i];var parent=nodes[b.parent];
                skin.Limb(parent.p,b.p,Min(parent.Radius,b.Radius*1.43f),b.Radius,1,b.tips==0?1:0);
                if(b.tips<=2&&b.p.y>.18f&&R()<.72f)
                    skin.Limb(b.p,b.p+Dir(R()*6.28f)*.042f+Y*(.024f+.06f*R()),.014f,.011f,1,1);
            }
        }

        void Elk()
        {
            Stem(-Y*.13f,Y*.22f,.226f,.154f);
            for(int i=0;i<7;i++)
            {
                float a=i*2.4f+.35f*R(), r=Sqrt((i+.3f)/7);
                Vector3 d=Dir(a),side=Dir(a+PI/2);
                var joint=d*(r*.53f)+Y*(.39f-.23f*r+.14f*R());
                Stem(Y*(.025f+R()*.14f),joint,.103f,.065f,1.96f);
                for(int k=-1;k<=1;k++)
                {
                    var fork=joint+d*(.09f+.13f*r)+side*(k*.134f)+Y*(.12f+.2f*R());
                    Stem(joint-d*.034f,fork,.069f,.042f,1.96f);
                    for(int j=-1;j<=1;j++)
                    {
                        var p=fork+side*(j*(.082f+.067f*R()))+d*(R()*.19f-.022f)+Y*(.095f+.25f*R()-.052f*r);
                        Stem(fork-Y*.025f,p,.046f,.033f,1.96f,true);
                    }
                }
            }
        }
        void Bloom()
        {
            for(int i=0;i<18;i++)
            {
                float r=Sqrt(i/18f),a=i*2.4f+.47f*R();
                var c=Dir(a)*r*.659f+Y*(.68f-.44f*r*r+R()*.087f);
                Stem(-Y*.1f,c,.146f,.105f);
                for(int j=0;j<12;j++)
                {
                    var tip=c+Dir(j*2.4f+a)*(.047f*Sqrt(j))+Y*(.152f-.012f*j+.048f*R());
                    Stem(c-Y*.127f,tip,.056f,.044f+.024f*R(),1,true);
                    Stem(tip-Y*.045f,tip+Dir(j*2.4f+a)*.052f+Y*.041f,.038f,.032f,1,true);
                }
            }
        }

        // Central leaders extend beyond the mass. Each fork can redivide,
        // with younger side branches bending back towards the light.
        void AntlerGrove()
        {
            skin=new BranchSkin(detail==1?156:88);
            void Grow(Vector3 p,Vector3 direction,float length,float radius,int depth)
            {
                var axis=direction.normalized;
                var q=p+axis*length;
                var hinge=Vector3.Lerp(p,q,.57f)+Dir(p.y*31+q.z*11)*length*.084f;
                skin.Limb(p,hinge,radius,radius*.91f,1,0);
                skin.Limb(hinge,q,radius*.91f,Max(.014f,radius*.81f),1,depth==0?1:0);
                if(depth<=2)
                {
                    var bud=hinge+Dir(p.z*36+q.x*16)*.054f+Y*(.054f+.022f*depth);
                    skin.Limb(hinge,bud,Max(.018f,radius*.74f),.013f,1,1);
                }
                if(depth==0)return;
                float theta=R()*PI*2;
                Grow(q,axis+Dir(theta)*.35f+Y*.16f,length*(.71f+.24f*R()),radius*.72f,depth-1);
                int count=R()<.55f?2:1;
                for(int j=0;j<count;j++)
                {
                    var fork=Vector3.Lerp(p,q,.4f+.52f*R());
                    var d=Dir(theta+2.65f*j+1.6f);
                    Grow(fork,axis*.37f+d*.83f+Y*(.45f+.42f*R()),length*(.6f+.36f*R()),radius*.61f,depth-1);
                }
            }
            for(int j=0;j<11;j++)
            {
                float a=2.4f*j+.31f*R();
                var d=Dir(a);
                var joint=d*(.15f+.23f*R())+Y*(.08f+.16f*R());
                skin.Limb(-Y*.071f,joint,.089f,.055f,1,0);
                Grow(joint,d*(j<3?.35f:1)+Y*(.44f+.7f*R()),.23f+.124f*R(),.049f,detail==1?3:2);
            }
        }

        // A flattened, swept antler has long windows between its blades.
        void Paddles()
        {
            skin=new BranchSkin(detail==1?148:84);
            skin.Limb(-Y*.096f,Y*.226f,.146f,.104f,1.64f,0);
            for(int k=0;k<5;k++)
            {
                float side=k%2==0?1:-1;
                var d=new Vector3(side,0,(k-2)*.45f).normalized;
                var across=Vector3.Cross(Y,d);
                var elbow=d*(.21f+.086f*R())+Y*(.23f+.18f*R());
                var wrist=elbow+d*(.26f+.17f*R())+Y*(k==2?.41f:.105f+.21f*R());
                skin.Limb(Y*.095f,elbow,.116f,.09f,1.6f,0);
                skin.Limb(elbow,wrist,.094f,.063f,2.1f,0);
                for(int j=-1;j<2;j++)
                {
                    var tip=wrist+d*(.13f+.14f*R())+across*(.131f*j)+Y*(.08f+.18f*R());
                    skin.Limb(wrist,tip,.071f,.043f,1.62f,0);
                    var end=tip+Y*(.084f+.114f*R())+d*.074f;
                    skin.Limb(tip,end,.047f,.024f,1.41f,1);
                    if(j!=0)skin.Limb(tip,tip+across*(j*.094f)+d*.095f+Y*.069f,.034f,.023f,1.42f,1);
                }
            }
        }

        void Florets()
        {
            skin=new BranchSkin(detail==1?128:76);
            for(int i=0;i<13;i++)
            {
                float t=Sqrt(i/13f),a=i*2.4f+.42f*R();
                var centre=Dir(a)*(.66f*t)+Y*(.62f-.36f*t*t+.18f*R());
                var neck=centre*.59f+Dir(a)*.093f;
                skin.Limb(-Y*.085f,neck,.087f,.071f,1,0);
                skin.Limb(neck,centre,.071f,.078f,1,0);
                for(int j=0;j<15;j++)
                {
                    float r=Sqrt(j/15f);
                    var radial=Dir(j*2.4f+a)*r;
                    var tip=centre+radial*.204f+Y*(.214f-.148f*r*r+.041f*R());
                    skin.Limb(centre-Y*.086f,tip,.067f,.057f+.016f*R(),1,.46f);
                    for(int l=0;l<3;l++)
                    {
                        var bud=tip+Dir(a+2.09f*l)*.041f+Y*(.039f+.033f*R());
                        skin.Limb(tip,bud,.037f,.032f+.012f*R(),1,.61f);
                    }
                }
            }
        }

        void Maze(bool fine=false)
        {
            var pattern=fine?(fineMaze??=new BrainPattern(258)):(maze??=new BrainPattern());
            Grid(fine?(detail==1?248:92):(detail==1?218:136),fine?(detail==1?132:50):(detail==1?108:70),(s,u)=>{
                float lat=(u-.29f)*2.21f;
                var n=Dir(s*PI*2)*Cos(lat)+Y*Sin(lat);
                mazeUV.Add(new Vector2(Cos(s*2*PI),Sin(s*2*PI))*(PI/2-lat));
                float x=n.x,y=n.y,z=n.z;
                float k=Sin(8*x+2*Sin(4*z))+Sin(9*y+Sin(5*x))+Cos(7*z+Sin(6*y));
                float fold=pattern.Sample(s*2*PI,lat);
                float r=.8f+.033f*k+(fine?.007f:.038f)*fold+.024f*Sin(9*y+4*x);
                Vertex(Vector3.Scale(n*r,new Vector3(1,.86f,.93f))+Y*.12f,fold*.44f,(fine?.53f:.4f)+(fine?.46f:.59f)*fold,.45f+.14f*k);
            });
        }

        readonly int detail;
        readonly Vector3 unit;
        static BrainPattern maze,fineMaze;
        internal ColonySculpt(Growth habit,int detail)
        {
            this.detail=detail;
            switch(habit)
            {
                case Growth.Fork:AntlerGrove();break;
                case Growth.Palm:Paddles();break;
                case Growth.Floret:Florets();break;
                case Growth.Labyrinth:Maze(true);break;
                case Growth.Lettuce:Whorls(AdultShape.Scroll,true);break;
                case Growth.Table:Platter();break;
                case Growth.Leaf:Whorls(AdultShape.Scroll);break;
                case Growth.Rose:Whorls(AdultShape.Rosette);break;
                case Growth.Stag:Staghorn(detail==1);break;
                case Growth.Elk:Elk();break;
                case Growth.Bloom:Bloom();break;
                case Growth.Brain:Maze();break;
            }
            skin?.Extract(points,tone,faces);
            skin=null;
            float x=0,z=0,h=0;
            foreach(var p in points){x=Max(x,Abs(p.x));z=Max(z,Abs(p.z));h=Max(h,p.y);}
            unit=new Vector3(1/x,1/h,1/z);
        }

        // Shape and chroma follow each colony's own growth axis, including
        // those that start high on a cliff or sprawl horizontally.
        internal void Append(List<Vector3> v,List<Color32> colors,List<int> triangles,
                             Vector3 anchor,Quaternion rotation,Vector3 size,float phase,int siteId,List<Vector2> uv)
        {
            int first=v.Count;
            for(int i=0;i<points.Count;i++)
            {
                var q=Vector3.Scale(points[i],unit);
                float wave=Sin(phase*6.28f+q.z*3+q.x*2);
                var p=Vector3.Scale(q,size);
                p.x+=size.x*q.y*(phase-.5f)*.24f;
                p.z+=size.z*.116f*q.x*wave;
                if(size.y>size.x*1.5f)
                {
                    p.x+=q.y*size.x*.32f;
                    p.z+=q.y*size.z*.19f*Sin(4*q.y+phase*6);
                }
                p.y=Max(-.083f,p.y*(1+.083f*wave));
                v.Add(anchor+rotation*p);
                uv?.Add(mazeUV[i]*(.21f+1.35f*size.x)+new Vector2(phase,.48f));
                var c=tone[i];
                c.b=(byte)(255*Clamp01(.1f+.67f*Max(0,q.y)+.12f*wave+.17f*phase));
                c.a=checked((byte)(ColonyPalette.FirstSite+siteId));
                colors.Add(c);
            }
            foreach(int index in faces)triangles.Add(first+index);
        }

        // A single, laterally extended table with a fused underside,
        // shallow lobes and many fine upturned branchlets near its edge.
        void Platter()
        {
            float Radius(float a)=>.84f+.088f*Sin(3*a+.6f)+.048f*Sin(8*a)+.026f*Cos(15*a)+.018f*Sin(39*a);
            float Top(float a,float r)=>.12f+r*(.03f*Sin(3*a)+.024f*Cos(7*a+3*r)+.009f*Sin(26*a)+.055f*r);
            Grid(detail==1?152:88,24,(s,u)=>{
                float a=s*PI*2,t=Sin(PI*u),r=Radius(a)*t;
                float y=Top(a,r)-Max(0,Cos(PI*u))*(.033f+.126f*Pow(1-t,3));
                Vertex(Dir(a)*r+Y*y,Pow(t,23),u<.5f?.46f+.4f*t:.7f+.29f*t,.5f);
            });
            int n=detail==1?470:146;
            for(int j=0;j<n;j++)
            {
                float a=j*2.4f+R()*.12f,r=Radius(a)*Sqrt(R())*.985f;
                var basePoint=Dir(a)*r+Y*(Top(a,r)-.008f);
                float width=.01f+.015f*R(),height=.019f+.04f*R();
                Grid(5,3,(s,u)=>{
                    var p=basePoint+Dir(s*PI*2)*width*(1-u*u)+Y*(height*u)+Dir(a)*u*.017f;
                    Vertex(p,u*u*.74f,.73f+.26f*u,r);
                });
            }
        }

        [MenuItem("Tidelight/Bake adult colonies")]
        public static void Bake()
        {
            const string folder="Assets/Tidelight/Reef/Resources";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Tidelight/Reef","Resources");
            if(!AssetDatabase.IsValidFolder(folder+"/Tidelight"))AssetDatabase.CreateFolder(folder,"Tidelight");
            var library=new Dictionary<(Growth,int),ColonySculpt>();
            foreach(AdultShape shape in System.Enum.GetValues(typeof(AdultShape)))
            {
                string path=folder+"/Tidelight/"+shape+".asset";
                var mesh=new ReefFramework(shape,library).Build(shape);
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!existing){AssetDatabase.CreateAsset(mesh,path);continue;}
                existing.Clear(false);existing.indexFormat=mesh.indexFormat;
                existing.vertices=mesh.vertices;existing.uv=mesh.uv;existing.colors32=mesh.colors32;
                existing.triangles=mesh.triangles;existing.normals=mesh.normals;
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
            }
            fineMaze.BakeRelief();
            AssetDatabase.SaveAssets();
        }
    }
}
