using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(-100)]
    public sealed class YachtView : MonoBehaviour, IIslandInteraction
    {
        [SerializeField] Transform helm;
        [SerializeField] TextMesh sign;
        Transform berth;
        Transform vessel => transform;
        IslandBuildingEditor editor;
        public bool HasControls => helm && sign;

        internal void Bind(YachtMarina marina, IslandBuildingEditor owner)
        {
            berth = marina.Berth;
            editor = owner;
        }
        readonly List<Vector3> route=new List<Vector3>();
        float speed,helmTime;int leg=1;bool sailing,helmArmed=true;
        public Transform Vessel=>vessel;
        public void Configure(YachtNode node)
        {
            route.Clear();route.AddRange(node.points);speed=node.speed;
            if(editor&&editor.IsEditing){sailing=false;leg=1;PlaceAtBerth();}
            else if(!initialized){PlaceAtBerth();initialized=true;}
        }
        bool initialized;
        public void ResetInteraction(InteractionReset reason)
        {
            sailing=false;
            helmArmed=true;
            helmTime=0;
            leg=1;
            if (route.Count>0) PlaceAtBerth();
        }
        internal Vector3 BerthPosition=>berth?berth.position:transform.parent.TransformPoint(route[0]);
        Vector3 Target(int index)=>index==0?BerthPosition:transform.parent.TransformPoint(route[index]);
        void PlaceAtBerth(){if(vessel){vessel.position=BerthPosition;vessel.rotation=Quaternion.Euler(0,transform.parent.eulerAngles.y,0);}}
        void Update()
        {
            if(!vessel||route.Count<2||!editor||editor.IsEditing)return;
            var player=IslandWalkPlayer.Active;bool paused=player&&(player.Paused||player.MenuOpen);
            if(player&&helm&&!paused)
            {
                var p=helm.InverseTransformPoint(player.transform.position);bool inside=Mathf.Abs(p.x)<.75f&&Mathf.Abs(p.z)<.75f&&Mathf.Abs(p.y)<.55f;
                if(!inside){helmTime=0;helmArmed=true;}
                else if(helmArmed&&player.IsGrounded){helmTime+=Time.deltaTime;if(helmTime>=1){sailing=!sailing;helmArmed=false;helmTime=0;}}
            }
            else helmTime=0;
            if(sign)sign.text=sailing?"航行中\n站立 1 秒停止":"已停靠\n站立 1 秒启航";
            if(sailing&&!paused)
            {
                var current=vessel.position;var goal=Target(leg);goal.y=current.y;var delta=goal-current;
                if(delta.sqrMagnitude>.001f)vessel.rotation=Quaternion.RotateTowards(vessel.rotation,Quaternion.LookRotation(delta),35*Time.deltaTime);
                vessel.position=Vector3.MoveTowards(current,goal,speed*Time.deltaTime);
                if((vessel.position-goal).sqrMagnitude<.0004f){if(leg==0){sailing=false;leg=1;}else leg=leg+1<route.Count?leg+1:0;}
            }
            if(!paused){var p=vessel.position;p.y=WalkWater.SeaHeight(p,Time.time,BerthPosition.y);vessel.position=p;}
        }
    }
}
