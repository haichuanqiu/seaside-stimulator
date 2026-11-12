using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CoralBay.WalkIn {
 [RequireComponent(typeof(CharacterController))]
 public sealed class WalkInPlayer : MonoBehaviour {
  public Camera playerCamera;
  public float interactionRadius = 2.5f;
  public event Action Exited;
  public event Action SlideRideStarted;
  public event Action<float> SlideRideProgress;
  public event Action<float> SlideRideEnded;
  public bool IsActive { get; private set; }
  public bool IsSliding => slide != null;
  public bool IsSwimming { get; private set; }
  public bool IsInSea { get { if(transform.position.y>=WalkInWater.SeaHeight(transform.position,Time.time)-.12f)return false;foreach(var pool in pools)if(pool && pool.Contains(transform.position,out _))return false;return true; } }
  CharacterController character;
  WalkInWater[] pools = Array.Empty<WalkInWater>();
  WalkInSlide slide;
  float slideT, slideSpeed, slideCooldown;
  float slideDistance;
  float yaw, pitch, verticalSpeed, swimMotion;
  float cameraBob, cameraBobVelocity, cameraRoll, cameraRollVelocity;
  Vector2 rawLook;
  InputSettings.UpdateMode previousUpdateMode;
#if UNITY_EDITOR
  InputSettings.EditorInputBehaviorInPlayMode previousEditorInput;
  InputSettings.BackgroundBehavior previousBackground;
#endif
  bool subscribed;
  bool pointerUnlocked;
  bool interactionMenuOpen;

  void Awake() { character = GetComponent<CharacterController>(); }
  public void ConfigureWater(WalkInWater[] surfaces) { pools = surfaces ?? Array.Empty<WalkInWater>(); }
  public void Enter(Transform spawn) {
   if (!character) character = GetComponent<CharacterController>();
   gameObject.layer = 2;
   character.enabled = false;
   character.height = 1.75f; character.radius = .28f; character.center = Vector3.up * .875f;
   character.skinWidth = .025f; character.stepOffset = .34f; character.slopeLimit = 50;
   transform.SetPositionAndRotation(spawn.position, spawn.rotation); character.enabled = true;
   yaw = spawn.eulerAngles.y; pitch = 10; verticalSpeed = swimMotion = 0;
   cameraBob = cameraBobVelocity = cameraRoll = cameraRollVelocity = 0;
   slide = null; IsSwimming = false; IsActive = true;
   playerCamera.fieldOfView = 72; playerCamera.nearClipPlane = .12f; playerCamera.enabled = true;
   interactionMenuOpen=false;EnableLook(); SetPointerUnlocked(false);
   UpdateCamera();
  }
  public void Exit() {
   if (!IsActive) return;
   slide = null; IsActive = false; IsSwimming = false; interactionMenuOpen=false; character.enabled = true; playerCamera.enabled = false;
   DisableLook(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; Exited?.Invoke();
  }
  public void SetPointerUnlocked(bool unlocked){pointerUnlocked=unlocked;rawLook=Vector2.zero;Cursor.lockState=unlocked?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=unlocked;}
  public void SetInteractionMenuOpen(bool open){interactionMenuOpen=open;SetPointerUnlocked(open);}
  public bool BeginSlide(WalkInSlide value) {
   if (!IsActive || slide || !value || value.PointCount < 2 || Time.time < slideCooldown) return false;
   slide = value; slideT = 0; slideSpeed = 2; character.enabled = false;
   transform.position = slide.PointAt(0); verticalSpeed = 0;
   slideDistance=0;SlideRideStarted?.Invoke();
   var direction = slide.Tangent(0); yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg; pitch = 18;
   return true;
  }
  void Update() {
   if (!IsActive) return;
   var keyboard = Keyboard.current; var mouse = Mouse.current;
   if (keyboard == null || mouse == null) return;
   if (keyboard.escapeKey.wasPressedThisFrame) { Exit(); return; }
   if (!Application.isFocused) { rawLook = Vector2.zero; return; }
   if(interactionMenuOpen){rawLook=Vector2.zero;return;}
   if(keyboard.tabKey.wasPressedThisFrame)SetPointerUnlocked(!pointerUnlocked);
   if(pointerUnlocked){rawLook=Vector2.zero;return;}
   if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
   var delta = rawLook.sqrMagnitude > .0001f ? rawLook : mouse.delta.ReadValue(); rawLook = Vector2.zero;
   yaw += delta.x * .12f; pitch = Mathf.Clamp(pitch - delta.y * .12f, -85, 85);
   float dt = Mathf.Min(Time.deltaTime, .05f);
   if (slide) { AdvanceSlide(dt); UpdateCamera(); return; }
   if (TrySlide(keyboard.fKey.wasPressedThisFrame)) { UpdateCamera(); return; }
   var input = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), 0,
    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
   input = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(input, 1);
   Move(input, keyboard.leftShiftKey.isPressed, keyboard.spaceKey.isPressed,
    keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed, dt);
   UpdateCamera();
  }
  void Move(Vector3 input, bool run, bool rise, bool dive, float dt) {
   float surface = WalkInWater.SeaHeight(transform.position, Time.time);
   foreach (var pool in pools) if (pool && pool.Contains(transform.position, out float poolSurface)) { surface = poolSurface; break; }
   if (transform.position.y < surface - .12f) {
    if (!IsSwimming) { IsSwimming = true; verticalSpeed = 0; }
    swimMotion = Mathf.MoveTowards(swimMotion, input.magnitude, dt * 2.6f);
    float target = surface - 1.2f;
    float vertical = rise ? 1.65f : dive ? -1.65f : Mathf.Clamp((target - transform.position.y) * 2.2f, -1.1f, 1.1f);
    character.Move((input * 2.45f + Vector3.up * vertical) * dt);
    return;
   }
   swimMotion = Mathf.MoveTowards(swimMotion, 0, dt * 4);
   if (IsSwimming) { IsSwimming = false; verticalSpeed = -2; }
   if (character.isGrounded) { verticalSpeed = -2; if (rise) verticalSpeed = JumpSpeed(); }
   verticalSpeed -= 22 * dt;
   character.Move((input * (run ? 5.5f : 3.2f) + Vector3.up * verticalSpeed) * dt);
  }
  float JumpSpeed() {
   var hits = Physics.SphereCastAll(transform.position + Vector3.up * .28f, .18f, Vector3.down, .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
   Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
   foreach (var hit in hits) {
    if (hit.normal.y < .5f || hit.transform.IsChildOf(transform)) continue;
    return hit.collider.GetComponentInParent<WalkInBounce>() ? 7.1f : 6.3f;
   }
   return 6.3f;
  }
  bool TrySlide(bool use) {
   if (Time.time < slideCooldown) return false;
   var hits = Physics.OverlapSphere(transform.position, interactionRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
   foreach (var hit in hits) {
    var candidate = hit.GetComponentInParent<WalkInInteractable>();
    if (!candidate) continue;
    if (candidate is WalkInSlide target && !use && Vector3.Distance(transform.position, target.Point(0)) >= .85f) continue;
    if ((use || candidate is WalkInSlide) && candidate.TryInteract(this)) return true;
   }
   return false;
  }
  void AdvanceSlide(float dt) {
   var tangent = slide.Tangent(slideT);
   float slope = -tangent.normalized.y;
   slideSpeed = Mathf.Min(9, slideSpeed + Mathf.Max(1, 9.81f * slope) * dt);
   slideT = Mathf.Min(1, slideT + slideSpeed * dt / Mathf.Max(.1f, tangent.magnitude));
   var previous=transform.position;transform.position = slide.PointAt(slideT);slideDistance+=Vector3.Distance(previous,transform.position);SlideRideProgress?.Invoke(slideDistance);
   if (slideT < 1) return;
   var direction = slide.Tangent(1); direction.y = 0; transform.position += direction.normalized * .65f;
   var completed = slide; slide = null; character.enabled = true; verticalSpeed = -2; slideCooldown = Time.time + 1.5f;
   SlideRideEnded?.Invoke(slideDistance);
   completed.Complete(this);
  }
  void UpdateCamera() {
   transform.rotation = Quaternion.Euler(0, yaw, 0);
   float bobTarget = 0, rollTarget = 0, pitchBob = 0, sideBob = 0;
   if (IsSwimming) {
    float t = Time.time, activity = Mathf.Clamp01(swimMotion);
    bobTarget = Mathf.Sin(t * 1.35f) * .045f + Mathf.Sin(t * .63f + 1.2f) * .025f + Mathf.Sin(t * 3.8f) * .028f * activity;
    var normal = WalkInWater.SeaNormal(transform.position, t);
    rollTarget = -Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg * .32f + Mathf.Sin(t * .82f) * .7f + Mathf.Sin(t * 3.1f) * 1.05f * activity;
    pitchBob = Mathf.Cos(t * .71f) * .45f + Mathf.Sin(t * 3.8f + 1.4f) * .65f * activity;
    sideBob = Mathf.Sin(t * 3.1f + 2.1f) * .018f * activity;
   }
   cameraBob = Mathf.SmoothDamp(cameraBob, bobTarget, ref cameraBobVelocity, IsSwimming ? .22f : .12f);
   cameraRoll = Mathf.SmoothDampAngle(cameraRoll, rollTarget, ref cameraRollVelocity, IsSwimming ? .3f : .12f);
   playerCamera.transform.localPosition = Vector3.up * (1.6f + cameraBob) + Quaternion.Euler(pitch + pitchBob, 0, cameraRoll) * Vector3.right * sideBob;
   playerCamera.transform.localRotation = Quaternion.Euler(pitch + pitchBob, 0, cameraRoll);
  }
  void CaptureLook() { if (IsActive && InputState.currentUpdateType == InputUpdateType.Dynamic && Mouse.current != null) rawLook += Mouse.current.delta.ReadValue(); }
  void EnableLook() {
   if (subscribed) return;
   previousUpdateMode = InputSystem.settings.updateMode; InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
#if UNITY_EDITOR
   previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode; previousBackground = InputSystem.settings.backgroundBehavior;
   InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
   InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#endif
   InputSystem.onAfterUpdate += CaptureLook; subscribed = true; rawLook = Vector2.zero;
  }
  void DisableLook() {
   if (!subscribed) return;
   InputSystem.onAfterUpdate -= CaptureLook; InputSystem.settings.updateMode = previousUpdateMode;
#if UNITY_EDITOR
   InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput; InputSystem.settings.backgroundBehavior = previousBackground;
#endif
   subscribed = false; rawLook = Vector2.zero;
  }
  void OnDisable() { DisableLook(); if (IsActive) { IsActive = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
 }
}
