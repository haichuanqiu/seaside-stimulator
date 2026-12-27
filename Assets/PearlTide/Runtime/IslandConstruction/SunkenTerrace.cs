using System;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // A placement recipe only. The existing platform cut, dry volume, stair and
    // furniture components own all geometry and interaction after placement.
    internal static class SunkenTerrace
    {
        internal const string DeckId="undersea-platform";
        internal const float Drop=.68f;
        internal static string Add(BuildingDocument doc,Func<string,BuildingDefinition> find,WorkshopForm form,
            string parent,Vector3 landing,float yaw)
        {
            var deck=(BuildingItemDefinition)find(DeckId);
            var surface=deck.prefab.GetComponentInChildren<RuntimeCutSurface>().transform;
            var turn=Quaternion.Euler(0,yaw,0);
            var center=landing-Vector3.up*Drop;
            bool square=form==WorkshopForm.Court;
            float x=form==WorkshopForm.Round?2.5f:3.15f,z=2.5f;
            ItemNode Place(BuildingItemDefinition def,string host,Vector3 offset)
            {
                var item=def.CreateNode();
                item.id=Guid.NewGuid().ToString("N");
                item.parentId=host;
                item.transform=new NodeTransform{position=center+turn*offset,yaw=yaw};
                doc.nodes.Add(item);
                return item;
            }
            var size=new Vector3(2*x/surface.lossyScale.x,1,2*z/surface.lossyScale.z);
            var deckTop=surface.TransformPoint(Vector3.up*.5f)-deck.prefab.transform.position;
            var child=Place(deck,parent,-Vector3.Scale(deckTop,size));
            child.dimensions=size;
            var floor=child.RequirePart<PlatformPart>();
            floor.shape=square?PlatformOutline.Rectangle():CurveTemplates.Create(PlatformOutline.Rectangle(),0,new Vector2(2*x,2*z));
            floor.finish="wood";
            Place((BuildingItemDefinition)find("teak-coffee-table"),child.id,Vector3.zero);
            var stairs=new BezierStairNode{id=Guid.NewGuid().ToString("N"),parentId=child.id,width=1.17f,
                transform=new NodeTransform{position=landing+turn*Vector3.back*(z+.07f),yaw=yaw}};
            var run=new Vector3(0,-Drop,1.08f);
            stairs.path.SetControlPoints(new[]{Vector3.zero,run/3,2*run/3,run});
            doc.nodes.Add(stairs);

            var sofa=(BuildingItemDefinition)find("ivory-sofa");
            void Bench(Vector2 origin,Func<int,PlatformOutline.Knot> knot,int segments)
            {
                var seat=Place(sofa,child.id,new Vector3(origin.x,0,origin.y));
                var path=seat.RequirePart<FurniturePathPart>();
                path.width=.80f;
                var points=path.shape.sides[0];
                points.Clear();
                for(int j=0;j<=segments;j++)
                {
                    var k=knot(j);
                    k.station=(double)j/segments;
                    k.point-=origin;
                    points.Add(k);
                }
                path.shape.Refit(Vector2.one);
            }
            x-=.49f;z-=.49f;
            if(square)
            {
                void Straight(Vector2 a,Vector2 b)=>Bench((a+b)*.5f,
                    i=>new PlatformOutline.Knot{point=i==0?a:b,straightToNext=true,corner=true},1);
                Straight(new Vector2(-x,-z),new Vector2(-x,z-.46f));
                Straight(new Vector2(-x-.38f,z),new Vector2(x+.38f,z));
                Straight(new Vector2(x,z-.46f),new Vector2(x,-z));
                Straight(new Vector2(x-.46f,-z),new Vector2(.84f,-z));
                Straight(new Vector2(-.84f,-z),new Vector2(-x+.46f,-z));
            }
            else
            {
                float limit=Mathf.PI-Mathf.Asin(.82f/x);
                Vector2 Point(float t)=>new(x*Mathf.Sin(t),z*Mathf.Cos(t));
                for(int i=0;i<3;i++)
                {
                    float start=Mathf.Lerp(-limit,limit,i/3f)+.014f;
                    float step=limit/3-.014f;
                    Bench(Point(start+step),j=>new PlatformOutline.Knot{
                        point=Point(start+step*j),corner=j!=1},2);
                }
            }
            return child.id;
        }
    }
}
