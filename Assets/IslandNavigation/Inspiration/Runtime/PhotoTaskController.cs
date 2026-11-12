using System.Collections.Generic;
using System;
using CoralBay.WalkIn;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBay.Inspiration {
 public sealed class PhotoTaskController : MonoBehaviour {
  public WalkInPlayer player;
  public InspirationPanel inspirations;
  public GameObject controls,frame;
  public Text prompt;
  public Button startButton;
  public int requiredHouses=3;
  public float maxDistance=350;
  bool shooting;
  bool panelInWalkIn;
  public bool IsShooting=>shooting;
  public event Action Started;
  void Awake(){if(inspirations){inspirations.Opened+=OnPanelOpened;inspirations.Closed+=OnPanelClosed;}}
  void OnDestroy(){if(inspirations){inspirations.Opened-=OnPanelOpened;inspirations.Closed-=OnPanelClosed;}}
  void OnPanelOpened(){if(!player || !player.IsActive)return;if(shooting)Cancel();panelInWalkIn=true;player.SetInteractionMenuOpen(true);}
  void OnPanelClosed(){if(!panelInWalkIn)return;panelInWalkIn=false;if(player && player.IsActive)player.SetInteractionMenuOpen(false);}
  public void OpenInspirations(){if(player && player.IsActive && inspirations)inspirations.Open();}
  void Update(){
   bool active=player && player.IsActive;if(controls && controls.activeSelf!=active)controls.SetActive(active);
   if(!active){if(shooting)Cancel();if(panelInWalkIn && inspirations)inspirations.Close();return;}
   var key=Keyboard.current;if(key==null)return;
   if(key.iKey.wasPressedThisFrame && inspirations){if(inspirations.IsOpen)inspirations.Close();else inspirations.Open();return;}
   if(inspirations && inspirations.IsOpen)return;
   if(key.cKey.wasPressedThisFrame){if(shooting)Cancel();else StartPhoto();}
   if(shooting && (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame))Capture();
  }
  public void StartPhoto(){if(!player || !player.IsActive || !player.playerCamera || !inspirations)return;inspirations.Close();Started?.Invoke();shooting=true;if(frame)frame.SetActive(true);player.SetPointerUnlocked(false);if(prompt)prompt.text="三栋房屋：将至少 3 栋房屋同时放入画面\nEnter 拍照  ·  C 取消";}
  public void Cancel(){shooting=false;if(frame)frame.SetActive(false);if(prompt)prompt.text="C 开始拍摄  ·  Tab 显示鼠标";}
  public void Capture(){
   if(!shooting || !player || !player.IsActive || !player.playerCamera)return;
   int count=CountVisibleHouses(player.playerCamera,maxDistance);
   if(count>=requiredHouses){inspirations.CompleteById("three-houses");shooting=false;if(frame)frame.SetActive(false);if(prompt)prompt.text="拍摄成功：识别到 "+count+" 栋房屋  ·  C 再次拍摄";}
   else if(prompt)prompt.text="当前照片识别到 "+count+" / "+requiredHouses+" 栋房屋\n调整画面后按 Enter 重拍  ·  C 取消";
  }
  public static int CountVisibleHouses(Camera camera,float distance){
   if(!camera || distance<=0)return 0;var houses=new HashSet<PhotoSubject>();
   const int columns=48,rows=30;
   for(int y=0;y<rows;y++)for(int x=0;x<columns;x++){
    var ray=camera.ViewportPointToRay(new Vector3((x+.5f)/columns,(y+.5f)/rows,0));
    if(!Physics.Raycast(ray,out var hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
    var subject=hit.collider.GetComponentInParent<PhotoSubject>();if(subject && subject.isActiveAndEnabled && subject.type==PhotoSubjectType.House)houses.Add(subject);
   }
   return houses.Count;
  }
 }
}
