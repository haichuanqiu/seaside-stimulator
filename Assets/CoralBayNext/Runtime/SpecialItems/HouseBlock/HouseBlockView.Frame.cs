using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation.BuildingGeometry;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class HouseBlockView
    {
        internal float InteriorHeight=>Definition && Definition.IsFrame ? Definition.SectionBase(Definition.frameSections.Length) : wallHeight;
        float[] frameBases;
        internal float SectionBase(int i)=>frameBases==null || frameBases.Length!=Definition.frameSections.Length+1 ? Definition.SectionBase(i) : frameBases[i];
        float SectionWidth(int i)
        {
            if(i==Definition.frameSections.Length)return Definition.frameSections[i-1].topWidth;
            float y=SectionBase(i);
            for(int j=0;j<Definition.frameSections.Length;j++)
            {
                float low=Definition.SectionBase(j), high=Definition.SectionBase(j+1);
                var section=Definition.frameSections[j];
                if(y<=high)return Mathf.Lerp(section.bottomWidth,section.topWidth,(y-low)/(high-low));
            }
            return 0;
        }
        internal void SyncFrameLevels(BuildingDocument doc,HouseBlockNode block)
        {
            if(!Definition.IsFrame || Definition.frameSections.Length<2 || doc.Find(block.parentId) is not HouseNode house)return;
            int count=Definition.frameSections.Length;
            var levels=new float[count+1];
            for(int i=1;i<count;i++)
            {
                float? ground=HouseBlockDefinition.LevelGround(doc,house,block.floorIndex+i);
                levels[i]=ground.HasValue ? (ground.Value-block.GroundY)/(block.dimensions.y*block.transform.scale) : Definition.SectionBase(i);
            }
            levels[count]=InteriorHeight;
            if(Enumerable.Range(0,count+1).All(i=>Mathf.Abs(levels[i]-SectionBase(i))<.0001f))return;
            frameBases=levels;air=null;
            foreach(var child in GetComponentsInChildren<RuntimeCutSurface>(true).Select(v=>v.transform).Where(t=>t.parent==transform).ToArray())
            {child.gameObject.SetActive(false);child.SetParent(null,false);MeshBuilder.Release(child.gameObject);}
            walls.gameObject.SetActive(false);walls.SetParent(null,false);MeshBuilder.Release(walls.gameObject);
            BuildFrameSurfaces();
        }
        internal bool FitsFrame(Vector3 point)
        {
            float y=point.y-wallBase;
            float bottom=0;
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                float height=SectionBase(i+1)-SectionBase(i);
                if(y<=bottom+height+.001f)
                {
                    float halfWidth=width*.5f*Mathf.Lerp(SectionWidth(i),SectionWidth(i+1),(y-bottom)/height);
                    return Mathf.Abs(point.x)<=halfWidth+.002f && Mathf.Abs(point.z)<=depth*.5f+wallThickness+.002f;
                }
                bottom+=height;
            }
            return false;
        }

        internal const int DropHandle=4;
        internal BuildingPartParameters FrameCover(HouseFrameRoof roof,HouseBlockNode node,int index)
        {
            float height=SectionBase(roof.section+1)-SectionBase(roof.section);
            float half=width*SectionWidth(roof.section)*.5f;
            float drop=Mathf.Max(.05f,height+RoofExtension(roof)+(node?.frameEaveOffset ?? 0));
            float apex=wallBase+SectionBase(roof.section)+height;
            // A small normal clearance keeps the weather skin outside the structural lining.
            var scale=transform.lossyScale;
            var house=GetComponentInParent<HouseRoomConnectivity>();
            float skin=house ? Mathf.Max(.001f,house.wallThickness) : wallThickness;
            float slope=height*scale.y/(half*scale.x);
            float clearance=(skin+.005f)*Mathf.Sqrt(1+slope*slope)/scale.y;
            float depthScale=node?.dimensions.z ?? 1f;
            float front=(node?.frontExtension ?? 0)/depthScale;
            float back=(node?.backExtension ?? 0)/depthScale;
            return new BuildingPartParameters{Id=index==0?"roof":"roof-"+index,Kind=BuildingPartKind.GableCover,
                FloorIndex=floorIndex+roof.section,Center=Vector3.up*(apex-drop+clearance)+Vector3.forward*((front-back)*.5f),Width=2*half*drop/height,
                Length=depth+2*(node?.ridgeOverhang ?? .5f)/depthScale+front+back,WallLength=depth,WallWidth=width,RidgeHeight=drop,
                RidgeFrontInset=(node?.frontEave ?? Definition.defaultEave)/depthScale,RidgeBackInset=(node?.backEave ?? Definition.defaultEave)/depthScale};
        }
        internal BuildingPartParameters[] FrameParts(HouseBlockNode node)
        {
            var parts=new List<BuildingPartParameters>();
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                parts.Add(new BuildingPartParameters{Id="section-"+i,Kind=BuildingPartKind.TaperedRoom,FloorIndex=floorIndex+i,
                    Ceiling=i==Definition.frameSections.Length-1 && !Definition.FollowsRoof(node) ? CeilingSurface.FlatFrame : CeilingSurface.Default,
                    Center=Vector3.up*(wallBase+SectionBase(i)),Width=width*SectionWidth(i),
                    WallWidth=width*SectionWidth(i+1),Length=depth,WallLength=depth,RidgeHeight=SectionBase(i+1)-SectionBase(i)});
            }
            for(int i=0;i<Definition.frameRoofs.Length;i++)parts.Add(FrameCover(Definition.frameRoofs[i],node,i));
            return parts.ToArray();
        }
        float RoofExtension(HouseFrameRoof roof)=>roof.extension*wallHeight*(roof.section==0 ? 1f : SectionBase(roof.section)/Definition.SectionBase(roof.section));
        internal float MaxRetract
        {
            get { var r=Definition.frameRoofs[0];return SectionBase(r.section+1)-SectionBase(r.section)+RoofExtension(r)-.05f; }
        }
        internal Vector3 DropAxis
        {
            get { int i=Definition.frameRoofs[0].section;
                return Vector3.down+Vector3.right*(width*.5f*SectionWidth(i)/(SectionBase(i+1)-SectionBase(i))); }
        }

        Transform[] frameFloors;
        void SyncFrameFloorThickness(float inverseY)
        {
            if(ceiling)
            {
                int last=frameFloors.Length-1;
                float y=Mathf.Lerp(SectionBase(last),InteriorHeight,BuildingPartSolver.FrameCeilingFraction);
                ceiling.localPosition=Vector3.up*(wallBase+y+.06f*inverseY);
                ceiling.localScale=new Vector3(width*Mathf.Lerp(SectionWidth(last),SectionWidth(last+1),BuildingPartSolver.FrameCeilingFraction),.12f*inverseY,depth);
            }
            for(int i=0;i<frameFloors.Length;i++)
            {
                var slab=frameFloors[i];
                slab.localPosition=Vector3.up*(wallBase+SectionBase(i)+.04f*inverseY);
                var size=slab.localScale;size.y=.12f*inverseY;slab.localScale=size;
            }
        }

        void BuildFrameSurfaces()
        {
            walls=Child("Walls");
            frameFloors=new Transform[Definition.frameSections.Length];
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                float h=SectionBase(i+1)-SectionBase(i), bottom=wallBase+SectionBase(i);
                float w=width*SectionWidth(i), top=width*SectionWidth(i+1);
                foreach(int sign in new[]{-1,1})
                {
                    Wall("Gable "+i+"/"+sign,new Vector3(0,bottom+h*.5f,sign*(depth*.5f+wallThickness*.5f)),
                        new Vector3(w,h,wallThickness),CutAxis.Z);
                    var wall=walls.GetChild(walls.childCount-1);
                    var profile=new List<Vector2>{new(-.5f,-.5f),new(.5f,-.5f),new(top/(2*w),.5f)};
                    if(top>0)profile.Add(new Vector2(-top/(2*w),.5f));
                    wall.GetComponent<RuntimeCutSurface>().SetRoomOutline(profile);
                    wall.GetComponent<HouseVisualPart>().floorIndex=i;
                    float run=(w-top)*.5f;
                    var normal=new Vector3(sign*h,run,0).normalized;
                    var side=Box(walls,"Sloped wall "+i+"/"+sign,new Vector3(sign*(w+top)*.25f,bottom+h*.5f,0)+normal*wallThickness*.5f,
                        new Vector3(wallThickness,Mathf.Sqrt(run*run+h*h),depth),wallMaterial);
                    side.transform.localRotation=Quaternion.FromToRotation(Vector3.right*sign,normal);
                    side.AddComponent<RuntimeCutSurface>().axis=CutAxis.X;
                    var part=side.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Support;part.floorIndex=i;
                }
                var slab=Box(transform,"Room floor "+i,Vector3.up*(bottom+.04f),new Vector3(w,.12f,depth),timberMaterial);
                slab.AddComponent<RuntimeCutSurface>().axis=CutAxis.Y;
                var visual=slab.AddComponent<HouseVisualPart>();visual.kind=HouseVisualPartKind.Floor;visual.floorIndex=i;
                frameFloors[i]=slab.transform;
                if(i==0)floor=slab.transform;
                if(i==frameFloors.Length-1)
                {
                    ceiling=Box(transform,"Frame ceiling",Vector3.zero,Vector3.one,wallMaterial).transform;
                    ceiling.gameObject.AddComponent<RuntimeCutSurface>().axis=CutAxis.Y;
                    ceiling.gameObject.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Ceiling;
                    ceiling.gameObject.SetActive(false);
                }
            }
        }
    }
}
