using UnityEngine;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    public sealed partial class SurfSession
    {
        // q increases down the wave. Only the lower face is rideable inside a
        // barrel. The outer route joins it at the foot, in front of the lip.
        const float TrimQ=7.85f, WallQ=6.85f, FootQ=10.65f, CrestQ=1.15f;
        enum Line { Face, RoundOut, Lip, Air }
        Line line;
        float x, q, speed, rail, crossSpeed, lean, meters, best;
        float drive, compression, turnTime, landing, wallTime, wrap;
        const float SnapDuration=.74f;
        float snapLeft, snapSide, snapPower, entryAngle;
        float SnapPhase => 1-snapLeft/SnapDuration;
        float TailSlide => snapPower*SmoothStep(0,1,InverseLerp(.06f,.41f,SnapPhase))
            *SmoothStep(0,1,InverseLerp(.93f,.52f,SnapPhase));
        float flight, duration, height, grab, spin, spinStart;
        Vector3 launch;
        Quaternion launchRotation;
        bool rearmed, paddleOnLanding;
        bool Flying => line==Line.Air;
        float Arc => 4*flight*(1-flight);
        float Grip => grab*SmoothStep(0,1,InverseLerp(0,.31f,Min(flight,1-flight)));

        void ResetTrim()
        {
            line=Line.Face;
            rail=lean=meters=crossSpeed=drive=compression=turnTime=landing=wallTime=wrap=0;
            flight=grab=spin=snapLeft=snapPower=0;
            nextFan=0;
            rearmed=true;
            paddleOnLanding=false;
            yaw=pitch=0;
        }

        void Ride(float dt,float turn,float climb)
        {
            float age=SurfLine.Age(x,rideTime);
            rail=Lerp(rail,turn,1-Exp(-dt*9));
            lean=Lerp(lean,rail,1-Exp(-dt*8));
            turnTime=Max(0,turnTime-dt);
            landing=Max(0,landing-dt);
            if(climb<=0)rearmed=true;

            bool wasFlying=Flying;
            if(Flying)Fly(dt,turn,climb);
            else
            {
                // Downhill speed carries through the bottom turn and buys
                // extra height. There is no charge button or timed release.
                float descent=InverseLerp(TrimQ,FootQ,q)*Max(0,-climb);
                drive=MoveTowards(drive,descent,dt*(descent>drive?2.55f:.33f));
                float target=7.65f+3.6f*drive-.86f*Abs(rail)-Max(0,age-4)*.56f;
                speed=MoveTowards(speed,target,dt*(target>speed?5.8f:2.25f));
                if(line==Line.Face)OnFace(dt,climb,age);
                else if(line==Line.RoundOut)RoundLip(dt,climb);
                else ClimbLip(dt,turn,climb);
            }

            // The rail bites at the lip. Speed carries into the descent
            // but less of it is directed along the crest during the pivot.
            float advance=speed*dt*(1-.68f*TailSlide);
            x+=advance;
            meters+=advance;
            best=Max(best,meters);
            float crouch=Max(.64f*Abs(rail),Max(landing/.34f,turnTime/.54f));
            if(line==Line.RoundOut)crouch=1;
            if(snapLeft>0)crouch=Max(crouch,1-.55f*TailSlide);
            if(line==Line.Face)crouch=Max(crouch,Max(.65f*drive,InverseLerp(7.7f,WallQ,q)*.76f));
            compression=Lerp(compression,Clamp01(crouch),1-Exp(-dt*13));
            status=RideCaption(age);
            UpdateRide(dt,false);
            if(wasFlying && !Flying)
                ImpactSplash(board.position,Vector3.right*speed+Vector3.forward*SurfLine.Speed,1.16f);
            EmitSpray(dt);
            if(!Flying && (paddleOnLanding || age>8.7f || SurfLine.Strength(x,SurfLine.Crest(x,rideTime))<.69f))
                LeaveWave();
        }

        void OnFace(float dt,float climb,float age)
        {
            bool up=climb>.1f && rearmed;
            float target=up ? -6.6f*climb : climb<0 ? -7.5f*climb : (TrimQ-q)*2.6f;
            target-=rail*(up?.65f:2.95f);
            crossSpeed=Lerp(crossSpeed,target,1-Exp(-dt*8));
            if(up && q>9.1f && crossSpeed>=-1)turnTime=.54f;
            float before=q;
            q=Clamp(q+crossSpeed*dt,WallQ,11.6f);
            if(q==11.6f)crossSpeed=Min(0,crossSpeed);
            if(q==WallQ)crossSpeed=Max(0,crossSpeed);

            // From the trough we can go straight up the outside. From the
            // pocket, bank out first so the surfer never jumps through a roof.
            if(up && before>=FootQ && q<=FootQ)
            {
                line=Line.Lip;
                q=FootQ;
                return;
            }
            if(!up && wallTime>0)turnTime=.42f;
            wallTime=up && q<=WallQ+.02f ? wallTime+dt : 0;
            if(wallTime<.14f || boardBlend>0)return;
            wallTime=wrap=0;
            if(age < -9.5f)line=Line.Lip;
            else line=Line.RoundOut;
        }

        void RoundLip(float dt,float climb)
        {
            wrap=Min(1,wrap+dt/.52f);
            q=SmoothStep(WallQ,FootQ,wrap);
            crossSpeed=(FootQ-WallQ)*6*wrap*(1-wrap)/.52f;
            if(wrap>=1)line=climb>0 ? Line.Lip : Line.Face;
        }

        // Measure a change of direction against the rider's recent lean.
        // A steady diagonal up the face can still carry straight into an air.
        void TrySnap(float turn,float climb)
        {
            if(q>4.85f || crossSpeed>8 || speed<5.4f || boardBlend>0)return;
            float reversal=Max(0,-climb);
            float steering=Abs(turn)*(climb<=0 ? 1 : Clamp01(1-lean*Sign(turn)));
            float urgency=Max(reversal,steering);
            if(urgency<.55f)return;
            float rise=RidePoint(x,q).y-Water(x,FootQ).y;
            if(rise<.72f)return;

            snapSide=Abs(turn)>.25f ? Sign(turn) : rail>.45f ? 1 : -1;
            snapPower=Clamp01(.34f+.32f*InverseLerp(5.4f,10,speed)+.18f*drive
                +.16f*InverseLerp(.72f,3,rise))*Lerp(.75f,1,urgency);
            entryAngle=Atan(Clamp(.13f*crossSpeed,-1.3f,1.3f)-.58f*rail)*Rad2Deg;
            snapLeft=SnapDuration;
            nextFan=0;
            rearmed=false;
        }

        void ClimbLip(float dt,float turn,float climb)
        {
            if(snapLeft<=0)TrySnap(turn,climb);
            if(snapLeft>0)
            {
                // Carry the last part of the ascent into the turn, then
                // reconnect to the same face. Downhill input drives the exit.
                snapLeft=Max(0,snapLeft-dt);
                float redirect=SmoothStep(0,1,InverseLerp(.09f,.52f,SnapPhase));
                float target=Lerp(-7.4f,11-3*Min(0,climb),redirect);
                crossSpeed=Lerp(crossSpeed,target,1-Exp(-dt*18));
                q=Clamp(q+crossSpeed*dt,CrestQ,FootQ);
                if(q<=CrestQ)crossSpeed=Max(0,crossSpeed);
                return;
            }
            if(!rearmed)climb=0;
            // Letting go below the crest curls the turn back down the face.
            float uphill=Lerp(6.6f,13.4f+drive*4,InverseLerp(1.7f,4.6f,q))*climb;
            crossSpeed=Lerp(crossSpeed,climb>0 ? -uphill : 11-3*climb,1-Exp(-dt*14));
            q=Clamp(q+crossSpeed*dt,CrestQ,FootQ);
            if(climb<=0 && crossSpeed<0)turnTime=.48f;
            if(q>=FootQ && crossSpeed>0)
            {
                line=Line.Face;
                crossSpeed=2;
            }
            if(q>CrestQ || climb<=0 || boardBlend>0)return;
            launchRotation=board.rotation;
            float takeoffX=x+speed*dt;
            launch=Water(takeoffX,q);
            launch.z-=SurfLine.Crest(takeoffX,rideTime);
            height=3.35f+1.45f*drive+.18f*Max(0,speed-7);
            duration=Sqrt((height+.5f*Max(0,launch.y-SurfLine.Sea))*8/17);
            flight=spin=grab=drive=crossSpeed=0;
            rearmed=false;
            line=Line.Air;
        }

        void Fly(float dt,float turn,float climb)
        {
            flight=Min(1,flight+dt/duration);
            // A rail held into takeoff or steering on the way up commits a
            // rotation. Ease through the remaining angle before touchdown.
            if(spin==0 && flight<.46f && Abs(rail)>.38f && turn*rail>0)
            {
                spin=Sign(rail);
                spinStart=flight;
            }
            grab=MoveTowards(grab,Max(0,-climb),dt*5.5f);
            q=Lerp(CrestQ,FootQ,SmoothStep(0,1,flight));
            if(flight<1)return;
            line=Line.Face;
            landing=.34f;
            compression=1;
            crossSpeed=2;
            flight=grab=0;
        }

        string RideCaption(float age)
        {
            if(Flying)return Grip>.5f ? (spin!=0 ? "SPIN GRAB" : "GRAB") : spin!=0 ? "SPIN" : "AIR";
            if(landing>0)return spin!=0 ? "360" : "LAND";
            if(snapLeft>0)return "TAIL SLIDE";
            if(line==Line.RoundOut)return "CUTBACK";
            if(wallTime>0)return "RISE";
            if(line==Line.Lip)return crossSpeed<=0 ? "RISE" : "SNAP";
            if(turnTime>0)return q>8 ? "BOTTOM" : "SNAP";
            if(age>5)return "WHITEWATER";
            if(Abs(rail)>.36f)return "CARVE";
            if(q<7.42f && age>-.75f)return "BARREL";
            return crossSpeed < -1 ? "RISE" : crossSpeed>1 ? "DROP" : "TRIM";
        }

        Vector3 Water(float along,float across)=>SurfLine.At(sections,along,across,rideTime);

        Vector3 RidePoint(float along,float across)
        {
            var face=Water(along,across);
            if(line!=Line.Lip || across<=2 || across>=FootQ)return face;
            // On a folded wave, the middle stations travel back under the
            // wave. Follow the outside of the whitewater up to the actual lip.
            float fold=SmoothStep(0,1,InverseLerp(-9.5f,-6.65f,SurfLine.Age(along,rideTime)));
            if(fold==0)return face;
            float u=InverseLerp(FootQ,2,across);
            var rim=Water(along,2);
            var foot=Water(along,FootQ);
            var outside=Vector3.Lerp(foot,rim,u*u);
            outside.z=Lerp(foot.z,rim.z,1-Pow(1-u,3));
            return Vector3.Lerp(face,outside,fold);
        }

        void UpdateRide(float dt,bool snap)
        {
            float station=Flying ? FootQ : q;
            var p=RidePoint(x,station);
            var along=RidePoint(x+.45f,station)-RidePoint(x-.45f,station);
            var down=RidePoint(x,station+.3f)-RidePoint(x,station-.3f);
            Vector3 normal=Vector3.Cross(down,along).normalized;
            float steer=Clamp(.13f*crossSpeed,-1.3f,1.3f)-.58f*rail;
            var forward=(along.normalized+down.normalized*steer).normalized;
            float bank=-rail*26+Clamp(crossSpeed*2,-16,16);
            float slope=line==Line.Lip ? .44f : .64f;
            var tilt=Quaternion.LookRotation(forward,Vector3.Slerp(Vector3.up,normal,slope))
                *Quaternion.AngleAxis(bank,Vector3.forward);
            traveller=p+.012f*normal;
            if(snapLeft>0)
            {
                // Sweep the tail around the front foot. Both turns exit down
                // the face, travelling opposite ways around the local normal.
                float u=SnapPhase;
                float sweep=SmoothStep(0,1,InverseLerp(.065f,.58f,u));
                float recover=SmoothStep(0,1,InverseLerp(.54f,1,u));
                float across=Lerp(94,130,snapPower)-(snapSide>0 ? 360 : 0);
                float angle=Lerp(entryAngle,across,sweep);
                angle=LerpAngle(angle,Atan(steer)*Rad2Deg,recover);
                Vector3 tangent=along.normalized;
                var pivotAxis=Vector3.Slerp(normal,Vector3.up,TailSlide*.43f);
                var pivot=Quaternion.AngleAxis(-angle,pivotAxis)*tangent;
                float blend=SmoothStep(0,1,InverseLerp(0,.15f,u))*(1-recover);
                forward=Vector3.Slerp(forward,pivot,blend);
                bank=Lerp(bank,-snapSide*31*TailSlide,blend);
                tilt=Quaternion.LookRotation(forward,Vector3.Slerp(Vector3.up,normal,slope))
                    *Quaternion.Euler(9*TailSlide,0,bank);
                traveller+=(tangent-forward)*(.33f*TailSlide)+normal*(.075f*TailSlide);
            }
            if(Flying)
            {
                var from=launch;
                from.x=x;
                from.z+=SurfLine.Crest(x,rideTime);
                traveller=Vector3.Lerp(from,traveller,flight)+Vector3.up*(Arc*height);
                float rotation=spin*360*SmoothStep(0,1,InverseLerp(spinStart,.96f,flight));
                var style=Quaternion.Euler((flight-.5f)*76,90+rail*23,(-23-25*Grip)*Arc+lean*16);
                float airborne=SmoothStep(0,1,InverseLerp(.0f,.16f,flight))*SmoothStep(0,1,InverseLerp(1,.8f,flight));
                tilt=Quaternion.AngleAxis(rotation,Vector3.up)*Quaternion.Slerp(flight<.5f?launchRotation:tilt,style,airborne);
            }
            var oldTail=snapLeft>0 ? board.position-board.forward*.82f : Vector3.zero;
            PlaceBoard(traveller,tilt,dt,snap);
            if(!snap && snapLeft>0)ThrowFan(oldTail,dt);
            velocity=snap?Vector3.right*speed:(board.position-previous)/Max(dt,.001f);
            previous=board.position;
            if(avatar && model && model.gameObject.activeInHierarchy)
                rider?.Pose(lean,compression,rideTime,Arc,Grip,snapSide*TailSlide);
            rider?.Blend(traveller,dt);
            var dir=board.forward;
            block.SetVector(BoardPose,new Vector4(p.x,p.z,dir.x,dir.z));
            float contact=Flying ? 0 : line==Line.Lip ? InverseLerp(7,FootQ,q) : 1;
            block.SetVector(BoardMotion,new Vector4(contact*Clamp01(speed*.15f),rail,q,crossSpeed));
            sea.SetPropertyBlock(block);
            Follow(dt,snap);
        }
    }
}
