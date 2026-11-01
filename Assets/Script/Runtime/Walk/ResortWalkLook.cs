using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Seaside {
public partial class ResortEditor {
 Vector2 walkGuiLook,walkRawLook;bool walkLookSubscribed;float walkLastGuiInput=-100;
 InputSettings.UpdateMode walkPreviousUpdateMode;
 #if UNITY_EDITOR
 InputSettings.EditorInputBehaviorInPlayMode walkPreviousEditorInput;
 InputSettings.BackgroundBehavior walkPreviousBackground;
 #endif
 bool WalkInputFocused {
  get {
   if(Application.isFocused)return true;
   #if UNITY_EDITOR
   var view=UnityEditor.EditorWindow.focusedWindow;
   if(view&&view.GetType().Name=="GameView")return true;
   #endif
   return Time.unscaledTime-walkLastGuiInput<.15f;
  }
 }
 void CaptureWalkLook(){
  var ev=Event.current;
  if(!walkMode||walkInventory||walkPaused){walkGuiLook=Vector2.zero;return;}
  if(ev.type==EventType.MouseMove||ev.type==EventType.MouseDrag){walkLastGuiInput=Time.unscaledTime;walkGuiLook+=new Vector2(ev.delta.x,-ev.delta.y);}
 }
 void CaptureWalkInputUpdate(){
  // Read the completed dynamic update once, before a later update resets delta.
  if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
  if(!walkMode||walkInventory||walkPaused||!WalkInputFocused){walkRawLook=Vector2.zero;return;}
  var mouse=Mouse.current;if(mouse!=null)walkRawLook+=mouse.delta.ReadValue();
 }
 void ApplyWalkLook(Vector2 deviceDelta){
  // Consume each raw event once; GUI events are a fallback, never added twice.
  Vector2 delta=walkRawLook;
  if(delta.sqrMagnitude<.0001f)
   delta=deviceDelta.sqrMagnitude>.0001f?deviceDelta:walkGuiLook;
  walkRawLook=Vector2.zero;walkGuiLook=Vector2.zero;
  walkYaw+=delta.x*.12f;walkPitch=Mathf.Clamp(walkPitch-delta.y*.12f,-85,85);
 }
 void EnableWalkMouseEvents(){
  walkGuiLook=Vector2.zero;walkRawLook=Vector2.zero;
  if(!walkLookSubscribed){
   walkPreviousUpdateMode=InputSystem.settings.updateMode;
   InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
   #if UNITY_EDITOR
   walkPreviousEditorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
   walkPreviousBackground=InputSystem.settings.backgroundBehavior;
   InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
   InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
   #endif
   InputSystem.onAfterUpdate+=CaptureWalkInputUpdate;walkLookSubscribed=true;
  }
  #if UNITY_EDITOR
  var type=typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
  if(type!=null){var view=UnityEditor.EditorWindow.GetWindow(type);view.wantsMouseMove=true;view.wantsMouseEnterLeaveWindow=true;view.Focus();}
  #endif
 }
 void DisableWalkMouseEvents(){
  if(walkLookSubscribed){
   InputSystem.onAfterUpdate-=CaptureWalkInputUpdate;
   InputSystem.settings.updateMode=walkPreviousUpdateMode;
   #if UNITY_EDITOR
   InputSystem.settings.editorInputBehaviorInPlayMode=walkPreviousEditorInput;
   InputSystem.settings.backgroundBehavior=walkPreviousBackground;
   #endif
  }
  walkLookSubscribed=false;walkGuiLook=Vector2.zero;walkRawLook=Vector2.zero;
 }
}
}
