using System;
using UnityEngine;

namespace PearlWater
{
    // Local linear shallow-water height field. A moving contact supplies horizontal momentum:
    // the negative divergence of that force raises water ahead and lowers it behind.
    internal sealed class GoodWaterWadingPatch
    {
        const int Size = 128;
        const float Cell = 7.2f/Size;
        const float MaxStep = 1f/90f;
        readonly float[] height = new float[Size*Size], velocity = new float[Size*Size];
        readonly float[] sponge = new float[Size*Size], scratch = new float[Size*Size];
        readonly float[] solid = new float[Size*Size];
        readonly float[] afterglow = new float[Size*Size];
        readonly float[] edgeWeight = new float[Size*Size];
        readonly Vector4[] surfaceData = new Vector4[Size*Size];
        readonly Texture2D texture;
        Vector2Int origin;
        Vector2 waterOffset;
        // Water-space path for the blue-to-violet transition. Point zero is the live head.
        const int WakePoints = 17;
        const float WakePointSpacing = .28f;
        readonly Vector4[] wakePath = new Vector4[WakePoints];
        int wakePointCount;
        float remaining, waveSpeed;
        float glowDrive;
        Vector3 lastLeft, lastRight;
        bool hadContacts, wasSwimming;
        float strokeAge = float.PositiveInfinity, strokeTravel;
        bool strokeUsesLeft;

        public GoodWaterWadingPatch()
        {
            texture = new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true) {
                name = "Wading displacement", hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            for (int y=0;y<Size;y++)
            for (int x=0;x<Size;x++)
            {
                int edge = Math.Min(Math.Min(x,Size-1-x),Math.Min(y,Size-1-y));
                edgeWeight[y*Size+x] = Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,16,edge));
                float fade = Mathf.Clamp01(1-edge/16f);
                sponge[y*Size+x] = 15*fade*fade;
            }
        }

        public bool Active => remaining>0;
        public void Release() => UnityEngine.Object.Destroy(texture);

        public void Advance(Vector2 start, Vector2 end, Vector3 left, Vector3 right, float dt, float radius, float depth, bool wet, bool swimming, float torso, GoodWaterSurface water, float sampleTime)
        {
            if (dt<=0) return;
            Vector2 travel = end-start;
            float distance = travel.magnitude;
            bool discontinuity = distance>Mathf.Max(1.2f,dt*9f) || dt>.35f;
            Vector3 bodyDelta = new Vector3(travel.x,0,travel.y);
            // Walking and swimming track different bones. On hand entry use body travel
            // for the first interval so switching pose cannot sweep a false line across the water.
            bool continuing = hadContacts && wasSwimming==swimming;
            if (!continuing || !wet)
            {
                strokeAge = float.PositiveInfinity;
                strokeTravel = 0;
            }
            Vector3 fromLeft = continuing && (!swimming || (lastLeft.y>0 && left.y>0)) ? lastLeft : left-bodyDelta;
            Vector3 fromRight = continuing && (!swimming || (lastRight.y>0 && right.y>0)) ? lastRight : right-bodyDelta;
            wasSwimming = swimming;
            lastLeft = left;
            lastRight = right;
            hadContacts = wet && !discontinuity;
            if (discontinuity) { remaining=0; return; }
            if (!Active && !wet) return;
            Vector2 waterVelocity, leftFlow, rightFlow;
            Vector2 bodyFlow = Vector2.zero;
            Vector2 midpoint = (start+end)*.5f;
            float bodyWeight = 2*torso;
            float immersion = wet ? left.y+right.y+bodyWeight : 0;
            if (immersion>0 && water.WadingFrontVelocity != null)
            {
                // A curved lip can reach one limb before the other. Use each contact midpoint
                // for forcing; the small translating patch carries their immersion-weighted flow.
                leftFlow = left.y>0 ? water.WaveFlow(Horizontal((fromLeft+left)*.5f),sampleTime) : Vector2.zero;
                rightFlow = right.y>0 ? water.WaveFlow(Horizontal((fromRight+right)*.5f),sampleTime) : Vector2.zero;
                if (torso>0) bodyFlow = water.WaveFlow(midpoint,sampleTime);
                waterVelocity = (leftFlow*left.y+rightFlow*right.y+bodyFlow*bodyWeight)/immersion;
            }
            else
            {
                waterVelocity = water.WaveFlow(midpoint,sampleTime);
                bodyFlow = leftFlow = rightFlow = waterVelocity;
            }
            Vector2 leftVelocity = Horizontal(left-fromLeft)/dt-leftFlow;
            Vector2 rightVelocity = Horizontal(right-fromRight)/dt-rightFlow;
            Vector2 bodyVelocity = travel/dt-bodyFlow;
            float limbDrive = Mathf.Max(left.y*leftVelocity.magnitude,right.y*rightVelocity.magnitude);
            float relativeSpeed = wet ? Mathf.Max(limbDrive,torso*bodyVelocity.magnitude) : 0;
            bool push = relativeSpeed>.08f;
            if (!Active && !push) return;
            // Store released waves in the local water frame. The collider and all external queries use world XZ.
            Vector2 oldOffset = Active ? waterOffset : Vector2.zero;
            waterOffset = oldOffset+dt*waterVelocity;
            var center = Vector2Int.RoundToInt((end-waterOffset)/Cell);
            var next = center-new Vector2Int(Size/2,Size/2);
            if (!Active)
            {
                origin = next;
                wakePointCount=0;
                glowDrive=0;
                Array.Clear(height,0,height.Length);
                Array.Clear(velocity,0,velocity.Length);
                Array.Clear(afterglow,0,afterglow.Length);
            }
            else if (push && (Math.Abs(next.x-origin.x)>3 || Math.Abs(next.y-origin.y)>3))
            {
                Shift(height,next-origin);
                Shift(velocity,next-origin);
                Shift(afterglow,next-origin);
                origin = next;
            }
            remaining = push ? 3.6f : Mathf.Max(0,remaining-dt);
            if (!Active) return;
            if (push) waveSpeed = Mathf.Clamp(Mathf.Sqrt(9.81f*depth),.65f,2.8f);
            // A freely propagating crest has relief, but rapidly loses the light from active stirring.
            // Incoming flow counts even when the player's world position is stationary.
            float driveTarget=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.85f,relativeSpeed));
            glowDrive=Mathf.Lerp(driveTarget,glowDrive,Mathf.Exp(-dt/.10f));
            if (push)
            {
                if (!continuing) wakePointCount=0;
                RecordWakePath(start-oldOffset,end-waterOffset);
            }
            int steps = Mathf.CeilToInt(dt/MaxStep);
            float sub = dt/steps;
            for (int i=0;i<steps;i++)
            {
                Array.Clear(solid,0,solid.Length);
                if (wet)
                {
                    float t=(i+.5f)/steps;
                    Vector2 offset = Vector2.Lerp(oldOffset,waterOffset,t);
                    float limbRadius = Mathf.Max(.09f,.40f*radius);
                    Vector3 leftContact=Vector3.Lerp(fromLeft,left,t), rightContact=Vector3.Lerp(fromRight,right,t);
                    float leftForce=1, rightForce=1, torsoForce=1;
                    if (swimming && water.swimRippleInterval>0)
                    {
                        float pulse=SwimStroke(sub,leftContact.y*leftVelocity.magnitude,rightContact.y*rightVelocity.magnitude,
                            torso*bodyVelocity.magnitude,water.swimRippleInterval,water.swimRippleSpacing);
                        leftForce=strokeUsesLeft ? pulse : 0;
                        rightForce=strokeUsesLeft ? 0 : pulse;
                        torsoForce=.25f+.75f*pulse;
                    }
                    ApplyContact(leftContact,offset,leftVelocity,limbRadius,sub,leftForce);
                    ApplyContact(rightContact,offset,rightVelocity,limbRadius,sub,rightForce);
                    if (torso>0)
                    {
                        Vector2 body = Vector2.Lerp(start,end,t);
                        ApplyContact(new Vector3(body.x,torso,body.y),offset,bodyVelocity,.85f*radius,sub,torsoForce);
                    }
                }
                Propagate(sub);
            }
            PublishSurface(dt);
            texture.SetPixelData(surfaceData,0);
            texture.Apply(false,false);
        }

        void Shift(float[] values, Vector2Int delta)
        {
            Array.Clear(scratch,0,scratch.Length);
            int columns = Size-Math.Abs(delta.x);
            if (columns>0)
                for (int y=Math.Max(0,-delta.y);y<Math.Min(Size,Size-delta.y);y++)
                    Array.Copy(values,(y+delta.y)*Size+Math.Max(0,delta.x),
                        scratch,y*Size+Math.Max(0,-delta.x),columns);
            Array.Copy(scratch,values,values.Length);
        }

        static Vector2 Horizontal(Vector3 p) => new Vector2(p.x,p.z);

        void RecordWakePath(Vector2 start, Vector2 head)
        {
            if (wakePointCount==0)
            {
                wakePath[1]=start;
                wakePointCount=2;
            }
            Vector2 anchor=wakePath[1];
            Vector2 delta=head-anchor;
            float distance=delta.magnitude;
            int steps=Mathf.FloorToInt(distance/WakePointSpacing);
            if (steps>0)
            {
                int added=Mathf.Min(steps,wakePath.Length-1);
                int keep=Mathf.Min(wakePointCount-1,wakePath.Length-1-added);
                Array.Copy(wakePath,1,wakePath,1+added,keep);
                Vector2 step=delta*(WakePointSpacing/distance);
                for (int i=0;i<added;i++)
                    wakePath[1+i]=anchor+step*(steps-i);
                wakePointCount=1+added+keep;
            }
            wakePath[0]=head;
        }

        void PublishSurface(float dt)
        {
            for (int i=0;i<height.Length;i++)
                surfaceData[i].x=height[i]*edgeWeight[i];

            // Filter the optical height at the scale of a ripple before taking curvature.
            // Keep the original height field for surface normals, collisions and buoyancy.
            for (int y=1;y<Size-1;y++)
            for (int x=1;x<Size-1;x++)
            {
                int i=y*Size+x;
                float axial=surfaceData[i-1].x+surfaceData[i+1].x+surfaceData[i-Size].x+surfaceData[i+Size].x;
                float diagonal=surfaceData[i-Size-1].x+surfaceData[i-Size+1].x+surfaceData[i+Size-1].x+surfaceData[i+Size+1].x;
                scratch[i]=(4*surfaceData[i].x+2*axial+diagonal)/16;
            }
            float retain=Mathf.Exp(-7f*dt);
            const int r=2, row=r*Size;
            const float curvatureGain=24*.075f*.075f/(r*r*Cell*Cell);
            for (int y=1;y<Size-1;y++)
            for (int x=1;x<Size-1;x++)
            {
                int i=y*Size+x;
                float slopeX=(surfaceData[i+1].x-surfaceData[i-1].x)/(2*Cell);
                float slopeZ=(surfaceData[i+Size].x-surfaceData[i-Size].x)/(2*Cell);
                float live=0;
                if (x>r && x<Size-1-r && y>r && y<Size-1-r)
                {
                    float h=scratch[i], west=scratch[i-r], east=scratch[i+r];
                    float south=scratch[i-row], north=scratch[i+row];
                    float xx=2*h-west-east, zz=2*h-south-north;
                    float twiceXZ=.5f*(scratch[i+row+r]-scratch[i+row-r]-scratch[i-row+r]+scratch[i-row-r]);
                    // An elongated crest bends mainly across its width. An isolated round
                    // peak bends equally in both directions and gets no sharp crest highlight.
                    float directional=Mathf.Sqrt((xx-zz)*(xx-zz)+twiceXZ*twiceXZ);
                    float crown=.25f*Mathf.Clamp(xx+zz,0,directional);
                    float flank=Mathf.Sqrt((east-west)*(east-west)+(north-south)*(north-south))/(2*r*Cell);
                    live=glowDrive*(Mathf.SmoothStep(0,1,h/.0035f)*(curvatureGain*crown+.65f*Mathf.Max(0,h))+.036f*flank);
                }
                afterglow[i]=Mathf.Max(retain*afterglow[i],.16f*live);
                surfaceData[i]=new Vector4(surfaceData[i].x,slopeX,slopeZ,Mathf.Max(live,afterglow[i]*edgeWeight[i]));
            }
        }

        // Both hands share one release. Keep advancing the water and its collision boundary between strokes.
        float SwimStroke(float dt, float leftSpeed, float rightSpeed, float torsoSpeed, float interval, float spacing)
        {
            float speed=Mathf.Max(torsoSpeed,Mathf.Max(leftSpeed,rightSpeed));
            if (speed>.08f)
            {
                strokeTravel+=speed*dt;
                if (float.IsPositiveInfinity(strokeAge) || (strokeAge>=interval && strokeTravel>=spacing))
                {
                    strokeAge=0;
                    strokeTravel=0;
                    strokeUsesLeft=leftSpeed>=rightSpeed;
                }
            }
            float duration=Mathf.Min(.32f,.45f*interval);
            float phase=Mathf.Clamp01((strokeAge+.5f*dt)/duration);
            strokeAge+=dt;
            // A smooth push and release avoids the extra small fronts from a one-frame impulse.
            return 16f*phase*phase*(1f-phase)*(1f-phase);
        }

        void ApplyContact(Vector3 contact, Vector2 offset, Vector2 motion, float contactRadius, float dt, float force)
        {
            if (contact.y<=0) return;
            float speed=motion.magnitude;
            Vector2 forward=speed>.001f ? motion/speed : Vector2.right;
            Vector2 grid=(Horizontal(contact)-offset)/Cell-(Vector2)origin;
            float length=1.45f*contactRadius, width=1.65f*contactRadius;
            float reach = 2.5f*width/Cell;
            float impulse=Mathf.Min(speed*speed,15f)*contact.y*dt*force;
            int x0=Mathf.Max(1,Mathf.FloorToInt(grid.x-reach)), x1=Mathf.Min(Size-2,Mathf.CeilToInt(grid.x+reach));
            int y0=Mathf.Max(1,Mathf.FloorToInt(grid.y-reach)), y1=Mathf.Min(Size-2,Mathf.CeilToInt(grid.y+reach));
            for (int y=y0;y<=y1;y++)
            for (int x=x0;x<=x1;x++)
            {
                float dx=(x-grid.x)*Cell, dy=(y-grid.y)*Cell;
                // Fractional occupied cells keep the moving boundary smooth at sub-cell speeds.
                int index=y*Size+x;
                float cover=Mathf.Clamp01(.5f+(contactRadius-Mathf.Sqrt(dx*dx+dy*dy))/Cell)*contact.y;
                solid[index]=Mathf.Max(solid[index],cover);
                float along=(dx*forward.x+dy*forward.y)/length;
                float across=(dy*forward.x-dx*forward.y)/width;
                float q=along*along+across*across;
                if (q>=6.25f) continue;
                float kernel=Mathf.Exp(-q);
                velocity[index] += impulse*along*kernel*2.8f;
                float stir=Mathf.Min(speed,4f)*contact.y*(1-cover)*kernel;
                afterglow[index]+=dt*2.8f*stir*Mathf.Max(0,.035f-afterglow[index]);
            }
        }

        void Propagate(float dt)
        {
            float factor=waveSpeed*waveSpeed*dt/(Cell*Cell);
            for (int y=1;y<Size-1;y++)
            for (int x=1;x<Size-1;x++)
            {
                int i=y*Size+x;
                float h=height[i], cover=solid[i];
                // The same open fraction on both sides of a face blocks transmission through the body.
                float lap=(1-Mathf.Max(cover,solid[i-1]))*(height[i-1]-h)
                        + (1-Mathf.Max(cover,solid[i+1]))*(height[i+1]-h)
                        + (1-Mathf.Max(cover,solid[i-Size]))*(height[i-Size]-h)
                        + (1-Mathf.Max(cover,solid[i+Size]))*(height[i+Size]-h);
                velocity[i]=(velocity[i]+factor*lap)/(1+dt*(2.2f+sponge[i]+18*cover));
            }
            for (int i=0;i<height.Length;i++)
            {
                height[i]=(height[i]+dt*velocity[i])/(1+dt*(.70f+sponge[i]+18*solid[i]));
            }
        }

        public float Height(Vector2 position)
        {
            if (!Active) return 0;
            Vector2 p=(position-waterOffset)/Cell-(Vector2)origin;
            int x=Mathf.FloorToInt(p.x), y=Mathf.FloorToInt(p.y);
            if (x<0 || y<0 || x>=Size-1 || y>=Size-1) return 0;
            Vector4 wx=CubicWeights(p.x-x), wy=CubicWeights(p.y-y);
            float result=0;
            for (int row=0;row<4;row++)
            {
                int first=Mathf.Clamp(y+row-1,0,Size-1)*Size;
                for (int col=0;col<4;col++)
                    result+=wy[row]*wx[col]*surfaceData[first+Mathf.Clamp(x+col-1,0,Size-1)].x;
            }
            return result;
        }

        static Vector4 CubicWeights(float t)
        {
            float u=1-t;
            return new Vector4(u*u*u,4-6*t*t+3*t*t*t,4-6*u*u+3*u*u*u,t*t*t)/6f;
        }
        public void Bind(MaterialPropertyBlock block)
        {
            block.SetTexture("_WadingHeight",texture);
            block.SetVector("_WadingOffset",new Vector4(waterOffset.x,waterOffset.y,0,0));
            block.SetInt("_WadingWakePointCount",wakePointCount);
            block.SetVectorArray("_WadingWakePath",wakePath);
            block.SetVector("_WadingGrid",new Vector4(waterOffset.x+(origin.x-.5f)*Cell,waterOffset.y+(origin.y-.5f)*Cell,1f/(Size*Cell),Cell));
        }
    }
}
