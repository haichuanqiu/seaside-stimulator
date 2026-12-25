using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlWater
{
    [RequireComponent(typeof(Camera))]
    public sealed class MeadowBrushPlayer : MonoBehaviour
    {
        public IslandMeadowCanvas canvas;
        [Range(.2f, 6)] public float radius = 1.4f;
        [Range(.05f, 1)] public float feather = .72f;
        Camera view;
        Vector3 pivot, previous;
        RaycastHit hit;
        float yaw, pitch = 48, distance = 35;
        bool aiming, drawing, remove, lastErase;
        readonly List<byte[]> undo = new();
        readonly Vector3[] rim = new Vector3[48];
        string savePath;
        bool saveError;
        static readonly Rect Panel = new(12, 12, 290, 128);

        void Start()
        {
            view = GetComponent<Camera>();
            pivot = canvas.garden.bounds.center;
            yaw = transform.eulerAngles.y;
            PlaceCamera();
            savePath = Path.Combine(Application.persistentDataPath, "pearltide-meadow-v1.bin");
            if (File.Exists(savePath))
            {
                try
                {
                    byte[] mask = File.ReadAllBytes(savePath);
                    if (mask.Length == IslandMeadowCanvas.Size * IslandMeadowCanvas.Size) canvas.RestoreMask(mask);
                }
                catch (IOException e) { Debug.LogWarning(e.Message, this); }
            }
        }

        void PlaceCamera()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
        }

        void Save()
        {
            try
            {
                string temp = savePath + ".tmp";
                File.WriteAllBytes(temp, canvas.CopyMask());
                if (File.Exists(savePath)) File.Replace(temp, savePath, null);
                else File.Move(temp, savePath);
                saveError = false;
            }
            catch (System.Exception e) { saveError = true; Debug.LogWarning("Meadow save: " + e.Message, this); }
        }

        void EndStroke()
        {
            if (!drawing) return;
            drawing = false;
            Save();
        }

        void OnDisable() => EndStroke();
        void OnApplicationFocus(bool focused) { if (!focused) EndStroke(); }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Application.isFocused) return;
            var keys = Keyboard.current;
            if (keys != null)
            {
                if ((keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed) && keys.zKey.wasPressedThisFrame && undo.Count > 0)
                {
                    drawing = false;
                    canvas.RestoreMask(undo[undo.Count - 1]);
                    undo.RemoveAt(undo.Count - 1);
                    Save();
                    return;
                }
                Vector3 move = new((keys.dKey.isPressed ? 1 : 0)-(keys.aKey.isPressed ? 1 : 0), 0,
                    (keys.wKey.isPressed ? 1 : 0)-(keys.sKey.isPressed ? 1 : 0));
                pivot += Quaternion.Euler(0,yaw,0) * Vector3.ClampMagnitude(move,1) * (distance*.55f*Time.unscaledDeltaTime);
                var uv = canvas.UV(pivot);
                var local = canvas.transform.InverseTransformPoint(pivot);
                local.x = 2*Mathf.Clamp01(uv.x)-1; local.z = 2*Mathf.Clamp01(uv.y)-1;
                pivot = canvas.transform.TransformPoint(local);
            }
            Vector2 pixel = mouse.position.ReadValue();
            bool inView = view.pixelRect.Contains(pixel) && !Panel.Contains(new Vector2(pixel.x, Screen.height-pixel.y));
            if (inView && mouse.middleButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                yaw += .22f*delta.x;
                pitch = Mathf.Clamp(pitch-.18f*delta.y,20,85);
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (inView && scroll != 0)
                distance = Mathf.Clamp(distance * Mathf.Exp(-Mathf.Sign(scroll)*.105f), 5, 85);
            PlaceCamera();

            aiming = inView && canvas.Hit(view.ScreenPointToRay(pixel),out hit);
            if (aiming)
            {
                var uv = canvas.UV(hit.point);
                aiming = uv.x>0 && uv.x<1 && uv.y>0 && uv.y<1;
            }
            remove = mouse.rightButton.isPressed || (keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed));
            if (!aiming || mouse.middleButton.isPressed || !(mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            { EndStroke(); return; }
            if (drawing && remove!=lastErase) EndStroke();
            if (!drawing)
            {
                if(undo.Count==16) undo.RemoveAt(0);
                undo.Add(canvas.BeginStroke());
                previous=hit.point; drawing=true; lastErase=remove;
            }
            canvas.Stroke(previous, hit.point, radius, feather, remove);
            previous=hit.point;
        }

        void OnGUI()
        {
            GUILayout.BeginArea(Panel, GUI.skin.box);
            GUILayout.Label("Left: paint    Right: erase    Ctrl+Z: undo");
            GUILayout.Label("WASD: pan    Wheel: zoom    MMB: orbit");
            GUILayout.Label("Radius   " + radius.ToString("0.0") + " m");
            radius=GUILayout.HorizontalSlider(radius,.2f,6);
            GUILayout.Label(saveError ? "Save failed - see Console" : "Feather   " + feather.ToString("P0"));
            feather=GUILayout.HorizontalSlider(feather,.05f,1);
            GUILayout.EndArea();
            if (!aiming || Event.current.type!=EventType.Repaint) return;
            DrawRing(radius,remove ? new Color(1,.48f,.32f) : new Color(.78f,1,.55f));
            if (feather<.98f) DrawRing(radius*(1-feather),new Color(1,1,1,.52f));
        }

        void DrawRing(float size, Color color)
        {
            for(int i=0;i<rim.Length;i++)
            {
                float angle=i*(2*Mathf.PI/rim.Length);
                Vector3 point=hit.point+new Vector3(Mathf.Cos(angle)*size,0,Mathf.Sin(angle)*size);
                point.y -= Vector3.Dot(point-hit.point,hit.normal)/Mathf.Max(.15f,hit.normal.y);
                var screen=view.WorldToScreenPoint(point);
                if(screen.z<=0) return;
                rim[i]=new Vector3(screen.x,Screen.height-screen.y,0);
            }
            var oldColor=GUI.color; var matrix=GUI.matrix;
            GUI.color=color;
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 a=rim[i], line=rim[(i+1)%rim.Length]-rim[i];
                GUIUtility.RotateAroundPivot(Mathf.Atan2(line.y,line.x)*Mathf.Rad2Deg,a);
                GUI.DrawTexture(new Rect(a.x,a.y,line.magnitude+1,1.6f),Texture2D.whiteTexture);
                GUI.matrix=matrix;
            }
            GUI.color=oldColor;
        }
    }
}
