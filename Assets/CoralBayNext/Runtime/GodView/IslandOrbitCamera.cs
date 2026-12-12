
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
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
               target = environment.TransformPoint(definition.viewTarget);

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

          private void OnClosed()
          {
               active = false;
               rightHeld = false;
               rightDragged = false;
          }

          private void LateUpdate()
          {
               if (!active)
                    return;

               HandleMouse();
               HandleKeyboard();

               Apply();
          }

          private void HandleMouse()
          {
               var mouse = Mouse.current;

               if (mouse == null)
                    return;

               bool overUI =
                   EventSystem.current &&
                   EventSystem.current.IsPointerOverGameObject();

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

                    if (rightDragged)
                    {
                         Vector2 delta = mouse.delta.ReadValue();
                         Quaternion previousRotation = Quaternion.Euler(pitch, yaw, 0f);

                         yaw += delta.x * horizontalRotateSensitivity;

                         pitch = Mathf.Clamp(
                             pitch - delta.y * verticalRotateSensitivity,
                             minPitch,
                             maxPitch
                         );
                         if (selectionPivot.HasValue)
                         {
                              // Rotate the look point with the camera to preserve off-center framing.
                              var pivot = selectionPivot.Value;
                              var rotation = Quaternion.Euler(pitch, yaw, 0f) * Quaternion.Inverse(previousRotation);
                              target = pivot + rotation * (target - pivot);
                         }
                    }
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
                         if (!editor || (!editor.TryInsertStairCorner(rightStart,position) && !editor.TrySnapRotation()))
                              SceneContextClicked?.Invoke(position);
                    }
                    rightHeld = false;
                    rightDragged = false;
               }

          }

          private Vector3? CurrentSelectionPivot()
          {
               var editor = controller.world.buildingEditor;
               return editor && editor.TryGetOrbitPivot(out var pivot) ? pivot : (Vector3?)null;
          }

          internal void FrameFloor(Bounds bounds)
          {
               var camera = GetComponent<Camera>();
               pitch = Mathf.Clamp(pitch, 35f, 65f);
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
               target = bounds.center;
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
