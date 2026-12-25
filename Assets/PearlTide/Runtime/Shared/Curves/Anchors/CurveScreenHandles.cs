using UnityEngine;
namespace PearlTide.Presentation
{
    public static class CurveScreenHandles
    {
        internal static bool DeletePressed
        {
            get
            {
                if(UnityEngine.InputSystem.Keyboard.current?.deleteKey.wasPressedThisFrame!=true) return false;
                var focus=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
                return !focus || !focus.TryGetComponent<UnityEngine.UI.InputField>(out var field) || !field.isFocused;
            }
        }
        internal struct HeightDrag
        {
            const float ArrowLift = 9f;
            float startY, unitsPerPixel, amount;
            public bool Active { get; private set; }

            internal bool HitsArrow(Camera camera, Vector3 point, Vector2 pointer)
            {
                var screen = camera.WorldToScreenPoint(point);
                var delta = pointer - (Vector2)screen;
                delta.y -= ArrowLift;
                if (IslandPointer.Mobile)
                    return screen.z>0 && Mathf.Abs(delta.x)<=IslandPointer.HitRadius(16f) && delta.y>=12 && delta.y<=54;
                float scale = Mathf.Lerp(.45f,1f,amount);
                return amount > .05f && screen.z > 0 && Mathf.Abs(delta.x) <= 12*scale &&
                    delta.y >= Mathf.Max(12,13*scale) && delta.y <= 49*scale;
            }

            public bool Begin(Camera camera, Vector3 point, Vector2 pointer, bool force = false)
            {
                Active = force || HitsArrow(camera,point,pointer);
                if (!Active) return false;
                startY = pointer.y;
                var screen = camera.WorldToScreenPoint(point);
                unitsPerPixel = Vector3.Distance(point, camera.ScreenToWorldPoint(screen + Vector3.up));
                return true;
            }

            public Vector3 Position(Vector3 start, Vector2 pointer) =>
                start + Vector3.up * ((pointer.y - startY) * unitsPerPixel);

            public void DrawGrip(Camera camera, Vector3 point, bool held)
            {
                Draw(camera,point,held);
                var color=held ? Color.white : new Color(.3f,1f,.8f,Mathf.Lerp(.7f,1f,amount));
                CurveScreenHandles.Draw(camera,point,color,Mathf.Lerp(5f,8f,amount));
            }

            public void Draw(Camera camera, Vector3 point, bool held)
            {
                var mouse = IslandPointer.current;

                var p = camera.WorldToScreenPoint(point);
                if (p.z <= 0) return;
                var delta = mouse == null ? new Vector2(1000f,0) : mouse.position.ReadValue() - (Vector2)p;
                delta.y -= Mathf.Clamp(delta.y, 0, 45 + ArrowLift);
                float target = held ? 1f : 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,48,delta.magnitude));
                amount = IslandPointer.Mobile ? 1f : Mathf.MoveTowards(amount,target,Time.unscaledDeltaTime*10f);
                if(amount < .01f) return;
                float y = Screen.height - p.y - ArrowLift;
                var matrix = GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one*Mathf.Lerp(.45f,1f,amount),new Vector2(p.x,y));
                var old = GUI.color;
                GUI.color = held ? new Color(1,1,1,amount) : new Color(1f,.78f,.26f,amount);
                GUI.DrawTexture(new Rect(p.x-2,y-36,4,23),Texture2D.whiteTexture);
                for (int i=0;i<10;i++)
                    GUI.DrawTexture(new Rect(p.x-i*.8f-1,y-45+i,2+i*1.6f,1),Texture2D.whiteTexture);
                GUI.color = old;
                GUI.matrix = matrix;
            }
        }

        // Keep the grip a fixed size on screen, including when the axis points towards the camera.
        static Vector2 ArrowDirection(Camera camera,Vector3 point,Vector3 axis)
        {
            Vector2 direction=camera.WorldToScreenPoint(point+axis.normalized)-camera.WorldToScreenPoint(point);
            return direction.sqrMagnitude>.25f ? direction.normalized : Mathf.Abs(axis.normalized.y)>.5f ? Vector2.up : Vector2.right;
        }
        internal static float ArrowDistance(Camera camera,Vector3 point,Vector3 axis,Vector2 pointer)
        {
            var origin=camera.WorldToScreenPoint(point);
            if(origin.z<=0)return float.PositiveInfinity;
            var delta=pointer-(Vector2)origin;
            var dir=ArrowDirection(camera,point,axis);
            return (delta-dir*Mathf.Clamp(Vector2.Dot(delta,dir),0f,33f)).magnitude;
        }
        internal static void DrawArrow(Camera camera,Vector3 point,Vector3 axis,Color color)
        {
            var screen=camera.WorldToScreenPoint(point);
            if(screen.z<=0)return;
            var dir=ArrowDirection(camera,point,axis);
            var origin=new Vector2(screen.x,Screen.height-screen.y);
            var matrix=GUI.matrix;
            var old=GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(-dir.y,dir.x)*Mathf.Rad2Deg,origin);
            GUI.color=color;
            GUI.DrawTexture(new Rect(origin.x-4,origin.y-4,8,8),Dot);
            GUI.DrawTexture(new Rect(origin.x,origin.y-2,24,4),Texture2D.whiteTexture);
            for(int i=0;i<12;i++)GUI.DrawTexture(new Rect(origin.x+23+i,origin.y-6+i*.5f,1,12-i),Texture2D.whiteTexture);
            GUI.color=old;GUI.matrix=matrix;
        }
        static Texture2D dot;
        internal static Texture2D Dot
        {
            get{if(dot)return dot;const int size=32;dot=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};var colors=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*size*.5f);colors[y*size+x]=new Color(1,1,1,Mathf.Clamp01(size*.5f-d));}dot.SetPixels(colors);dot.Apply();return dot;}
        }
        public static float Distance(Camera camera,Vector3 world,Vector2 pointer){var p=camera.WorldToScreenPoint(world);return p.z>0?Vector2.Distance(pointer,new Vector2(p.x,p.y)):float.PositiveInfinity;}
        internal static float Proximity(Vector2 guiPoint)
        {
            float distance = Vector2.Distance(Event.current.mousePosition, guiPoint);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 85f, distance));
        }

        internal static void DrawOnApproach(Camera camera, Vector3 world, Color color, float radius, bool active)
        {
            var point = camera.WorldToScreenPoint(world);
            if (point.z <= 0f) return;
            float amount = active ? 1f : Proximity(new Vector2(point.x, Screen.height - point.y));
            if (amount <= 0f) return;
            color.a *= amount;
            Draw(camera, world, color, radius * Mathf.Lerp(.55f, 1f, amount));
        }
        public static void Draw(Camera camera,Vector3 world,Color color,float radius,bool plus=false)
        {
            var p=camera.WorldToScreenPoint(world);if(p.z<=0)return;float y=Screen.height-p.y;var old=GUI.color;
            GUI.color=new Color(.04f,.09f,.1f,.95f * color.a);GUI.DrawTexture(new Rect(p.x-radius-3,y-radius-3,(radius+3)*2,(radius+3)*2),Dot);
            GUI.color=color;GUI.DrawTexture(new Rect(p.x-radius,y-radius,radius*2,radius*2),Dot);
            if (plus)
            {
                GUI.color = new Color(.04f, .09f, .1f, color.a);
                float arm = radius * .48f;
                float stroke = Mathf.Max(1f, radius * .16f);
                GUI.DrawTexture(new Rect(p.x - arm, y - stroke * .5f, arm * 2f, stroke), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(p.x - stroke * .5f, y - arm, stroke, arm * 2f), Texture2D.whiteTexture);
            }
            GUI.color=old;
        }
    }
}
