using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string vineToolId;
        string changingCanopy;
        bool fertilizing,showBrush;
        // Separate tool preferences, deliberately outside the island's building data.
        float feedRadiusMetres=VineBrush.FeedRadius,trimRadiusMetres=VineBrush.TrimRadius;
        int feedStrength=100,trimStrength=100;
        float BrushSize=>fertilizing?feedRadiusMetres:trimRadiusMetres;
        int BrushStrength=>fertilizing?feedStrength:trimStrength;
        void ResizeVineBrush(int delta)=>SetVineRadius(BrushSize+.1f*delta);
        void SetVineRadius(float value)
        {
            if(vineToolId==null)return;
            float size=Mathf.Round(Mathf.Clamp(value,.2f,3)*100)*.01f;
            if(fertilizing)feedRadiusMetres=size;else trimRadiusMetres=size;
            DisplayVineSize();
        }
        void SetVineStrength(float value)
        {
            if(vineToolId==null)return;
            int strength=Mathf.Clamp(Mathf.RoundToInt(value),0,100);
            if(fertilizing)feedStrength=strength;else trimStrength=strength;
            DisplayVineSize();
        }
        void DisplayVineSize()
        {
            if(!portUI || !portUI.vineBrushSize)return;
            var label=portUI.vineBrushSize;
            bool visible=vineToolId!=null;
            var bar=(RectTransform)label.transform.parent;
            bar.gameObject.SetActive(visible);
            if(!visible || !portUI.vineRadius || !portUI.vineStrength)return;
            bool compact=((RectTransform)bar.parent).rect.width<1320;
            if(compact!=compactBrush || visibleSize<0)
            {
                compactBrush=compact;
                bar.anchoredPosition=new Vector2(compact?-266:-409,0);
                label.rectTransform.anchoredPosition=compact?new Vector2(-88,16):new Vector2(-272,0);
                portUI.vineBrushStrength.rectTransform.anchoredPosition=compact?new Vector2(-88,-16):new Vector2(76,0);
                ((RectTransform)portUI.vineRadius.transform).anchoredPosition=compact?new Vector2(67,16):new Vector2(-104,0);
                ((RectTransform)portUI.vineStrength.transform).anchoredPosition=compact?new Vector2(67,-16):new Vector2(231,0);
            }
            if(visibleSize==BrushSize && visibleStrength==BrushStrength)return;
            visibleSize=BrushSize;visibleStrength=BrushStrength;
            label.text=$"半径  {BrushSize:0.00} m";
            portUI.vineBrushStrength.text=$"浓度  {BrushStrength}%";
            portUI.vineRadius.SetValueWithoutNotify(BrushSize);
            portUI.vineStrength.SetValueWithoutNotify(BrushStrength);
        }
        float visibleSize=-1;
        int visibleStrength=-1;
        bool compactBrush;
        VineBrush vineBrush;
        Transform brushRoot;
        readonly System.Collections.Generic.List<Vector3> brushDots=new();
        readonly System.Collections.Generic.List<Vector3> coreDots=new();

        Transform VineRoot(string id)
        {
            if(!TryGetNodeObject(id,out var holder))return null;
            var plant=holder.GetComponentInChildren<ClimbingVine>(true);
            return plant ? plant.transform : null;
        }

        void ToggleVineTool(ItemNode plant,bool feed)
        {
            if(vineToolId!=null && fertilizing==feed){EndVineTool();return;}
            if(!feed && plant.Get<ClimbingVinePart>().samples.Count<2){status.text="还是幼苗，先施肥";return;}
            objectDetails=detailed=false;
            objectRevision=-1;
            vineToolId=plant.id;
            fertilizing=feed;
            showBrush=false;
            status.text=(feed?"点击幼苗或附近表面施肥":"点击剪去圈内藤条")+(IslandPointer.Mobile?"，再点工具收起":"，右键收起");
        }

        // Only a completed click from the orbit camera can dismiss the tool.
        internal bool TryDismissVineBrush()
        {
            if(!editing || vineToolId==null)return false;
            EndVineTool();
            return true;
        }
        void EndVineTool()
        {
            vineToolId=null;
            showBrush=false;
            objectRevision=-1;signature=-1;
            hintUntil=0;
            status.text="";
            Refresh();
        }

        void ApplyVineBrush()
        {
            var id=vineToolId;
            var root=VineRoot(id);
            if(!root || brushRoot!=root || id!=SelectedId)return;
            var part=((ItemNode)Session.Document.Find(id)).Get<ClimbingVinePart>();
            var next=(ClimbingVinePart)part.Copy();
            bool changed=fertilizing ? VineGrowth.Feed(root,next,vineBrush) : vineBrush.Trim(next);
            if(!changed)
            {
                status.text=fertilizing?"请圈住幼苗或藤条，朝有空间的一侧施肥":"圈内没有可剪的藤条";
                return;
            }
            // The pot's pose, attachments, cost and colliders are unchanged.
            // Use the normal history transaction but rebuild only its living mesh.
            changingCanopy=id;
            try
            {
                Session.WithUpdateScope(id,()=>Session.Execute(fertilizing?"三角梅施肥":"修剪三角梅",doc=>{
                    var saved=((ItemNode)doc.Find(id)).Get<ClimbingVinePart>();
                    saved.seed=next.seed;
                    saved.samples=next.samples;
                }));
            }
            finally{changingCanopy=null;}
            status.text="";
        }

        bool UpdateVineTool()
        {
            if(vineToolId==null)return false;
            showBrush=false;
            var mouse=IslandPointer.current;
            var keyboard=Keyboard.current;
            if(vineToolId!=SelectedId || vineToolId!=objectPageId ||
               keyboard?.escapeKey.wasPressedThisFrame==true)
            {EndVineTool();return true;}
            if(mouse==null || mouse.rightButton.isPressed || mouse.middleButton.isPressed)return true;
            if(keyboard!=null && HandleHistoryShortcut(keyboard))return true;
            if(keyboard?.leftBracketKey.wasPressedThisFrame==true)ResizeVineBrush(-1);
            if(keyboard?.rightBracketKey.wasPressedThisFrame==true)ResizeVineBrush(1);
            var data=(Session.Document.Find(vineToolId) as ItemNode)?.Get<ClimbingVinePart>();
            var root=VineRoot(vineToolId);
            if(!root || data==null || (!fertilizing && data.samples.Count<2)){EndVineTool();return true;}
            if(IslandPointer.OverUI)return true;
            if(root!=brushRoot)
            {
                brushRoot=root;
                vineBrush=new VineBrush(root);
            }
            if(!vineBrush.Aim(sceneCamera,mouse.position.ReadValue(),data,fertilizing,BrushSize,BrushStrength*.01f))return true;
            showBrush=true;
            PreviewVineBrush();
            if(mouse.leftButton.wasPressedThisFrame && BrushStrength>0)Dispatch(ApplyVineBrush);
            return true;
        }

        void PreviewVineBrush()
        {
            brushDots.Clear();
            coreDots.Clear();
            var n=vineBrush.Normal;
            var center=vineBrush.Center;
            var axis=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized;
            var other=Vector3.Cross(n,axis);
            var eye=sceneCamera.transform.position;
            for(int i=0;i<64;i++)
            {
                float angle=i*Mathf.PI/32;
                var dir=(axis*Mathf.Cos(angle)+other*Mathf.Sin(angle))*vineBrush.Radius;
                var p=center+dir;
                float visibleRadius=1;
                if(!vineBrush.Open(center,p))
                {
                    float lo=0,hi=1;
                    for(int j=0;j<5;j++)
                    {
                        float mid=(lo+hi)*.5f;
                        if(vineBrush.Open(center,center+dir*mid))lo=mid;else hi=mid;
                    }
                    p=center+dir*lo;
                    visibleRadius=lo;
                }
                if((i&3)==0 && visibleRadius>.55f && vineBrush.Open(eye,center+dir*.5f))
                    coreDots.Add(center+dir*.5f);
                if(vineBrush.Open(eye,p))brushDots.Add(p);
            }
        }

        void DrawVineBrush()
        {
            if(!editing || vineToolId==null || !showBrush || Event.current.type!=EventType.Repaint)return;
            var color=fertilizing?new Color(.57f,1,.38f):new Color(1,.46f,.21f);
            var old=GUI.color;
            GUI.color=new Color(color.r,color.g,color.b,.72f);
            foreach(var p in coreDots)
            {
                var point=sceneCamera.WorldToScreenPoint(p);
                if(point.z>0)GUI.DrawTexture(new Rect(point.x-1.5f,Screen.height-point.y-1.5f,3,3),CurveScreenHandles.Dot);
            }
            foreach(var p in brushDots)
            {
                var point=sceneCamera.WorldToScreenPoint(p);
                if(point.z<=0)continue;
                GUI.color=new Color(.04f,.09f,.1f,.65f);
                GUI.DrawTexture(new Rect(point.x-3,Screen.height-point.y-3,6,6),CurveScreenHandles.Dot);
                GUI.color=color;
                GUI.DrawTexture(new Rect(point.x-2,Screen.height-point.y-2,4,4),CurveScreenHandles.Dot);
            }
            GUI.color=old;
            CurveScreenHandles.Draw(sceneCamera,vineBrush.Center,color,7,fertilizing);
        }
    }
}
