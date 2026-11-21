using UnityEngine;
namespace CoralBayNext.Presentation
{
    public static class CurveScreenHandles
    {
        static Texture2D dot;
        static Texture2D Dot
        {
            get{if(dot)return dot;const int size=32;dot=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};var colors=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*size*.5f);colors[y*size+x]=new Color(1,1,1,Mathf.Clamp01(size*.5f-d));}dot.SetPixels(colors);dot.Apply();return dot;}
        }
        public static float Distance(Camera camera,Vector3 world,Vector2 pointer){var p=camera.WorldToScreenPoint(world);return p.z>0?Vector2.Distance(pointer,new Vector2(p.x,p.y)):float.PositiveInfinity;}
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
