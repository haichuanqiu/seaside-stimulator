using System;
using UnityEditor;
using UnityEngine;
using System.Linq;
using PearlTide.Presentation;
using System.IO;

namespace PearlTide.Editor
{
    internal sealed class CoastalIcons
    {
        const int W=256;
        readonly Color32[] pixels=new Color32[W*W];
        void Shape(string ink,params float[] v)
        {
            ColorUtility.TryParseHtmlString("#"+ink,out var c);
            for(int y=0;y<W;y++)
            {
                float h=y/2f;float l=W,r=-1;
                for(int i=0;i<v.Length;i+=2)
                {
                    int j=(i+2)%v.Length;
                    if((v[i+1]>h)==(v[j+1]>h))continue;
                    float x=v[i]+(v[j]-v[i])*(h-v[i+1])/(v[j+1]-v[i+1]);
                    l=Mathf.Min(x,l);r=Mathf.Max(x,r);
                }
                for(int x=Mathf.Max(0,(int)(l*2));x<=r*2 && x<W;x++)pixels[(255-y)*W+x]=c;
            }
        }
        void Oval(string c,float x,float y,float a,float b,float angle=0)
        {
            var v=new float[48];
            for(int i=0;i<24;i++)
            {
                float dx=Mathf.Cos(i*Mathf.PI/12)*a,dy=Mathf.Sin(i*Mathf.PI/12)*b;
                v[i*2]=x+dx*Mathf.Cos(angle)-dy*Mathf.Sin(angle);
                v[i*2+1]=y+dx*Mathf.Sin(angle)+dy*Mathf.Cos(angle);
            }
            Shape(c,v);
        }
        void Beam(float x,float y,float tx,float ty,float w,string c)
        {
            var n=new Vector2(y-ty,tx-x).normalized*w*.5f;
            Shape(c,x+n.x,y+n.y,tx+n.x,ty+n.y,tx-n.x,ty-n.y,x-n.x,y-n.y);
        }
        void Bloom(float x,float y,float size,string c,int count)
        {
            for(int i=0;i<count;i++)
            {
                float t=i*Mathf.PI*2/count;
                Oval(c,x+size*.5f*Mathf.Cos(t),y+size*.39f*Mathf.Sin(t),size*.55f,size*.26f,t);
            }
            Oval("F6AE34",x,y,size*.23f,size*.19f);
        }
        const string wood="78452B",honey="BA793B",light="FFFBDF",shade="D6C6A7",rim="91795A";
        void Draw(string id)
        {
            if(id.StartsWith("water-"))
            {
                for(int i=0;i<6;i++)
                {
                    float t=i*1.0472f;
                    Oval(i%2==0?"35794A":"549946",64+Mathf.Cos(t)*28,74+Mathf.Sin(t)*19,30,15,t);
                }
                Bloom(64,62,43,"962E45",8);
                bool lotus=id=="water-lotus";
                Bloom(64,58,43,lotus?"F15083":id=="water-hibiscus"?"ED3326":light,lotus?10:5);
                if(lotus)Bloom(64,55,29,"FFB1B8",8);
            }
            else if(id.StartsWith("climbing-") || id=="flower-wall")
            {
                Shape(wood,41,85,87,85,80,114,64,119,48,114);
                Shape("D46D3F",41,85,78,85,70,114,48,114);
                Oval("943D26",64,86,25,7);
                for(int i=0;i<10;i++)
                {
                    float x=64+Mathf.Sin(i*4)*24,y=23+i*6;
                    Beam(64,88,x,y,3,"3A642B");
                    Oval(i%2==0?"1E6742":"479541",x,y,19,11,i*.84f);
                    Beam(x-10*Mathf.Cos(i*.84f),y-10*Mathf.Sin(i*.84f),x+13*Mathf.Cos(i*.84f),y+13*Mathf.Sin(i*.84f),1,"95C356");
                }
                if(id!="climbing-monstera")
                    for(int i=0;i<10;i++)Bloom(39+49*(i%2),37+5*i,8,id=="flower-wall"?light:"EC4220",5);
            }
            else if(id=="tied-curtain")
            {
                Beam(10,18,118,18,6,wood);
                for(int i=0;i<2;i++)
                {
                    float a=i==0?15:113,b=i==0?1:-1;
                    Shape(shade,a,20,a+47*b,20,a+10*b,74,a+24*b,110,a-5*b,110,a,76);
                    for(int k=0;k<3;k++)
                    {
                        Beam(a+b*(7+14*k),21,a+6*b,74,7,light);
                        Beam(a+b*(5+7*k),110,a+6*b,74,6,light);
                    }
                    Beam(a-2*b,73,a+14*b,73,6,honey);
                }
            }
            else if(id=="garden-slabs")
            {
                for(int i=0;i<4;i++)
                {
                    float x=78-i*10,y=24+i*21;
                    for(int k=1;k>=0;k--)
                    {
                        float h=y+k*7;
                        Shape(k==0?"C9BA91":"837250",x-30,h-9,x+30,h-6,x+35,h-2,x+26,h+10,x-32,h+6,x-36,h+2);
                    }
                }
            }
            else if(id=="soaking-tub")
            {
                Oval(rim,64,83,50,17);Shape(shade,8,51,120,51,113,85,64,99,14,85);
                Oval(light,64,50,56,23);Oval("2F959E",64,51,48,17);Oval("71D9DB",64,55,45,13);
                Oval(light,46,57,9,1.5f);
            }
            else if(id=="palm-hammock")
            {
                Beam(10,29,17,53,4,wood);Beam(118,29,111,53,4,wood);
                Beam(10,29,27,60,3,honey);Beam(118,29,101,60,3,honey);
                for(int i=0;i<21;i++)
                {
                    float x=14+i*5,y=38+Mathf.Sin(i*Mathf.PI/20)*38;
                    Beam(x,y,x+2,y+Mathf.Sin(i*Mathf.PI/20)*14+2,6,i%3==0?"92B9AA":shade);
                }
            }
            else
            {
                bool flat=id=="house-block-veranda";
                Shape(honey,12,85,83,76,116,88,49,106);
                if(flat)
                {
                    Shape("235661",14,40,85,52,85,94,14,86);
                    Shape(shade,85,49,114,31,114,85,85,98);
                }
                foreach(int x in new[]{16,49,83,111})Beam(x,40,x,x==49?104:88,flat?9:5,flat?light:wood);
                if(id=="house-block-palapa")
                {
                    Oval(wood,64,49,59,13);
                    Shape("DE9D39",5,48,64,8,123,48,88,57,42,57);
                    for(int i=0;i<11;i++)Beam(64,11,9+i*11,50+6*Mathf.Sin(i*.314f),2,honey);
                }
                else
                {
                    Shape(shade,8,36,76,20,120,34,50,56);
                    Shape(light,8,36,76,20,120,34,50,49);
                    if(!flat)
                    {
                        for(int i=0;i<10;i++)Beam(11+i*11,36,11+i*11,40+Mathf.Sin(i*.32f)*14,10,light);
                        Beam(8,36,50,54,3,wood);Beam(50,54,120,35,3,wood);
                    }
                }
            }
        }
        internal static void Bake()
        {
            const string dir="Assets/PearlTide/Art/UI/ItemThumbnails/";
            foreach(var path in AssetDatabase.FindAssets("t:BuildingDefinition",new[]{"Assets/PearlTide/Runtime/SpecialItems/CoastalWorkshop"}).Select(AssetDatabase.GUIDToAssetPath).ToArray())
            {
                var def=AssetDatabase.LoadAssetAtPath<BuildingDefinition>(path);
                // This sprite is rendered from the furniture mesh.
                if(def.id=="teak-coffee-table")continue;
                var png=dir+def.id+".png";
                var icon=new CoastalIcons();icon.Draw(def.id);
                var tex=new Texture2D(W,W,TextureFormat.RGBA32,false);
                tex.SetPixels32(icon.pixels);tex.Apply();
                File.WriteAllBytes(png,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png);
                var importer=(TextureImporter)AssetImporter.GetAtPath(png);
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
                importer.SaveAndReimport();
                def.icon=AssetDatabase.LoadAssetAtPath<Sprite>(png);
                EditorUtility.SetDirty(def);
            }
        }
    }
}
