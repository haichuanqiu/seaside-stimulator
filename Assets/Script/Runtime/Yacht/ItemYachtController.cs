using System;
using UnityEngine;
namespace Seaside {
public sealed class ItemYachtController : ItemController {
 [Serializable] sealed class State {public ResortEditor.YachtRoute route;public int leg=1;public bool sailing;}
 public ResortEditor.YachtRoute route=new ResortEditor.YachtRoute();public int leg=1;public bool sailing;
 public override string CaptureData()=>JsonUtility.ToJson(new State{route=route,leg=leg,sailing=sailing});
 public override void RestoreData(string json){var state=JsonUtility.FromJson<State>(json);if(state?.route?.points==null||state.route.points.Count<2)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("da0f842583ac0f10"));route=state.route;leg=Mathf.Clamp(state.leg,0,route.points.Count-1);sailing=state.sailing;}
 public bool Tick(float dt,bool paused){
  var old=transform.position;var planar=new Vector3(old.x,0,old.z);var heading=Quaternion.Euler(0,transform.eulerAngles.y,0);bool arrived=false;
  if(sailing&&!paused&&route?.points!=null&&route.points.Count>=2){leg=Mathf.Clamp(leg,0,route.points.Count-1);var goal=route.points[leg];goal.y=0;var delta=goal-planar;if(delta.sqrMagnitude>.001f)heading=Quaternion.RotateTowards(heading,Quaternion.LookRotation(delta),35*dt);planar=Vector3.MoveTowards(planar,goal,route.speed*dt);if(Vector3.Distance(planar,goal)<.02f){if(leg==0){sailing=false;leg=1;arrived=true;}else leg=leg+1<route.points.Count?leg+1:0;}}
  float sea=OceanWaves.Height(planar,Time.time);var tilt=OceanWaves.Tilt(planar,Time.time,sailing?.8f:.5f);transform.SetPositionAndRotation(new Vector3(planar.x,sea+.03f,planar.z),tilt*heading);return arrived;
 }
}
}
