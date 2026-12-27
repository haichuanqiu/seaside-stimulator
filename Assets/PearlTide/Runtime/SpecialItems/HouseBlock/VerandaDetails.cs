using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // Lightweight local additions stay attached during the editor's live roof preview.
    public sealed class VerandaDetails : MonoBehaviour
    {
        readonly GameObject[] wings=new GameObject[12];

        internal void Sync(HouseBlockView room,HouseBlockNode state)
        {
            var stretch=room.RoofStretch;
            var center=room.RoofCenter;
            var roof=room.Finish(HouseBlockNode.RoofSlot,room.wallMaterial);
            var wall=room.Finish(HouseBlockNode.WallSlot,room.wallMaterial);
            var lengths=new Vector4(state.leftExtension,state.rightExtension,state.frontExtension,state.backExtension);
            // Each pull extends one continuous portal. Adjoining canopies share
            // the corner, leaving the original room and its glazing recessed.
            for(int i=0;i<4;i++)
            {
                bool x=i<2;
                var axis=x?Vector3.right:Vector3.forward;
                var dir=(i==0 || i==3)?-axis:axis;
                var across=x?Vector3.forward:Vector3.right;
                float length=Mathf.Max(0,lengths[i])/(x?stretch.x:stretch.z);
                float half=(x?room.depth:room.width)*.5f;
                float crossScale=x?stretch.z:stretch.x;
                float low=Mathf.Max(0,x?lengths.w:lengths.x)/crossScale;
                float high=Mathf.Max(0,x?lengths.z:lengths.y)/crossScale;
                float thickness=Mathf.Min(.32f/stretch.y,room.wallHeight*.2f);
                float pier=Mathf.Min(.30f/crossScale,half*.45f);
                var edge=center+dir*((x?room.width:room.depth)*.5f+length*.5f);
                Vector3 Size(float width,float height)=>x?new Vector3(length,height,width):new Vector3(width,height,length);
                float start=x?half+low:half,end=x?half+high:half;
                Box(i*3,length,edge+across*((end-start)*.5f)-Vector3.up*(thickness*.5f),
                    Size(start+end,thickness),roof,room.floorIndex+1);
                float height=room.wallHeight-thickness;
                var middle=edge-Vector3.up*(thickness+height*.5f);
                void Return(int slot,float sign,float extension)
                {
                    float trim=x && extension>0?Mathf.Min(.30f/stretch.x,length):0;
                    float span=length-trim;
                    var size=x?new Vector3(span,height,pier):new Vector3(pier,height,span);
                    Box(slot,span,middle+across*(sign*(half+extension-pier*.5f))-dir*(trim*.5f),size,wall,room.floorIndex);
                }
                Return(i*3+1,1,high);
                Return(i*3+2,-1,low);
            }
        }

        void Box(int i,float length,Vector3 center,Vector3 size,Material finish,int level)
        {
            var go=wings[i];
            if(length<=.002f){if(go)go.SetActive(false);return;}
            if(!go)
            {
                go=wings[i]=GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name=i%3==0?"Roof return":"Wall return";
                go.transform.SetParent(transform,false);
                go.AddComponent<HouseVisualPart>().kind=i%3==0?HouseVisualPartKind.Roof:HouseVisualPartKind.Wall;
            }
            go.GetComponent<HouseVisualPart>().floorIndex=level;
            go.transform.localPosition=center;go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=finish;
            go.SetActive(true);
        }

    }
}
