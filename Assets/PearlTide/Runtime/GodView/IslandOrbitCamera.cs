
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
     [RequireComponent(typeof(Camera))]
     public sealed class IslandOrbitCamera : MonoBehaviour
     {
          [Header("Rotation Settings")]
          [SerializeField, Min(0f)]
          private float horizontalRotateSensitivity = 0.25f;

          [SerializeField, Min(0f)]
          private float verticalRotateSensitivity = 0.2f;

          private const float minPitch = -89f;

          private const float maxPitch = 89f;

          [Header("Zoom Settings")]
          [SerializeField, Min(0f)]
          private float zoomSensitivity = 0.07f;

          [SerializeField, Min(0.01f)]
          private float minDistance = 8f;

          [SerializeField, Min(0.01f)]
          private float maxDistance = 1000f;

          [Header("Pan Settings")]
          [SerializeField, Min(0f)]
          private float panSensitivity = 0.28f;

          [Header("Camera Smoothing")]
          [SerializeField, Min(0f)]
          private float cameraSmoothSpeed = 7f;

          [Header("Mouse Drag Settings")]
          [SerializeField, Min(0f)]
          private float dragThreshold = 4f;

          private IslandController controller;

          private Vector3 target;
          private Vector3 cameraLook;

          private float distance;
          private float yaw;
          private float pitch;

          private bool active;
          private bool cameraReady;
          private bool rightHeld;
          private bool rightDragged;
          private bool rightScrolled;

          private Vector2 rightStart;
          private Vector3? selectionPivot;
          internal float RightDragThreshold => dragThreshold;
          public event System.Action<Vector2> SceneContextClicked;

          private void OnValidate()
          {
               
               maxDistance = Mathf.Max(minDistance, maxDistance);
          }

          private void Start()
          {
               controller = IslandController.Instance;

               if (!controller)
               {
                    Debug.LogError(
                        "IslandOrbitCamera requires an IslandController.",
                        this
                    );
                    return;
               }

               controller.IslandOpened += OnOpened;
               controller.IslandClosed += OnClosed;

               if (controller.CurrentIsland)
               {
                    OnOpened(
                        controller.CurrentIsland,
                        controller.world.EnvironmentTransform
                    );
               }
          }

          private void OnDestroy()
          {
               if (controller)
               {
                    controller.IslandOpened -= OnOpened;
                    controller.IslandClosed -= OnClosed;
               }
          }

          private void OnOpened(
              ArrivalIslandDefinition definition,
              Transform environment
          )
          {
               target = environment.TransformPoint(definition.islandId==PearlTide.Life.IslandLife.FirstIsland ? definition.walkArrivalPoint : definition.viewTarget);

               distance = Mathf.Clamp(
                   definition.viewDistance,
                   minDistance,
                   maxDistance
               );

               yaw = definition.viewYaw;

               pitch = Mathf.Clamp(
                   definition.viewPitch,
                   minPitch,
                   maxPitch
               );

               active = true;
               cameraReady = false;
               rightHeld = false;
               rightDragged = false;

               Apply();
          }

          internal void AdoptRoamingView(Vector3 position,Quaternion rotation,Vector3 actor)
          {
               var angles=rotation.eulerAngles;
               yaw=angles.y;
               pitch=Mathf.Clamp(Mathf.DeltaAngle(0,angles.x),minPitch,maxPitch);
               distance=Mathf.Clamp(Vector3.Distance(position,actor),minDistance,maxDistance);
               target=cameraLook=position+Quaternion.Euler(pitch,yaw,0)*Vector3.forward*distance;
               selectionPivot=null;
               rightHeld=rightDragged=rightScrolled=false;
               active=cameraReady=true;
               transform.SetPositionAndRotation(position,rotation);
          }

          private void OnClosed()
          {
               active = false;
               rightHeld = false;
               rightDragged = false;
          }

          HouseRoomConnectivity ceiling;
          Light ceilingFill;
          Vector3 previousPosition;
          Quaternion previousRotation;
          float previousFov,ceilingYaw,ceilingPitch;
          bool lookingUp;
          Vector3 transitionStart,ceilingEye;
          Quaternion transitionRotation;
          float transitionFov,progress;
          int ceilingLevel;
          bool returning,shown;
          void StartFlight()
          {
               transitionStart=transform.position;
               transitionRotation=transform.rotation;
               transitionFov=GetComponent<Camera>().fieldOfView;
               progress=0;
               rightHeld=false;
          }
          internal bool BeginCeiling(HouseRoomConnectivity house,int level)
          {
               if(!house.CeilingView(level,out var eye,out ceilingYaw))return false;
               if(!returning && !lookingUp)
               {
                    previousPosition=transform.position;
                    previousRotation=transform.rotation;
                    previousFov=GetComponent<Camera>().fieldOfView;
               }
               if(lookingUp)EndCeiling();
               StartFlight();
               returning=shown=false;
               ceilingEye=eye;
               ceilingLevel=level;
               ceilingPitch=-48;
               ceilingFill=new GameObject("Ceiling material preview light"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Light>();
               ceilingFill.type=LightType.Point;
               ceilingFill.shadows=LightShadows.None;
               ceilingFill.transform.position=eye;
               ceilingFill.range=12f;
               ceilingFill.intensity=0;
               rightHeld=false;
               ceiling=house;
               lookingUp=true;
               return true;
          }
          internal void EndCeiling()
          {
               if(!lookingUp)return;
               if(ceilingFill)
               {
                    ceilingFill.enabled=false;
                    Destroy(ceilingFill.gameObject);
               }
               if(ceiling)ceiling.PreviewCeiling(-1);
               ceiling=null;
               lookingUp=rightHeld=false;
               StartFlight();
               returning=true;
          }
          void OnDisable()
          {
               EndCeiling();
               if(!returning)return;
               returning=false;
               GetComponent<Camera>().fieldOfView=previousFov;
               transform.SetPositionAndRotation(previousPosition,previousRotation);
          }
          void Flight()
          {
               progress=Mathf.Min(1,progress+Time.unscaledDeltaTime/(returning?.86f:1.04f));
               // Finish most of the approach before tilting up. Reverse the timing on exit.
               float phase=returning?1-progress:progress;
               float t=Mathf.SmoothStep(0,1,phase/.64f);
               float tilt=Mathf.SmoothStep(0,1,(phase-.50f)/.50f);
               if(returning){t=1-t;tilt=1-tilt;}
               var rotation=returning?previousRotation:Quaternion.Euler(ceilingPitch,ceilingYaw,0);
               transform.SetPositionAndRotation(Vector3.Lerp(transitionStart,returning?previousPosition:ceilingEye,t),
                    Quaternion.Slerp(transitionRotation,rotation,tilt));
               GetComponent<Camera>().fieldOfView=Mathf.Lerp(transitionFov,returning?previousFov:68,tilt);
               if(returning){if(progress>=1)returning=false;return;}
               if(!ceiling){EndCeiling();return;}
               ceilingFill.intensity=10*Mathf.SmoothStep(0,1,(progress-.45f)/.55f);
               if(!shown && t>.89f){ceiling.PreviewCeiling(ceilingLevel);shown=true;}
          }
          void LookAtCeiling()
          {
               if(!ceiling){EndCeiling();return;}
               var mouse=IslandPointer.current;
               if(mouse==null)return;
               bool overUI=IslandPointer.OverUI;
               if(mouse.rightButton.wasPressedThisFrame)rightHeld=!overUI;
               if(!mouse.rightButton.isPressed)rightHeld=false;
               if(rightHeld || IslandPointer.Mobile)
               {
                    var delta=IslandPointer.Mobile ? mouse.orbit : mouse.delta.ReadValue();
                    ceilingYaw+=delta.x*horizontalRotateSensitivity;
                    ceilingPitch=Mathf.Clamp(ceilingPitch-delta.y*verticalRotateSensitivity,-89,-12);
                    transform.rotation=Quaternion.Euler(ceilingPitch,ceilingYaw,0);
               }
               float scroll=mouse.scroll.ReadValue().y;
               if(IslandPointer.Mobile && mouse.pinch!=0)
               {
                    var camera=GetComponent<Camera>();
                    camera.fieldOfView=Mathf.Clamp(camera.fieldOfView*Mathf.Exp(-mouse.pinch),28,86);
               }
               if(!overUI && scroll!=0)
               {
                    var camera=GetComponent<Camera>();
                    camera.fieldOfView=Mathf.Clamp(camera.fieldOfView-Mathf.Sign(scroll)*4,28,86);
               }
          }

          private void LateUpdate()
          {
               if(returning || (lookingUp && progress<1)){Flight();return;}
               if(lookingUp){LookAtCeiling();return;}
               if (!active)
                    return;

               HandleMouse();
               HandleKeyboard();
               var editor=controller.world.buildingEditor;
               if(editor && editor.IsEditing && editor.ShoreLimit!=null)target=editor.ShoreLimit(target);

               Apply();
          }

          private void HandleMouse()
          {
               var mouse = IslandPointer.current;

               if (mouse == null)
                    return;

               if (IslandPointer.Mobile)
               {
                    rightHeld=rightDragged=false;
                    if(TouchOverlay.Current is { } touch)
                        target+=Quaternion.Euler(0,yaw,0)*touch.Movement*(distance*.62f*Time.unscaledDeltaTime);
                    if (mouse.orbit!=Vector2.zero) Orbit(mouse.orbit,CurrentSelectionPivot());
                    if (mouse.pinch!=0) Zoom(mouse.pinch*120f/Mathf.Max(.001f,zoomSensitivity),CurrentSelectionPivot());
                    if (mouse.pan!=Vector2.zero)
                    {
                         float scale=distance*2f*Mathf.Tan(GetComponent<Camera>().fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,Screen.height);
                         target-=Quaternion.Euler(0,yaw,0)*new Vector3(mouse.pan.x,0,mouse.pan.y)*scale;
                    }
                    return;
               }
               bool overUI = IslandPointer.OverUI;

               Vector2 position = mouse.position.ReadValue();

               if (mouse.rightButton.wasPressedThisFrame)
               {
                    rightHeld = !overUI;
                    rightDragged = false;
                    rightScrolled = false;
                    rightStart = position;
               }

               if (rightHeld && mouse.rightButton.isPressed)
               {
                    if (!rightDragged && !overUI && (position - rightStart).sqrMagnitude >
                        dragThreshold * dragThreshold)
                    {
                         rightDragged = true;
                         selectionPivot = CurrentSelectionPivot();
                    }

                    if (rightDragged) Orbit(mouse.delta.ReadValue(),selectionPivot);
               }

               float scroll = overUI ? 0f : mouse.scroll.ReadValue().y;
               if (scroll != 0f)
               {
                    if (rightHeld) rightScrolled = true;
                    Zoom(scroll, CurrentSelectionPivot());
               }
               if (mouse.rightButton.wasReleasedThisFrame)
               {
                    if (rightHeld && !rightDragged && !rightScrolled && !overUI && (position-rightStart).sqrMagnitude <= dragThreshold*dragThreshold)
                    {
                         var editor = controller.world.buildingEditor;
                         if (!editor || (!editor.TryDismissVineBrush() && !editor.TryEditPathCorner(rightStart,position) && !editor.TrySnapRotation()))
                              SceneContextClicked?.Invoke(position);
                    }
                    rightHeld = false;
                    rightDragged = false;
               }

          }

          void Orbit(Vector2 delta,Vector3? pivot)
          {
               var previous=Quaternion.Euler(pitch,yaw,0);
               yaw+=delta.x*horizontalRotateSensitivity;
               pitch=Mathf.Clamp(pitch-delta.y*verticalRotateSensitivity,minPitch,maxPitch);
               if (pivot.HasValue)
                   target=pivot.Value+Quaternion.Euler(pitch,yaw,0)*Quaternion.Inverse(previous)*(target-pivot.Value);
          }

          private Vector3? CurrentSelectionPivot()
          {
               var editor = controller.world.buildingEditor;
               return editor && editor.TryGetOrbitPivot(out var pivot) ? pivot : (Vector3?)null;
          }

          internal void FrameExhibit(Bounds bounds, float angle, float elevation, float coveredLeft=0f)
          {
               EndCeiling();
               returning = false;
               minDistance = .28f;
               yaw = angle;
               pitch = elevation;
               rightHeld = rightDragged = cameraReady = false;
               selectionPivot = null;
               active = true;
               FitBounds(bounds, 0f);
               if(coveredLeft>0)
               {
                    var camera=GetComponent<Camera>();
                    distance=Mathf.Min(maxDistance,distance/(1-coveredLeft));
                    float halfWidth=distance*Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad)*camera.aspect;
                    target-=Quaternion.Euler(pitch,yaw,0)*Vector3.right*(halfWidth*coveredLeft);
               }
               Apply();
          }

          internal void FrameFloor(Bounds bounds,bool showcase=false)
          {
               pitch = showcase ? 53f : Mathf.Clamp(pitch, 35f, 65f);
               FitBounds(bounds, .062f);
          }

          void FitBounds(Bounds bounds,float offset)
          {
               var camera = GetComponent<Camera>();
               var inverse = Quaternion.Inverse(Quaternion.Euler(pitch, yaw, 0f));
               float vertical = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
               float horizontal = vertical * camera.aspect;
               float required = minDistance;
               for (int i = 0; i < 8; i++)
               {
                    var signs = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    var corner = inverse * Vector3.Scale(bounds.extents, signs);
                    float fit = Mathf.Max(Mathf.Abs(corner.x) / horizontal, Mathf.Abs(corner.y) / vertical);
                    required = Mathf.Max(required, 1.25f * fit - corner.z, camera.nearClipPlane - corner.z);
               }
               target = bounds.center - Quaternion.Euler(pitch,yaw,0)*Vector3.up*(required*offset);
               distance = Mathf.Clamp(required, minDistance, maxDistance);
          }

          private void Zoom(float scroll, Vector3? pivot)
          {
               float factor = Mathf.Exp(-scroll / 120f * zoomSensitivity);
               if (!pivot.HasValue)
               {
                    distance = Mathf.Clamp(distance * factor, minDistance, maxDistance);
                    return;
               }

               Vector3 forward = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
               Vector3 offset = target - forward * distance - pivot.Value;
               float radius = offset.magnitude;
               if (radius < 0.0001f) return;

               // Changing selection may put the camera inside or outside the zoom limits.
               // Only limit travel in the requested direction so the first tick never jumps.
               float nextRadius = Mathf.Clamp(radius * factor, Mathf.Min(radius, minDistance), Mathf.Max(radius, maxDistance));
               if (nextRadius == radius) return;

               distance = Mathf.Clamp(nextRadius, minDistance, maxDistance);
               target = pivot.Value + offset * (nextRadius / radius) + forward * distance;
          }

          private void HandleKeyboard()
          {
               var keyboard = Keyboard.current;

               if (keyboard == null)
                    return;

               var focus = EventSystem.current?.currentSelectedGameObject;
               if (focus && focus.TryGetComponent<UnityEngine.UI.InputField>(out var field) && field.isFocused)
                    return;

               Vector3 move = new Vector3(
                   (keyboard.dKey.isPressed ? 1 : 0) -
                   (keyboard.aKey.isPressed ? 1 : 0),

                   (keyboard.pageUpKey.isPressed ? 1 : 0) - (keyboard.pageDownKey.isPressed ? 1 : 0),

                   (keyboard.wKey.isPressed ? 1 : 0) -
                   (keyboard.sKey.isPressed ? 1 : 0)
               );

               target +=
                   Quaternion.Euler(0f, yaw, 0f) *
                   move.normalized *
                   Time.deltaTime *
                   distance *
                   panSensitivity;
          }

          private void Apply()
          {
               Vector3 desired =
                   target +
                   Quaternion.Euler(pitch, yaw, 0f) *
                   new Vector3(0f, 0f, -distance);

               float blend =
                   cameraReady && Application.isPlaying
                       ? 1f - Mathf.Exp(
                           -Time.unscaledDeltaTime * cameraSmoothSpeed
                       )
                       : 1f;

               transform.position = Vector3.Lerp(
                   transform.position,
                   desired,
                   blend
               );

               cameraLook = Vector3.Lerp(
                   cameraReady ? cameraLook : target,
                   target,
                   blend
               );

               transform.LookAt(cameraLook);

               cameraReady = true;
          }
     }
}
