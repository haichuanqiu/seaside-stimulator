using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal interface IBrushWorkspace
    {
        Camera Camera { get; }
        BuildingSession Session { get; }
        LocalViewEdit LocalEdit { get; }
        string Selection { get; }
        string Page { get; }
        bool Editing { get; }
        string Message { set; }
        bool TryGetNodeObject(string id, out GameObject root);
        bool HandleHistoryShortcut(Keyboard keyboard, bool editingControls = false);
        void Execute(System.Action edit);
        void SetBrushMode(bool active);
        void ShowBrush(bool active, float radius, int strength);
    }

    internal sealed class BuildVinesController
    {
        readonly IBrushWorkspace workspace;
        internal BuildVinesController(IBrushWorkspace workspace) => this.workspace = workspace;

        string vineToolId;
        bool fertilizing,showBrush;
        // Separate tool preferences, deliberately outside the island's building data.
        float feedRadiusMetres=VineBrush.FeedRadius,trimRadiusMetres=VineBrush.TrimRadius;
        int feedStrength=100,trimStrength=100;
        float BrushSize=>fertilizing?feedRadiusMetres:trimRadiusMetres;
        int BrushStrength=>fertilizing?feedStrength:trimStrength;
        VineBrush vineBrush;
        readonly System.Collections.Generic.List<Vector3> brushDots=new();
        readonly System.Collections.Generic.List<Vector3> coreDots=new();

        internal bool Active => vineToolId != null;
        internal bool Feeding => Active && fertilizing;
        internal void Clear()
        {
            vineToolId = null;
            brushRoot = null;
            showBrush = false;
            brushDots.Clear();
            coreDots.Clear();
        }

        void ResizeVineBrush(int delta)=>SetVineRadius(BrushSize+.1f*delta);
        internal void SetVineRadius(float value)
        {
            if(vineToolId==null)return;
            float size=Mathf.Round(Mathf.Clamp(value,.2f,3)*100)*.01f;
            if(fertilizing)feedRadiusMetres=size;else trimRadiusMetres=size;
            DisplayVineSize();
        }
        internal void SetVineStrength(float value)
        {
            if(vineToolId==null)return;
            int strength=Mathf.Clamp(Mathf.RoundToInt(value),0,100);
            if(fertilizing)feedStrength=strength;else trimStrength=strength;
            DisplayVineSize();
        }
        internal void DisplayVineSize() => workspace.ShowBrush(Active, BrushSize, BrushStrength);
        Transform brushRoot;

        internal Transform VineRoot(string id)
        {
            if(!workspace.TryGetNodeObject(id,out var holder))return null;
            var plant=holder.GetComponentInChildren<ClimbingVine>(true);
            return plant ? plant.transform : null;
        }

        internal void ToggleVineTool(ItemNode plant,bool feed)
        {
            if(vineToolId!=null && fertilizing==feed){EndVineTool();return;}
            if(!feed && plant.Get<ClimbingVinePart>().samples.Count<2){workspace.Message="还是幼苗，先施肥";return;}
            workspace.SetBrushMode(true);
            vineToolId=plant.id;
            fertilizing=feed;
            showBrush=false;
            workspace.Message=string.Empty;
        }
        internal void EndVineTool()
        {
            Clear();
            workspace.SetBrushMode(false);
        }

        void ApplyVineBrush()
        {
            var id=vineToolId;
            var root=VineRoot(id);
            if(!root || brushRoot!=root || id!=workspace.Selection)return;
            var part=((ItemNode)workspace.Session.Document.Find(id)).Get<ClimbingVinePart>();
            var next=(ClimbingVinePart)part.Copy();
            bool changed=fertilizing ? VineGrowth.Feed(root,next,vineBrush) : vineBrush.Trim(next);
            if(!changed)
            {
                workspace.Message=fertilizing?"请圈住幼苗或藤条，朝有空间的一侧施肥":"圈内没有可剪的藤条";
                return;
            }
            // The pot's pose, attachments, cost and colliders are unchanged.
            // Use the normal history transaction but rebuild only its living mesh.
            var session = workspace.Session;
            workspace.LocalEdit.Execute(session, id, () =>
                session.Execute(fertilizing ? "三角梅施肥" : "修剪三角梅", doc =>
                {
                    var saved = ((ItemNode)doc.Find(id)).Get<ClimbingVinePart>();
                    saved.seed = next.seed;
                    saved.samples = next.samples;
                }),
                () =>
                {
                    if (!root || !root.TryGetComponent<ClimbingVine>(out var vine) ||
                        session.Document.Find(id) is not ItemNode plant) return false;
                    vine.ApplyBrush(plant, fertilizing, vineBrush);
                    return true;
                });
            workspace.Message="";
        }

        internal bool UpdateVineTool()
        {
            if(vineToolId==null)return false;
            showBrush=false;
            var mouse=IslandPointer.current;
            var keyboard=Keyboard.current;
            if(vineToolId!=workspace.Selection || vineToolId!=workspace.Page ||
               keyboard?.escapeKey.wasPressedThisFrame==true)
            {EndVineTool();return true;}
            if(mouse==null || mouse.rightButton.isPressed || mouse.middleButton.isPressed)return true;
            if(keyboard!=null && workspace.HandleHistoryShortcut(keyboard))return true;
            if(keyboard?.leftBracketKey.wasPressedThisFrame==true)ResizeVineBrush(-1);
            if(keyboard?.rightBracketKey.wasPressedThisFrame==true)ResizeVineBrush(1);
            var data=(workspace.Session.Document.Find(vineToolId) as ItemNode)?.Get<ClimbingVinePart>();
            var root=VineRoot(vineToolId);
            if(!root || data==null || (!fertilizing && data.samples.Count<2)){EndVineTool();return true;}
            if(IslandPointer.OverUI)return true;
            if(root!=brushRoot)
            {
                brushRoot=root;
                vineBrush=new VineBrush(root);
            }
            if(!vineBrush.Aim(workspace.Camera,mouse.position.ReadValue(),data,fertilizing,BrushSize,BrushStrength*.01f))return true;
            showBrush=true;
            PreviewVineBrush();
            if(mouse.leftButton.wasPressedThisFrame && BrushStrength>0)workspace.Execute(ApplyVineBrush);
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
            var eye=workspace.Camera.transform.position;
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

        internal void DrawVineBrush()
        {
            if(!workspace.Editing || vineToolId==null || !showBrush || Event.current.type!=EventType.Repaint)return;
            var color=fertilizing?new Color(.57f,1,.38f):new Color(1,.46f,.21f);
            var old=GUI.color;
            GUI.color=new Color(color.r,color.g,color.b,.72f);
            foreach(var p in coreDots)
            {
                var point=workspace.Camera.WorldToScreenPoint(p);
                if(point.z>0)GUI.DrawTexture(new Rect(point.x-1.5f,Screen.height-point.y-1.5f,3,3),CurveScreenHandles.Dot);
            }
            foreach(var p in brushDots)
            {
                var point=workspace.Camera.WorldToScreenPoint(p);
                if(point.z<=0)continue;
                GUI.color=new Color(.04f,.09f,.1f,.65f);
                GUI.DrawTexture(new Rect(point.x-3,Screen.height-point.y-3,6,6),CurveScreenHandles.Dot);
                GUI.color=color;
                GUI.DrawTexture(new Rect(point.x-2,Screen.height-point.y-2,4,4),CurveScreenHandles.Dot);
            }
            GUI.color=old;
            CurveScreenHandles.Draw(workspace.Camera,vineBrush.Center,color,7,fertilizing);
        }
    }
}
