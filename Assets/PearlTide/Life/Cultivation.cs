using System;
using UnityEngine;

namespace PearlTide.Life
{
    [Serializable] public sealed class Cutting
    {
        public string island;
        public int left, right, cell, product;
        public float age, care;
        public bool cleaned;
    }
    public sealed partial class IslandLife
    {
        public const int Incubation=75;
        public bool Known(int type)=>type==4?Hybrid:book.cultivars.Contains(type);
        public Cutting Cell(int index)=>book.rack.Find(c=>c.cell==index);
        public static int Pair(int a,int b)
        {
            if(a<0 || a>3 || b<0 || b>3 || a==b)return -1;
            if(a>b)(a,b)=(b,a);
            return (a==0?3:a==1?5:6)+b;
        }
        static readonly string[] Native={"postmark","blue-bay","crescent","firefly-cove"};
        public bool Plant(string id,int a,int b,int cell)
        {
            int product=Pair(a,b);
            if(product<0||cell<0||cell>=8||Cell(cell)!=null||!Owns(id)||!Grown(Native[a])||!Grown(Native[b]))return false;
            Commit(()=>book.rack.Add(new Cutting{left=a,right=b,product=product,island=id,cell=cell}));
            return true;
        }
        public bool Polish(string id,int cell,float dt)
        {
            var c=Cell(cell);
            if(c==null||c.island!=id||c.cleaned||c.age>=Incubation||dt<=0)return false;
            c.care+=Mathf.Min(.1f,dt);
            if(c.care<1.25f)return false;
            Commit(()=>{c.cleaned=true;c.age=Mathf.Min(Incubation,c.age+40);});
            return true;
        }
        public bool Harvest(int cell)
        {
            var c=Cell(cell);
            if(c==null||c.age<Incubation)return false;
            Commit(()=>{
                if(!Known(c.product))
                {
                    if(c.product==4)book.hybrid=true;else book.cultivars.Add(c.product);
                    book.coins+=450;
                }
                book.rack.Remove(c);
            });
            return true;
        }
    }
}
