using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Tidelight.Editor
{
    public sealed class CoralSculpt
    {
        readonly List<Vector3> v=new();
        readonly List<Color32> colors=new();
        readonly List<int> triangles=new();
        readonly System.Random random=new(172);
        float R()=>(float)random.NextDouble();
        static Vector3 Ray(float a)=>new Vector3(Cos(a),0,Sin(a));
        static readonly Vector3 Up=Vector3.up;

        // Red holds growth-edge pigment, green shades the interior folds.
        void Surface(int sides,int rows,System.Func<float,float,Vector3> at,
            System.Func<float,float,float> edge=null,float light=1)
        {
            int start=v.Count;
            for(int j=0;j<=rows;j++)
            for(int i=0;i<sides;i++)
            {
                float a=i*2*PI/sides,t=(float)j/rows;
                v.Add(at(a,t));
                colors.Add(new Color(Clamp01(edge?.Invoke(a,t)??0),light,0,1));
                if(j==0)continue;
                int b=start+(j-1)*sides+i,c=start+(j-1)*sides+(i+1)%sides;
                triangles.Add(b);triangles.Add(b+sides);triangles.Add(c);
                triangles.Add(c);triangles.Add(b+sides);triangles.Add(c+sides);
            }
        }

        void Branch(Vector3 from,Vector3 to,float width,float end,float flatten=1,float tip=.75f,int sides=12)
        {
            var axis=(to-from).normalized;
            var right=Vector3.Cross(axis,Abs(axis.z)>.92f?Up:Vector3.forward).normalized;
            var side=Vector3.Cross(right,axis);
            float phase=R()*6.28f;
            var bend=right*(width*(R()-.5f)*.75f);
            int first=v.Count;
            Surface(sides,10,(a,t)=>{
                float u=Clamp01(t*1.25f);
                float cap=Max(0,t-.8f)*PI*2.5f;
                float radius=Lerp(width,end,u)*(1+.06f*Sin(5*a+u*6+phase)+.04f*Sin(u*14+phase));
                var ring=right*Cos(a)*flatten+side*Sin(a)/Sqrt(flatten);
                return Vector3.Lerp(from,to,u)+bend*Sin(u*PI)+radius*(axis*Sin(cap)+ring*Cos(cap));
            },(a,t)=>tip*SmoothStep(0,1,InverseLerp(.58f,.88f,t)),.88f+R()*.12f);
            // Close exposed cut ends on detached branches.
            for(int i=1;i<sides-1;i++)
            {
                triangles.Add(first);triangles.Add(first+i);triangles.Add(first+i+1);
            }
        }

        void Stag(bool fragment)
        {
            if(fragment)
            {
                var top=new Vector3(.32f,.75f,0);
                Branch(Vector3.zero,top,.108f,.066f);
                Branch(top*.39f,new Vector3(-.25f,.61f,.03f),.08f,.06f);
                Branch(top*.72f,new Vector3(.43f,.55f,.1f),.06f,.04f);
                return;
            }
            for(int i=0;i<5;i++)
            {
                var outwards=Ray(i*2*PI/5+.15f);
                var elbow=outwards*(.23f+R()*.10f)+Up*(.19f+.11f*R());
                var tip=elbow+outwards*.112f+Up*(.26f+R()*.18f);
                Branch(Vector3.zero,elbow,.067f,.045f,1,.05f);
                Branch(elbow*.95f,tip,.049f,.023f);
                Branch(elbow*.62f,elbow*.67f+Up*(.21f+.13f*R()),.039f,.019f);
                var spur=Vector3.Lerp(elbow,tip,.34f);
                Branch(spur,spur+Vector3.Cross(Up,outwards)*.135f+Up*.145f,.031f,.017f);
            }
            var crown=new Vector3(.025f,.85f,.04f);
            Branch(Vector3.zero,crown,.066f,.023f);
            Branch(crown*.61f,new Vector3(-.145f,.78f,.02f),.038f,.021f);
            Branch(crown*.75f,new Vector3(.16f,.79f,.07f),.028f,.02f);
        }

        void Cauliflower(bool fragment)
        {
            for(int i=0;i<(fragment?1:11);i++)
            {
                float angle=i*2.4f;
                float r=Sqrt(i/11f);
                var c=Ray(angle)*r*.405f+Up*(.5f-.23f*r*r+.036f*R());
                if(fragment)c=new Vector3(.11f,.43f,0);
                Branch(Vector3.zero,c,.095f,.102f,1,.15f);
                for(int j=0;j<9;j++)
                {
                    var d=Ray(j*2.4f+angle)*Sqrt(j/9f);
                    var p=c+d*.14f+Up*(.112f-j*.012f+.025f*R());
                    Branch(c-Up*.077f,p,.057f,.061f+R()*.016f,1,.36f,9);
                }
            }
        }

        void Plate(Vector3 center,float radius,float phase,bool curled)
        {
            Surface(80,18,(a,t)=>{
                float u=Sin(t*PI);
                float wave=.044f*Sin(7*a+phase)+.024f*Cos(13*a)+.009f*Sin(29*a+phase);
                float curl=curled?.63f:.075f;
                float y=curl*u*u-.037f*Cos(t*PI)+u*(wave+(curled?.19f:.037f)*Sin(3*a+phase));
                return center+radius*(Ray(a)*u*(1+wave+.087f*Sin(4*a+phase))+Up*y);
            },(a,t)=>.8f*Pow(Sin(t*PI),32));
        }

        void Table(bool fragment)
        {
            Branch(Vector3.zero,Up*.38f,.115f,.076f,1,0);
            Plate(Up*.37f,fragment?.32f:.54f,0,false);
            if(!fragment)
            {
                Branch(Up*.09f,new Vector3(-.26f,.225f,0),.06f,.038f);
                Plate(new Vector3(-.28f,.225f,0),.28f,1,false);
            }
            int count=fragment?12:116;
            for(int j=0;j<count;j++)
            {
                float r=Sqrt(j/(float)count);
                var p=Up*(.36f+r*r*.036f)+Ray(j*2.4f)*r*(fragment?.29f:.50f);
                Branch(p-Up*.04f,p+Up*(.045f+R()*.033f),.021f,.013f,1,.53f,6);
            }
        }

        void Elk(bool fragment)
        {
            for(int i=0;i<(fragment?1:3);i++)
            {
                float x=fragment?.08f:(i-1)*.34f;
                var basePoint=new Vector3(x,.32f-Abs(x)*.41f,(i-1)*.09f);
                Branch(Vector3.zero,basePoint,.089f,.085f,1.8f,.08f);
                for(int j=-1;j<=1;j++)
                {
                    var end=basePoint+new Vector3(x*.36f+j*.106f,.22f+R()*.115f,j*.05f);
                    Branch(basePoint+Vector3.right*(j*.063f)-Up*.044f,end,.065f,.043f,1.62f,.72f);
                }
            }
        }

        void Brain(bool rock,bool fragment)
        {
            Surface(rock?72:128,rock?32:76,(a,t)=>{
                float lat=PI*(t-.5f);
                var p=Ray(a)*Cos(lat)+Up*Sin(lat);
                float f=Sin(p.x*10+Sin(p.z*6))+Sin(p.z*10+Sin(p.y*8))+Sin(p.y*11+Sin(p.x*8));
                float r=rock?.58f+.053f*f+.022f*Sin(6*f):.49f+.023f*Cos(3*f);
                var pos=Vector3.Scale(p*r,new Vector3(1,rock?.57f:.81f,1))+Up*(rock?.28f:.285f);
                if(fragment){pos.x*=.58f;pos.z*=.7f;pos.y=Max(0,pos.y-.35f+.28f*pos.x);}
                return pos;
            },(a,t)=>{
                if(rock)return 0;
                float lat=PI*(t-.5f);
                var p=Ray(a)*Cos(lat)+Up*Sin(lat);
                float f=Sin(p.x*10+Sin(p.z*6))+Sin(p.z*10+Sin(p.y*8))+Sin(p.y*11+Sin(p.x*8));
                return .5f+.5f*Cos(3*f);
            });
        }

        void Build(int index)
        {
            bool fragment=index>=7;
            int kind=fragment?index-7:index;
            switch(kind)
            {
                case 0:Stag(fragment);break;
                case 1:Table(fragment);break;
                case 2:case 6:Brain(kind==6,fragment);break;
                case 3:
                    for(int i=0;i<(fragment?1:5);i++)
                        Plate(Up*(.015f+.094f*i)+Ray(2.4f*i)*.049f,.48f-.071f*i,1.37f*i,true);
                    break;
                case 4:Cauliflower(fragment);break;
                case 5:Elk(fragment);break;
            }
            var m=new Mesh{name=(fragment?"Fragment ":"Coral ")+kind};
            m.SetVertices(v);m.SetColors(colors);m.SetTriangles(triangles,0);m.RecalculateNormals();m.RecalculateBounds();
            string path="Assets/Tidelight/Reef/Mesh"+index+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old)
            {
                // Rebuild native buffers too, even if the asset already has a live renderer.
                old.Clear(false);
                old.name=m.name;
                old.SetVertices(v);
                old.SetColors(colors);
                old.SetTriangles(triangles,0);
                old.RecalculateNormals();
                old.RecalculateBounds();
                old.UploadMeshData(false);
                Object.DestroyImmediate(m);
                EditorUtility.SetDirty(old);
            }
            else AssetDatabase.CreateAsset(m,path);
        }

        [MenuItem("Tidelight/Bake coral surfaces")]
        public static void Bake()
        {
            var game=Object.FindFirstObjectByType<IslandPlay>();
            if(!game||game.gameObject.scene.path!="Assets/Tidelight/MoonIsland.unity"||Application.isPlaying)return;
            for(int i=0;i<13;i++)new CoralSculpt().Build(i);
            game.reefMeshes=new Mesh[13];
            for(int i=0;i<13;i++)game.reefMeshes[i]=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Tidelight/Reef/Mesh"+i+".asset");
            EditorUtility.SetDirty(game);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            AssetDatabase.SaveAssets();
        }
    }
}
