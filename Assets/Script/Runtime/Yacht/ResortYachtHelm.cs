using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool yachtRespawn,yachtHelmArmed=true;float yachtHelmDwell;TextMesh yachtHelmLabel;
 Vector3 YachtSafeFoot {get{var anchor=yacht.transform.Find("SafeSpawn");return anchor?anchor.localPosition:YachtConfiguration.Current.vesselPrefab.transform.Find("SafeSpawn").localPosition;}}
 Vector3 YachtHelmFoot {get{var anchor=yacht.transform.Find("HelmStand");return anchor?anchor.localPosition:YachtConfiguration.Current.vesselPrefab.transform.Find("HelmStand").localPosition;}}
 void ReturnToYacht(){walkController.enabled=false;walkBody.transform.position=yacht.transform.TransformPoint(YachtSafeFoot);walkController.enabled=true;walkVertical=0;yachtRider=true;yachtRespawn=true;yachtHelmDwell=0;yachtHelmArmed=true;Physics.SyncTransforms();}
 void RecoverWalkFromWater(){if(!walkBody||walkBody.transform.position.y>=(yachtRespawn&&yacht ? .1f : -.7f))return;if(yachtRespawn&&yacht){ReturnToYacht();message=global::Seaside.LocalizedText.Get("6496ca43fb5e39e9");}else{walkController.enabled=false;walkBody.transform.position=FindWalkSpawn(WalkScope());walkController.enabled=true;walkVertical=0;message=global::Seaside.LocalizedText.Get("37ad721e48311286");}}
 void TickYachtHelm(float dt){
  if(!yacht)return;if(!yachtHelmLabel){var label=yacht.transform.Find("Helm sign");if(label)yachtHelmLabel=label.GetComponent<TextMesh>();}
  if(!walkMode||!walkBody){yachtHelmDwell=0;yachtHelmArmed=true;UpdateYachtHelmLabel();return;}
  var p=yacht.transform.InverseTransformPoint(walkBody.transform.position)-YachtHelmFoot;bool inside=Mathf.Abs(p.x)<.65f&&Mathf.Abs(p.z)<.65f&&Mathf.Abs(p.y)<.2f;
  AdvanceYachtHelm(inside,!walkPaused&&!walkInventory&&WalkInputFocused&&walkController.isGrounded,dt);
  UpdateYachtHelmLabel();
 }
 void AdvanceYachtHelm(bool inside,bool eligible,float dt){
  if(!inside){yachtHelmDwell=0;yachtHelmArmed=true;}
  else if(!eligible){yachtHelmDwell=0;}
  else if(yachtHelmArmed){yachtHelmDwell+=Mathf.Max(0,dt);if(yachtHelmDwell>=1){yachtSailing=!yachtSailing;yachtHelmArmed=false;yachtHelmDwell=0;message=yachtSailing?global::Seaside.LocalizedText.Get("61ee1e8439988a9a"):global::Seaside.LocalizedText.Get("082eb66f5d8d9cd2");}}
 }
 void UpdateYachtHelmLabel(){if(!yachtHelmLabel)return;yachtHelmLabel.text="HELM  /  "+(yachtSailing?"CRUISING":"MOORED")+"\n"+(!yachtHelmArmed?"STEP OUT TO REARM":yachtHelmDwell>0?"HOLD  "+Mathf.CeilToInt(yachtHelmDwell*100)+"%":"STAND 1s TO "+(yachtSailing?"STOP":"START"));yachtHelmLabel.color=yachtHelmDwell>0?new Color(1,.8f,.25f):Color.white;}
}
}
