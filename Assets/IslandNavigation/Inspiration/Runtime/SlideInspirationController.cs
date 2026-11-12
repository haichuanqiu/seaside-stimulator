using CoralBay.WalkIn;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBay.Inspiration {
 public sealed class SlideInspirationController : MonoBehaviour {
  public WalkInPlayer player;
  public InspirationPanel inspirations;
  public PhotoTaskController photo;
  public Text prompt;
  public float requiredDistance=2f;
  public float landingWindow=3f;
  public float landingRadius=5f;
  bool recording,riding,waiting;
  float distance,deadline;
  Vector3 endPosition;
  public bool IsRecording=>recording;
  void Awake(){if(player){player.SlideRideStarted+=OnRideStarted;player.SlideRideProgress+=OnRideProgress;player.SlideRideEnded+=OnRideEnded;player.Exited+=Cancel;}if(photo)photo.Started+=Cancel;}
  void OnDestroy(){if(player){player.SlideRideStarted-=OnRideStarted;player.SlideRideProgress-=OnRideProgress;player.SlideRideEnded-=OnRideEnded;player.Exited-=Cancel;}if(photo)photo.Started-=Cancel;}
  public void StartRecording(){if(!player || !player.IsActive || !inspirations)return;if(photo && photo.IsShooting)photo.Cancel();inspirations.Close();player.SetPointerUnlocked(false);recording=true;riding=waiting=false;distance=0;Show("滑梯入海：请滑行至少 2 米并进入大海\nV 取消录制");}
  public void Cancel(){if(!recording)return;recording=riding=waiting=false;Show("滑梯录制已结束  ·  I 查看灵感");}
  void Update(){
   if(!player || !player.IsActive){if(recording)Cancel();return;}
   var key=Keyboard.current;if(key!=null && (!inspirations || !inspirations.IsOpen) && key.vKey.wasPressedThisFrame){if(recording)Cancel();else StartRecording();}
   if(!recording)return;
   if((riding || waiting) && distance>=requiredDistance && player.IsInSea){Complete();return;}
   if(waiting && (Time.time>deadline || Vector3.Distance(player.transform.position,endPosition)>landingRadius)){waiting=false;Show("未从滑梯直接进入大海，请重新滑行\nV 取消录制");}
  }
  void OnRideStarted(){if(!recording)return;riding=true;waiting=false;distance=0;Show("滑梯入海：已滑行 0.0 / "+requiredDistance.ToString("0.0")+" 米");}
  void OnRideProgress(float value){if(!recording || !riding)return;distance=value;Show("滑梯入海：已滑行 "+distance.ToString("0.0")+" / "+requiredDistance.ToString("0.0")+" 米");}
  void OnRideEnded(float value){if(!recording || !riding)return;riding=false;distance=value;if(distance<requiredDistance){Show("滑行不足 "+requiredDistance.ToString("0.0")+" 米，请重新滑行");return;}waiting=true;deadline=Time.time+landingWindow;endPosition=player.transform.position;Show("滑行距离达标，等待进入大海…");}
  void Complete(){recording=riding=waiting=false;inspirations.CompleteById("slide-to-sea");Show("滑梯入海完成  ·  I 查看灵感");}
  void Show(string text){if(prompt)prompt.text=text;}
 }
}
