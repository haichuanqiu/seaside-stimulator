using UnityEngine;

namespace PearlResort
{
    public partial class IslandPlay
    {
        MeshRenderer Sculpture(Transform root,int mesh,int dye,Vector3 pos,Vector3 size,float spin,Mesh adult=null,ColonyPalette palette=default)
        {
            var obj=new GameObject("Reef",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(root,false);
            obj.transform.localPosition=pos;
            obj.transform.localRotation=Quaternion.Euler(0,spin,0);
            obj.transform.localScale=size;
            obj.GetComponent<MeshFilter>().sharedMesh=adult?adult:reefMeshes[mesh];
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=reefMaterials[dye];
            coating??=new MaterialPropertyBlock();
            coating.Clear();
            coating.SetFloat("_Kind",adult?mesh+10:mesh>=7?mesh-7:mesh);
            if(adult)palette.Apply(coating);
            renderer.SetPropertyBlock(coating);
            return renderer;
        }
        internal void DrawReef(Reef r,bool previewOnly=false)
        {
            r.PrepareSlots();
            if(r.view)Destroy(r.view);
            var root=new GameObject(r.stage.ToString()).transform;
            root.SetParent(transform);r.view=root.gameObject;
            root.SetPositionAndRotation(r.pos,Quaternion.Euler(0,r.yaw,0));
            var rand=new System.Random(r.seed);
            float R()=>(float)rand.NextDouble();
            foreach(var slot in r.plugs)slot.patch=null;
            if(r.stage==ReefStage.Loose)
            {
                int sample=r.stock[0];
                int species=sample/4;
                var piece=Sculpture(root,7+species,sample%4,Vector3.zero,Vector3.one,r.seed%360);
                var tr=piece.transform;
                tr.localRotation*=Quaternion.Euler(0,0,species is 1 or 2 or 3?12:64);
                var size=piece.bounds.size;
                tr.localScale=Vector3.one*(.19f/Mathf.Max(size.x,Mathf.Max(size.y,size.z)));
                var box=piece.bounds;
                tr.position+=r.pos-box.center+Vector3.up*(box.extents.y-.008f);
                Collectible.Attach(root.gameObject,r,null);
                return;
            }
            bool rack=r.stage==ReefStage.Nursery;
            if(rack)
            {
                for(int j=-1;j<=1;j+=2)for(int i=-1;i<=1;i+=2)
                {
                    var foot=new Vector3(i*1.05f,.015f,j*.76f);
                    Shape(root,foot,new Vector3(.07f,1.33f,.07f),"38605F");
                }
                for(int edge=-1;edge<=1;edge+=2)
                {
                    Shape(root,new Vector3(0,.58f,edge*.78f),new Vector3(2.25f,.08f,.08f),"287377");
                    Shape(root,new Vector3(edge*1.09f,.58f,0),new Vector3(.08f,.08f,1.6f),"287377");
                }
                for(int j=-6;j<=6;j++)
                    Shape(root,new Vector3(0,.57f,j*.13f),new Vector3(2.21f,.024f,.024f),"BADBD2");
                for(int i=-8;i<=8;i++)
                    Shape(root,new Vector3(i*.134f,.559f,0),new Vector3(.024f,.024f,1.57f),"559A95");
            }
            else if(r.stage==ReefStage.Base)
                Sculpture(root,6,4,new Vector3(0,-.08f,0),new Vector3(1.45f,.89f,1.37f),r.seed%360);
            if(rack)
            {
                for(int i=0;i<r.Capacity;i++)
                {
                    var at=new Vector3((i%4-1.5f)*.53f,.615f,(i/4-.5f)*.93f);
                    Shape(root,at,new Vector3(.27f,.04f,.27f),"D7BC91",PrimitiveType.Cylinder);
                    var plug=r.plugs.Find(p=>p.cell==i);
                    if(plug==null)continue;
                    plug.surface=Sculpture(root,(plug.days==0?7:0)+plug.value/4,plug.value%4,at+Vector3.up*.04f,Vector3.one*(.23f+.107f*plug.days),i*76);
                    Highlight(plug.surface,false,plug.days>=2);
                }
                if(!previewOnly)AlgaePatch.Attach(r,Garden);
                return;
            }
            if(r.stage==ReefStage.Base) 
            {
                for(int i=0;i<4;i++)
                {
                    var pos=new Vector3(i%2==0?-.34f:.34f,rack?.62f:.32f,i<2?-.25f:.25f);
                    Shape(root,pos,new Vector3(.28f,.044f,.28f),"D4C6A0",PrimitiveType.Cylinder);
                    if(i<r.stock.Count)
                    {
                        var coral=Sculpture(root,r.stock[i]/4,r.stock[i]%4,pos,
                            Vector3.one*(.5f+.12f*r.age),R()*360);
                        r.plugs[i].surface=coral;
                        Highlight(coral,false,r.Mature);
                    }
                }
            }
            else
            {

                var part=ColonyLayout.Compose(r);
                var palette=new ColonyPalette(r);
                var coral=Sculpture(root,(int)part.mesh,palette.Dye(0),Vector3.zero,part.size,0,part.Surface,palette);
                coral.transform.localRotation=part.rotation;
                Highlight(coral,false,r.Mature);
                root.localScale=Vector3.one*r.Growth;
                if(!previewOnly)
                {
                    var collider=coral.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh=part.Surface;
                    foreach(var slot in r.plugs){slot.surface=coral;slot.picking=collider;}
                }
            }
            if(!previewOnly)AlgaePatch.Attach(r,Garden);
        }
        MaterialPropertyBlock coating;
        void Highlight(Renderer surface,bool focused=false,bool ready=false)
        {
            coating??=new MaterialPropertyBlock();
            surface.GetPropertyBlock(coating);
            coating.SetFloat("_Ready",ready?1:0);

            coating.SetFloat("_Focused",focused?1:0);
            surface.SetPropertyBlock(coating);
        }
    }
}
