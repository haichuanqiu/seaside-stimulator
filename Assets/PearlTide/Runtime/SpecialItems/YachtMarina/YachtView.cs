using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(-100)]
    public sealed class YachtView : MonoBehaviour, IIslandInteraction, IMovingDeck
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
        Vector3 approachStart, approachEnd;
        Quaternion approachRotation, berthRotation;
        float approachTime, approachDuration;

        // This vessel belongs to the island, so its last leg outlives the loading UI.
        internal void ContinueApproach(Vector3 end, Quaternion heading, float seconds)
        {
            approachStart = transform.position;
            approachRotation = transform.rotation;
            approachEnd = end;
            berthRotation = heading;
            approachDuration = Mathf.Max(0, seconds);
            approachTime = 0;
            enabled = approachDuration > 0;
            if (!enabled) transform.SetPositionAndRotation(end, heading);
        }

        void AdvanceApproach()
        {
            var walker = IslandWalkPlayer.Active;
            if (walker && (walker.Paused || walker.MenuOpen)) return;
            approachTime += Mathf.Min(Time.deltaTime, .08f);
            float t = Mathf.Clamp01(approachTime / approachDuration);
            transform.SetPositionAndRotation(Vector3.Lerp(approachStart, approachEnd, t),
                Quaternion.Slerp(approachRotation, berthRotation, Mathf.SmoothStep(0, 1, t)));
            Physics.SyncTransforms();
            if (t >= 1)
            {
                approachDuration = 0;
                enabled = false;
            }
        }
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
            if (approachDuration > 0) { AdvanceApproach(); return; }
            if(!vessel||route.Count<2||!editor||editor.IsEditing)return;
            var player=IslandWalkPlayer.Active;bool paused=player&&(player.Paused||player.MenuOpen);
            var feet=player?(Vector3?)player.transform.position:editor.ShoreHelm?.Invoke();
            if(feet.HasValue && helm && !paused)
            {
                var p=helm.InverseTransformPoint(feet.Value);bool inside=Mathf.Abs(p.x)<.75f&&Mathf.Abs(p.z)<.75f&&Mathf.Abs(p.y)<.55f;
                if(!inside){helmTime=0;helmArmed=true;}
                else if(helmArmed&&(!player||player.IsGrounded)){helmTime+=Time.deltaTime;if(helmTime>=1){sailing=!sailing;helmArmed=false;helmTime=0;}}
            }
            else {helmTime=0;if(!feet.HasValue)helmArmed=true;}
            if(sign)sign.text=sailing?GameText.Get("YachtView.Update"):GameText.Get("YachtView.Update.2");
            if(sailing&&!paused)
            {
                var current=vessel.position;var goal=Target(leg);
                if(editor.ShoreLimit!=null)goal=editor.ShoreLimit(goal);
                goal.y=current.y;var delta=goal-current;
                if(delta.sqrMagnitude>.001f)vessel.rotation=Quaternion.RotateTowards(vessel.rotation,Quaternion.LookRotation(delta),35*Time.deltaTime);
                vessel.position=Vector3.MoveTowards(current,goal,speed*Time.deltaTime);
                if((vessel.position-goal).sqrMagnitude<.0004f){if(leg==0){sailing=false;leg=1;}else leg=leg+1<route.Count?leg+1:0;}
            }
            if(!paused){var p=vessel.position;p.y=WalkWater.SeaHeight(p,Time.time,BerthPosition.y);vessel.position=p;}
        }
    }
}
