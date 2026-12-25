using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // A cluster owns only its generated cards. The rosette texture and material are shared.
    public sealed class AlgaePatch : MonoBehaviour
    {
        Mesh cards;
        MeshRenderer leaves;
        MaterialPropertyBlock properties;
        internal Bounds Target {get;private set;}
        static Material material;
        void OnDestroy(){if(cards)Destroy(cards);}
        internal void Sweep(float progress,bool selected)
        {
            properties??=new MaterialPropertyBlock();
            properties.SetFloat("_Sweep",progress);
            properties.SetFloat("_Selected",selected?1:0);
            leaves.SetPropertyBlock(properties);
        }

        public static void Attach(Reef site,ReefGarden garden)
        {
            if(!material)material=Resources.Load<Material>("PearlResort/AlgaeRosettes");
            int day=garden.dawn;
            if(!site.Dirty(day))return;
            var anchors=new List<Vector3>();
            bool adult=site.stage is ReefStage.Colony or ReefStage.Giant;
            // Use saved positions so a shelf gets the same targets regardless of draw order.
            var upper=adult&&site.id!=0?garden.sites.FindAll(r=>r.supportId==site.id):null;
            foreach(var part in site.plugs)
            {
                if(!part.surface)continue;
                var box=part.surface.bounds;
                var collider=part.picking;
                var point=box.center;
                float radius=adult?Mathf.Clamp(site.AimRadius*.105f,.14f,.36f):
                    Mathf.Clamp(box.size.magnitude*.13f,.045f,.115f);
                // Choose the same anchors after a partial clean, reload or day change.
                if(collider)
                {
                    float best=-1;
                    int samples=upper?.Count>0?112:60;
                    for(int i=0;i<samples;i++)
                    {
                        float a=i*2.399963f;
                        float r=Mathf.Sqrt((i+.25f)/samples);
                        var from=box.center+Vector3.Scale(box.extents,new Vector3(Mathf.Sin(a)*r,1,Mathf.Cos(a)*r));
                        if(!collider.Raycast(new Ray(from+Vector3.up*.15f,Vector3.down),out var h,box.size.y+.3f))continue;
                        float score=(h.point.y-box.min.y)/Mathf.Max(.01f,box.size.y);
                        if(anchors.Count>0)
                        {
                            float gap=float.PositiveInfinity;
                            foreach(var q in anchors)gap=Mathf.Min(gap,(q-h.point).sqrMagnitude);
                            score=gap*(.3f+score);
                        }
                        if(upper!=null)
                        {
                            foreach(var top in upper)
                            {
                                var delta=h.point-top.pos;
                                delta.y=0;
                                float clearance=radius+Mathf.Max(top.Radius,top.AimRadius*.85f);
                                score*=Mathf.Clamp(delta.sqrMagnitude/(clearance*clearance),.02f,1);
                            }
                        }
                        if(score<=best)continue;
                        best=score;point=h.point;
                    }
                    anchors.Add(point);
                }
                else
                {
                    // Small branches keep the tuft near a real tip, not the empty centre of the pot.
                    float best=float.MaxValue;
                    var wanted=box.center+Vector3.up*box.extents.y*.52f;
                    foreach(var vertex in part.surface.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        var world=part.surface.transform.TransformPoint(vertex);
                        float d=(world-wanted).sqrMagnitude;
                        if(d<best){best=d;point=world;}
                    }
                }
                if(!part.Dirty(day))continue;
                var obj=new GameObject("Rosettes");
                obj.transform.SetParent(site.view.transform,false);
                obj.transform.position=point;
                part.patch=obj.AddComponent<AlgaePatch>();
                part.patch.Build(collider,point,radius,site.seed+part.cell*317);
            }
        }

        void Build(MeshCollider surface,Vector3 point,float radius,int seed)
        {
            var rng=new System.Random(seed);
            float Rand()=>(float)rng.NextDouble();
            var centers=new List<Vector3>();
            var uv=new List<Vector2>();
            var offsets=new List<Vector2>();
            var phases=new List<Vector2>();
            var triangles=new List<int>();
            for(int i=0;i<38;i++)
            {
                float a=i*2.399963f,spread=radius*Mathf.Sqrt(i/38f);
                var offset=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a)*.77f)*spread;
                var root=point+offset;
                if(surface)
                {
                    if(surface.Raycast(new Ray(root+Vector3.up*radius,Vector3.down),out var contact,2*radius))
                        root=contact.point;
                    else if(i>0)continue;
                }
                root.y+=radius*.07f;
                float angle=Rand()*6.283f;
                float size=radius*Mathf.Lerp(.17f,.32f,Rand());
                var phase=new Vector2(Rand(),Mathf.Clamp01(.5f+.45f*offset.x/radius+.1f*(Rand()-.5f)));
                int start=centers.Count;
                for(int j=0;j<4;j++)
                {
                    var corner=new Vector2(j%2,j/2);
                    var v=(corner*2-Vector2.one)*size;
                    offsets.Add(new Vector2(v.x*Mathf.Cos(angle)-v.y*Mathf.Sin(angle),v.y*Mathf.Cos(angle)+v.x*Mathf.Sin(angle)));
                    centers.Add(transform.InverseTransformPoint(root));uv.Add(corner);phases.Add(phase);
                }
                triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
                triangles.Add(start+2);triangles.Add(start+1);triangles.Add(start+3);
            }
            cards=new Mesh{name="Rosette cluster"};
            cards.SetVertices(centers);cards.SetUVs(0,uv);cards.SetUVs(1,offsets);cards.SetUVs(2,phases);
            cards.SetTriangles(triangles,0);
            cards.bounds=new Bounds(Vector3.zero,Vector3.one*((radius*3+.8f)/transform.lossyScale.x));
            gameObject.AddComponent<MeshFilter>().sharedMesh=cards;
            leaves=gameObject.AddComponent<MeshRenderer>();
            leaves.sharedMaterial=material;
            leaves.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            Target=new Bounds(point,Vector3.one*(radius*2.15f));
        }
    }
}
