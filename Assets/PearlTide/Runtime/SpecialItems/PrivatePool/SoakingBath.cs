using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Sweep one continuous section over the editable lip, including the rolled edge.
    public sealed class SoakingBath : MonoBehaviour, IBuildingItemViewPart
    {
        internal Transform Frame {get;private set;}
        Mesh shell;
        // One plane for the crest of the rim, the handles and pointer projection.
        internal static PlatformOutline DefaultOutline()=>CurveTemplates.Create(PlatformOutline.Rectangle(),0,new Vector2(2,1));
        const float RimHeight=.598f;
        public void ApplyItem(ItemNode item)=>Build(item.RequirePart<BathPart>().shape);

        static readonly (float width,float depth,float height)[] section={
            (.61f,.64f,0),(.62f,.65f,.031f),(.69f,.72f,.045f),(.76f,.80f,.089f),
            (.84f,.88f,.165f),(.92f,.946f,.29f),(.985f,1.004f,.445f),(1.013f,1.029f,.543f),
            (1.018f,1.035f,.578f),(1.016f,1.03f,.589f),(1.01f,1.017f,.596f),(1,1,RimHeight),
            (.991f,.981f,.595f),(.986f,.97f,.587f),(.983f,.965f,.573f),
            (.949f,.926f,.442f),(.88f,.862f,.309f),(.81f,.8f,.207f),
            (.736f,.724f,.141f),(.65f,.633f,.103f),(.57f,.54f,.09f),(.47f,.44f,.088f)
        };

        internal void Build(PlatformOutline shape)
        {
            if(!Frame)
            {
                Frame=new GameObject("Bath outline").transform;
                Frame.SetParent(transform,false);
                Frame.localScale=new Vector3(2,1,1);
                Frame.localPosition=Vector3.up*RimHeight;
            }
            var rim=(shape??DefaultOutline()).Sample()
                .Select(p=>new Vector3(2*p.x,0,p.y)).ToList();
            var center=rim.Aggregate(Vector3.zero,(sum,p)=>sum+p)/rim.Count;
            int n=rim.Count;
            // Keep the sweep origin in the shared interior of both arms of an L.
            // A mean of perimeter samples alone can land in the missing corner.
            for(int i=0;i<n;i++)
            {
                var inward=Vector3.Cross(rim[(i+1)%n]-rim[i],Vector3.up).normalized;
                float distance=Vector3.Dot(center-rim[i],inward);
                if(distance<.09f)center+=inward*(.09f-distance);
            }
            var cutter = GetComponent<RuntimeNegativeSpace>();
            var volume = cutter.volume;
            var outline = rim.Select(p=>new Vector2(p.x,p.z)).ToArray();
            var bounds = new Bounds(new Vector3(center.x,center.z,0),Vector3.zero);
            foreach(var p in outline) bounds.Encapsulate(new Vector3(p.x,p.y,-RimHeight));
            volume.center = bounds.center;
            volume.size = bounds.size;
            cutter.SetProfile(new FloorCutProfile(outline,new Vector2(center.x,center.z),section));

            var verts=new List<Vector3>();
            var china=new List<int>();
            var brass=new List<int>();
            foreach(var (x,z,y) in section)
                foreach(var p in rim)verts.Add(center+Vector3.Scale(p-center,new Vector3(x,1,z))+Vector3.up*y);
            for(int j=0;j<section.Length-1;j++)
                for(int i=0;i<n;i++)
                {
                    int a=j*n+i,b=j*n+(i+1)%n;
                    china.AddRange(new[]{a,a+n,b+n,a,b+n,b});
                }
            void Disc(int start,int count,Vector3 origin,bool upward,List<int> triangles)
            {
                int hub=verts.Count;
                verts.Add(origin);
                for(int i=0;i<count;i++)
                {
                    int a=start+i,b=start+(i+1)%count;
                    triangles.Add(upward?a:b);triangles.Add(hub);triangles.Add(upward?b:a);
                }
            }
            Disc(verts.Count-n,n,center+Vector3.up*.088f,true,china);
            Disc(0,n,center,false,china);
            int drain=verts.Count;
            for(int i=0;i<24;i++)
            {
                float angle=i*Mathf.PI/12;
                verts.Add(center+new Vector3(Mathf.Cos(angle)*.041f,.089f,Mathf.Sin(angle)*.041f));
            }
            Disc(drain,24,center+Vector3.up*.092f,true,brass);
            if(!shell)shell=new Mesh{name="Porcelain and drain"};
            var collision=GetComponent<MeshCollider>();
            collision.sharedMesh=null;
            shell.Clear();shell.SetVertices(verts);shell.subMeshCount=2;
            shell.SetTriangles(china,0);shell.SetTriangles(brass,1);shell.RecalculateNormals();
            GetComponent<MeshFilter>().sharedMesh=collision.sharedMesh=shell;
        }
        void OnDestroy(){if(shell)Destroy(shell);}
    }
}
