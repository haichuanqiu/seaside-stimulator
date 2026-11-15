using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class SelectionTransformHandles:MonoBehaviour
    {
        Camera view;Transform target;Vector2[] screen=new Vector2[5];Bounds bounds;Quaternion axes;bool visible;int active=-1;Texture2D circle;
        Plane plane;Vector3 startHit,startPosition,startScale,fixedCorner;Bounds startBounds;Quaternion startAxes;
        static Vector2 Gui(Vector2 p)=>new Vector2(p.x,Screen.height-p.y);
        public void Refresh(Camera camera,Transform selection)
        {
            view=camera;target=selection;visible=view&&target&&target.gameObject.activeInHierarchy&&BoundsFor(target,out bounds,out axes);
            if(!visible)return;
            for(int i=0;i<5;i++){var p=view.WorldToScreenPoint(Point(i));if(p.z<=0){visible=false;return;}screen[i]=p;}
        }
        bool BoundsFor(Transform root,out Bounds result,out Quaternion rotation)
        {
            rotation=Quaternion.Euler(0,root.eulerAngles.y,0);var inverse=Quaternion.Inverse(rotation);result=new Bounds();bool found=false;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;var filter=renderer.GetComponent<MeshFilter>();bool mesh=filter&&filter.sharedMesh;var box=mesh?filter.sharedMesh.bounds:renderer.bounds;
                for(int i=0;i<8;i++){var p=box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));if(mesh)p=renderer.transform.TransformPoint(p);p=inverse*p;if(!found){result=new Bounds(p,Vector3.zero);found=true;}else result.Encapsulate(p);}
            }
            if(!found){result=new Bounds(root.position,new Vector3(1,0,1));return true;}
            var center=result.center;center.y=root.position.y+.08f;result.center=center;var size=result.size;size.x=Mathf.Max(.1f,size.x);size.z=Mathf.Max(.1f,size.z);size.y=0;result.size=size;return true;
        }
        Vector3 Point(int i){if(i==0)return axes*bounds.center;int c=i-1;return axes*new Vector3((c&1)==0?bounds.min.x:bounds.max.x,bounds.center.y,(c&2)==0?bounds.min.z:bounds.max.z);}
        public bool Begin(Vector2 pointer)
        {
            if(!visible||!view||!target)return false;int chosen=-1;float closest=24;
            for(int i=0;i<5;i++){var d=Vector2.Distance(pointer,screen[i]);if(d<closest){closest=d;chosen=i;}}
            if(chosen<0)return false;plane=new Plane(Vector3.up,Point(0));var ray=view.ScreenPointToRay(pointer);if(!plane.Raycast(ray,out float distance))return false;
            active=chosen;startHit=ray.GetPoint(distance);startPosition=target.position;startScale=target.localScale;startBounds=bounds;startAxes=axes;if(active>0)fixedCorner=Point(((active-1)^3)+1);return true;
        }
        public bool Drag(Vector2 pointer)
        {
            if(active<0||!target||!view)return false;var ray=view.ScreenPointToRay(pointer);if(!plane.Raycast(ray,out float distance))return false;var delta=ray.GetPoint(distance)-startHit;
            if(active==0)target.position=startPosition+delta;
            else{var local=Quaternion.Inverse(startAxes)*delta;int corner=active-1;float sx=(corner&1)==0?-1:1,sz=(corner&2)==0?-1:1;float rx=Mathf.Clamp(1+sx*local.x/startBounds.size.x,.2f,4f),rz=Mathf.Clamp(1+sz*local.z/startBounds.size.z,.2f,4f);float factor=(rx+rz)*.5f;var offset=Quaternion.Inverse(startAxes)*(startPosition-fixedCorner);target.position=fixedCorner+startAxes*(offset*factor);target.localScale=startScale*factor;}
            return (target.position-startPosition).sqrMagnitude>.000001f||(target.localScale-startScale).sqrMagnitude>.000001f;
        }
        public void End(){active=-1;}
        public void Cancel(){if(active>=0&&target){target.position=startPosition;target.localScale=startScale;}active=-1;}
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!target||!view)return;
            Refresh(view,target);
            if(!visible)return;
            if(!circle){const int n=32;circle=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Selection handle",hideFlags=HideFlags.HideAndDontSave};var px=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*n*.5f);px[y*n+x]=new Color(1,1,1,Mathf.Clamp01(n*.5f-d));}circle.SetPixels(px);circle.Apply();}
            var prev=GUI.color;var matrix=GUI.matrix;GUI.color=new Color(.3f,1,.8f);int[] order={1,2,4,3};
            for(int i=0;i<4;i++){var a=Gui(screen[order[i]]);var b=Gui(screen[order[(i+1)%4]]);var d=b-a;GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);GUI.DrawTexture(new Rect(0,-1,d.magnitude,2),Texture2D.whiteTexture);}
            GUI.matrix=matrix;for(int i=0;i<5;i++){var p=Gui(screen[i]);float r=i==0?11:9;GUI.color=new Color(.04f,.09f,.1f,.95f);GUI.DrawTexture(new Rect(p.x-r-2,p.y-r-2,(r+2)*2,(r+2)*2),circle);GUI.color=i==active?Color.white:i==0?new Color(1,.75f,.2f):new Color(.3f,1,.8f);GUI.DrawTexture(new Rect(p.x-r,p.y-r,r*2,r*2),circle);}GUI.color=prev;
        }
        void OnDestroy(){if(circle)Destroy(circle);}
    }
}
