using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace PearlTide.Presentation
{
    public enum WalkMotion
    {
        Idle, Walk, Run, Jump, Fall, Watch, Carry, Throw, Pickup, SlideEnter, Slide, SlideExit, Land, Talk,
        Sit, Recline, Swim, Splash, Receive, Lie, FloatRing
    }

    [System.Serializable]
    internal sealed class WalkActionClips
    {
        public AnimationClip watch, carry, toss, pickup, slideEnter, slide, slideExit, land, talk;
    }

    internal interface IWalkItemPose
    {
        WalkMotion? EntryClip { get; }
        WalkMotion? ExitClip { get; }
        void ApplyPose(WalkAvatar avatar, Quaternion facing, WalkMotion motion);
    }

    internal sealed class WalkAvatar : IItemHands
    {
        readonly Transform model, leftArm, rightArm, leftElbow, rightElbow, leftThigh, rightThigh;
        internal const float StandingHeight = 1.93f;
        readonly Transform leftShin, rightShin, hips, neck, leftHand, rightHand, leftFoot, rightFoot;
        internal Animator Rig { get; }
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly AnimationLayerMixerPlayable layers;
        readonly AvatarMask throwMask;
        readonly AnimationClipPlayable upperThrow;
        readonly AnimationClip[] clips;
        WalkMotion previousMotion, previousClip, oneShot;
        WalkMotion? previousExitClip;
        float remaining;
        readonly Transform[] poseBones;
        readonly Quaternion[] startRotations;
        Vector3 lastPosition, startPosition, startHips;
        Quaternion lastRotation, startRotation;
        float transitionTime, transitionDuration;
        bool hasPose, restartBlend;
        readonly float standingAnkleHeight;
        static readonly Dictionary<GameObject, float> soleHeights = new();
        internal float StandingSoleHeight { get; }
        internal float LegLength => Vector3.Distance(leftThigh.position, leftShin.position)
            + Vector3.Distance(leftShin.position, leftFoot.position);
        float groundContactTime;
        float baseWalkCycleRate = 1f, lastWalkCycleRate = 1f;
        internal const float PickupDuration = .64f;
        float pickupTime = PickupDuration;
        bool pickupLeft;
        internal bool PickingUp => pickupTime < PickupDuration;
        System.Action<Quaternion> gesture;
        internal bool KeepsActionFacing => PickingUp || gesture != null;
        internal bool Throwing => (remaining > 0 && oneShot == WalkMotion.Throw) || gesture != null;

        public WalkAvatar(GameObject prefab, Transform parent, AnimationClip idle, AnimationClip walk,
            AnimationClip run, AnimationClip jump, AnimationClip fall, WalkActionClips actions, bool groundResident = false)
        {
            clips = new[] { idle, walk, run, jump, fall, actions.watch, actions.carry, actions.toss,
                actions.pickup, actions.slideEnter, actions.slide, actions.slideExit, actions.land, actions.talk };
            model = Object.Instantiate(prefab, parent, false).transform;
            model.localScale *= 1.25f;
            Rig = model.GetComponentInChildren<Animator>();
            Rig.runtimeAnimatorController = null;
            Rig.applyRootMotion = false;
            leftArm = Bone(HumanBodyBones.LeftUpperArm); rightArm = Bone(HumanBodyBones.RightUpperArm);
            leftElbow = Bone(HumanBodyBones.LeftLowerArm); rightElbow = Bone(HumanBodyBones.RightLowerArm);
            leftThigh = Bone(HumanBodyBones.LeftUpperLeg); rightThigh = Bone(HumanBodyBones.RightUpperLeg);
            leftShin = Bone(HumanBodyBones.LeftLowerLeg); rightShin = Bone(HumanBodyBones.RightLowerLeg);
            hips = Bone(HumanBodyBones.Hips); neck = Bone(HumanBodyBones.Neck);
            leftHand = Bone(HumanBodyBones.LeftHand); rightHand = Bone(HumanBodyBones.RightHand);
            leftFoot = Bone(HumanBodyBones.LeftFoot); rightFoot = Bone(HumanBodyBones.RightFoot);
            var bones = new List<Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var bone = Bone((HumanBodyBones)i);
                if (bone) bones.Add(bone);
            }
            poseBones = bones.ToArray();
            startRotations = new Quaternion[poseBones.Length];
            Rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Island character");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; ++i)
                if (clips[i]) graph.Connect(AnimationClipPlayable.Create(graph, clips[i]), 0, mixer, i);
            mixer.SetInputWeight(0, 1f);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(mixer, 0, layers, 0);
            layers.SetInputWeight(0, 1);
            throwMask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                throwMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (var part in new[] {AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.RightArm,
                AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers})
                throwMask.SetHumanoidBodyPartActive(part, true);
            if (actions.toss)
            {
                upperThrow = AnimationClipPlayable.Create(graph, actions.toss);
                graph.Connect(upperThrow, 0, layers, 1);
                layers.SetLayerMaskFromAvatarMask(1, throwMask);
            }
            AnimationPlayableOutput.Create(graph, "Character", Rig).SetSourcePlayable(layers);
            graph.Play();
            graph.Evaluate(0);
            standingAnkleHeight = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - parent.position.y;
            if (groundResident)
            {
                if (!soleHeights.TryGetValue(prefab, out float height))
                    soleHeights[prefab] = height = MeasureSoleHeight(parent);
                StandingSoleHeight = parent.TransformVector(Vector3.up * height).y;
            }
        }

        // Measure the idle mesh once per model. Humanoid ankle bones do not include shoe thickness.
        float MeasureSoleHeight(Transform parent)
        {
            float lowest = float.PositiveInfinity;
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                skin.BakeMesh(mesh);
                mesh.GetVertices(vertices);
                var toParent = parent.worldToLocalMatrix * skin.localToWorldMatrix;
                foreach (var vertex in vertices) lowest = Mathf.Min(lowest, toParent.MultiplyPoint3x4(vertex).y);
            }
            Object.Destroy(mesh);
            return float.IsPositiveInfinity(lowest) ? 0 : lowest;
        }

        Transform Bone(HumanBodyBones id) => Rig.GetBoneTransform(id);

        internal void ConfigureResidentGait(float walkSpeed, float runSpeed)
        {
            // Planted-foot speeds (m/s) of the island walk and run clips at unit humanoid scale.
            baseWalkCycleRate = walkSpeed / (2.28f * Rig.humanScale);
            if (clips[(int)WalkMotion.Run])
                mixer.GetInput((int)WalkMotion.Run).SetSpeed(runSpeed / (4.06f * Rig.humanScale));
        }

        internal void BeginPickup(bool left = false)
        {
            pickupLeft = left;
            pickupTime = 0;
            gesture = null;
            remaining = 0;
        }

        internal void Play(WalkMotion action, float speed = 1f)
        {
            if (action == WalkMotion.Pickup) { BeginPickup(); return; }
            if (action == WalkMotion.Throw) pickupTime = PickupDuration;
            if ((uint)action >= (uint)clips.Length) return;
            var clip = clips[(int)action];
            if (!clip) return;
            var input = mixer.GetInput((int)action);
            input.SetTime(0);
            input.SetSpeed(speed);
            if (action == WalkMotion.Throw && upperThrow.IsValid())
            {
                upperThrow.SetTime(0);
                upperThrow.SetSpeed(speed);
            }
            oneShot = action;
            remaining = clip.length / speed;
            restartBlend = true;
        }

        public void Update(Quaternion facing, bool visible, float speed, bool airborne,
            float verticalSpeed, float walkSpeed, float runSpeed, WalkMotion motion = WalkMotion.Idle, Vector3? supportHips = null,
            float rightRadius = 0, float leftRadius = 0, float walkCycleRate = 1f, IWalkItemPose itemPose = null, Vector3? swimHips = null, float animationDelta = -1f)
        {
            float poseDelta = animationDelta < 0 ? Time.deltaTime : animationDelta;
            model.gameObject.SetActive(visible);
            walkCycleRate *= baseWalkCycleRate;
            if (walkCycleRate != lastWalkCycleRate && clips[(int)WalkMotion.Walk])
            {
                mixer.GetInput((int)WalkMotion.Walk).SetSpeed(walkCycleRate);
                lastWalkCycleRate = walkCycleRate;
            }
            if (PickingUp)
            {
                pickupTime = Mathf.Min(PickupDuration, pickupTime + poseDelta);
                if (!airborne && !supportHips.HasValue && motion != WalkMotion.Swim)
                    motion = WalkMotion.Idle;
            }
            bool sitting = motion == WalkMotion.Sit || motion == WalkMotion.Recline;
            model.localPosition = Vector3.zero;
            float lean = motion == WalkMotion.Lie ? -77 : motion == WalkMotion.Recline ? -22 : motion == WalkMotion.Swim ? 76 : 0;
            bool changedMotion = motion != previousMotion;
            if (changedMotion)
            {
                if (supportHips.HasValue || sitting || motion == WalkMotion.Lie || motion == WalkMotion.Swim) remaining = 0;
                if (itemPose?.EntryClip is WalkMotion enter) Play(enter);
                else if (previousExitClip is WalkMotion exit && motion == WalkMotion.Idle) Play(exit);
            }
            if ((previousClip == WalkMotion.Fall || previousClip == WalkMotion.Jump) && !airborne && motion == WalkMotion.Idle)
            {
                remaining = 0;
                if (speed < .15f)
                {
                    Play(WalkMotion.Land, 2.2f);
                    remaining = Mathf.Min(remaining, .14f);
                    if (remaining > 0)
                        mixer.GetInput((int)WalkMotion.Land).SetTime(clips[(int)WalkMotion.Land].length - remaining * 2.2f);
                }
                groundContactTime = .36f;
            }
            if (oneShot == WalkMotion.Land && speed >= .15f) remaining = 0;
            previousMotion = motion;
            previousExitClip = itemPose?.ExitClip;
            var state = (int)motion >= clips.Length ? WalkMotion.Idle : motion;
            if (airborne) state = verticalSpeed > 0 ? WalkMotion.Jump : WalkMotion.Fall;
            else if (remaining > 0 && oneShot != WalkMotion.Throw) state = oneShot;
            remaining -= poseDelta;
            if (!clips[(int)state]) state = WalkMotion.Idle;
            if (state != previousClip && (state == WalkMotion.Jump || state == WalkMotion.Fall))
                mixer.GetInput((int)state).SetTime(0);
            if (visible && hasPose && (changedMotion || state != previousClip || restartBlend))
            {
                // Capture the displayed pose so an interrupted transition starts where it left off.
                for (int i = 0; i < poseBones.Length; i++) startRotations[i] = poseBones[i].localRotation;
                startHips = hips.localPosition;
                startPosition = model.parent.InverseTransformPoint(lastPosition);
                startRotation = lastRotation;
                transitionTime = 0;
                transitionDuration = changedMotion ? .30f : .16f;
            }
            restartBlend = false;
            previousClip = state;

            float walk = motion == WalkMotion.Idle && !PickingUp ? Mathf.Clamp01(speed / walkSpeed) : 0;
            float run = motion == WalkMotion.Idle && !PickingUp ? Mathf.InverseLerp(walkSpeed, runSpeed, speed) : 0;
            float blend = 1f - Mathf.Exp(-16f * poseDelta);
            layers.SetInputWeight(1, Mathf.Lerp(layers.GetInputWeight(1), remaining > 0 && oneShot == WalkMotion.Throw && !supportHips.HasValue ? 1 : 0, blend));
            for (int i = 0; i < clips.Length; ++i)
            {
                if (!clips[i]) continue;
                float target = state != WalkMotion.Idle ? (i == (int)state ? 1f : 0f) :
                    i == 0 ? 1f - walk : i == 1 ? walk - run : i == 2 ? run : 0f;
                mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), target, blend));
            }
            if (!visible) { hasPose = false; transitionDuration = 0; return; }
            // Sample the base clip before applying the contact pose, including when the camera is paused.
            graph.Evaluate(poseDelta);
            model.rotation = facing * Quaternion.Euler(lean, 0, 0);
            if (motion == WalkMotion.Lie)
            {
                // Follow the long axis of the fabric, with knees slightly raised in its sag.
                var knees = Quaternion.AngleAxis(-32, model.right);
                leftThigh.rotation = knees * leftThigh.rotation;
                rightThigh.rotation = knees * rightThigh.rotation;
                var shins = Quaternion.AngleAxis(22, model.right);
                leftShin.rotation = shins * leftShin.rotation;
                rightShin.rotation = shins * rightShin.rotation;
            }
            if (motion == WalkMotion.Swim)
            {
                // Anchor a horizontal swimmer at hip depth instead of rotating them around their feet.
                model.position += (swimHips ?? (model.parent.position + Vector3.up * (WalkWater.SurfaceFloatDepth - .30f))) - hips.position;
                SwimStroke(facing, Time.time * 3.2f);
            }
            if (sitting)
            {
                var bend = Quaternion.AngleAxis(-76, model.right);
                leftThigh.rotation = bend * leftThigh.rotation;
                rightThigh.rotation = bend * rightThigh.rotation;
                var kneeBend = Quaternion.AngleAxis(motion == WalkMotion.Recline ? 18 : 78, model.right);
                leftShin.rotation = kneeBend * leftShin.rotation;
                rightShin.rotation = kneeBend * rightShin.rotation;
            }
            if (motion == WalkMotion.Splash)
            {
                float sway = Mathf.Sin(Time.time * 2.5f);
                AimArm(leftArm, leftElbow, facing * new Vector3(-.45f, -.9f, .15f + .22f*sway));
                AimArm(rightArm, rightElbow, facing * new Vector3(.45f, -.9f, .15f - .22f*sway));
            }
            itemPose?.ApplyPose(this, facing, motion);
            gesture?.Invoke(facing);
            if (transitionTime < transitionDuration)
            {
                float t = Mathf.SmoothStep(0, 1, transitionTime / transitionDuration);
                model.localPosition = Vector3.Lerp(startPosition, model.localPosition, t);
                model.rotation = facing * Quaternion.Slerp(startRotation, Quaternion.Inverse(facing) * model.rotation, t);
                hips.localPosition = Vector3.Lerp(startHips, hips.localPosition, t);
                for (int i = 0; i < poseBones.Length; i++)
                {
                    var bone = poseBones[i];
                    bone.localRotation = Quaternion.Slerp(startRotations[i], bone.localRotation, t);
                }
                transitionTime += poseDelta;
            }
            if (PickingUp && !airborne && motion == WalkMotion.Idle && !supportHips.HasValue)
            {
                // One reach down and one rise, with the feet planted throughout.
                float phase = pickupTime / PickupDuration;
                float bend = Mathf.SmoothStep(0, 1, phase < .5f ? phase * 2f : (1f-phase) * 2f);
                BendToReach(facing, -58f * bend, 100f * bend, 48f * bend, model.parent.position.y + standingAnkleHeight, bend);
                var arm = pickupLeft ? leftArm : rightArm;
                var elbow = pickupLeft ? leftElbow : rightElbow;
                var rest = arm.rotation;
                AimArm(arm, elbow, facing * new Vector3(pickupLeft ? -.12f : .12f, -1, .48f));
                arm.rotation = Quaternion.Slerp(rest, arm.rotation, bend);
            }
            if (supportHips.HasValue) model.position += supportHips.Value - hips.position;
            else if (groundContactTime > 0 && !airborne && motion == WalkMotion.Idle)
            {
                float ankle = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                model.position += Vector3.up * (model.parent.position.y + standingAnkleHeight - ankle)
                    * Mathf.Clamp01(groundContactTime / .10f);
            }
            groundContactTime = Mathf.Max(0, groundContactTime - poseDelta);
            float gripBlend = 1 - Mathf.Exp(-18 * poseDelta);
            bool carry = !KeepsActionFacing && !Throwing && !supportHips.HasValue;
            rightGrip = Mathf.Lerp(rightGrip, carry && rightRadius > 0 ? 1 : 0, gripBlend);
            leftGrip = Mathf.Lerp(leftGrip, carry && leftRadius > 0 ? 1 : 0, gripBlend);
            PoseGrip(false, rightGrip, rightRadius, facing);
            PoseGrip(true, leftGrip, leftRadius, facing);
            lastPosition = model.position;
            lastRotation = Quaternion.Inverse(facing) * model.rotation;
            hasPose = true;
        }

        internal void Wave(Quaternion facing, float phase)
        {
            // Raise the elbow, wave the open forearm twice, then ease back into locomotion.
            float weight = Mathf.SmoothStep(0, 1, phase / .24f) * Mathf.SmoothStep(0, 1, (1f - phase) / .22f);
            float sway = Mathf.Sin(Mathf.InverseLerp(.18f, .83f, phase) * 4f * Mathf.PI);
            var upper = rightArm.rotation;
            AimArm(rightArm, rightElbow, facing * new Vector3(.8f, .32f, .3f));
            rightArm.rotation = Quaternion.Slerp(upper, rightArm.rotation, weight);
            var lower = rightElbow.rotation;
            AimArm(rightElbow, rightHand, facing * new Vector3(.08f + .46f * sway, 1f, .12f));
            rightElbow.rotation = Quaternion.Slerp(lower, rightElbow.rotation, weight);
        }

        void SwimStroke(Quaternion heading, float phase)
        {
            // Alternating crawl: reach forward, pull below the shoulder, recover out to the side.
            SwimSide(leftArm, leftElbow, leftHand, leftThigh, leftShin, leftFoot, -1, phase, heading);
            SwimSide(rightArm, rightElbow, rightHand, rightThigh, rightShin, rightFoot, 1, phase + Mathf.PI, heading);
            if (neck) neck.rotation = Quaternion.AngleAxis(-35, heading * Vector3.right) * neck.rotation;
        }

        static void SwimSide(Transform arm, Transform elbow, Transform hand, Transform thigh, Transform shin,
            Transform foot, float side, float phase, Quaternion heading)
        {
            float reach = Mathf.Cos(phase), lift = -Mathf.Sin(phase);
            AimArm(arm, elbow, heading * new Vector3(side * (.4f + .45f * Mathf.Max(0, lift)), lift * .8f, reach));
            AimArm(elbow, hand, heading * new Vector3(side * .2f, Mathf.Min(.1f, lift - .35f), Mathf.Cos(phase - .6f)));
            float kick = Mathf.Sin(phase * 3);
            AimArm(thigh, shin, heading * new Vector3(side * .1f, .19f * kick, -1));
            AimArm(shin, foot, heading * new Vector3(side * .08f, .20f + .27f * kick, -1));
        }

        static void ReachHand(Transform arm, Transform elbow, Transform hand, Vector3 reach, Vector3 outward, float weight)
        {
            if (weight < .002f) return;
            float upper = Vector3.Distance(arm.position,elbow.position), lower = Vector3.Distance(elbow.position,hand.position);
            if (Mathf.Min(upper,lower) < .001f) return;
            if (reach.sqrMagnitude < .000001f) return;
            var axis = reach.normalized;
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper-lower)+.0001f, upper+lower-.0001f);
            var pole = Vector3.ProjectOnPlane(outward,axis).normalized;
            float along = (upper*upper - lower*lower + distance*distance)/(2*distance);
            var target = arm.position + axis*distance;
            var bend = axis*along + pole*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            var rotation = arm.rotation;
            AimArm(arm,elbow,bend);
            arm.rotation = Quaternion.Slerp(rotation,arm.rotation,weight);
            rotation = elbow.rotation;
            AimArm(elbow,hand,target-elbow.position);
            elbow.rotation = Quaternion.Slerp(rotation,elbow.rotation,weight);
        }

        static void AimArm(Transform upper, Transform lower, Vector3 direction) =>
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, direction) * upper.rotation;

        public void Hide()
        {
            hasPose = false;
            transitionDuration = 0;
            model.gameObject.SetActive(false);
        }
        public void Dispose() { if (graph.IsValid()) graph.Destroy(); Object.Destroy(throwMask); }
        bool leftLob;
        float lobTime = 1f;
        float lobReach = 1f, lobRate = 1f;

        internal void BeginLob(bool left = false)
        {
            leftLob = left;
            lobTime = 0;
            gesture = PoseLob;
            lobRate = lobReach = 1f;
            remaining = 0;
            pickupTime = PickupDuration;
        }

        internal void BeginSoloLob(float effort, float windup)
        {
            BeginLob();
            lobReach = Mathf.Lerp(.56f,1f,effort);
            lobRate = .45f / windup;
        }

        internal void PoseReceiving(Quaternion facing, WalkMotion motion)
        {
            if (motion == WalkMotion.Receive && remaining <= 0)
            {
                AimArm(leftArm, leftElbow, facing * new Vector3(-.23f, 0, 1));
                AimArm(rightArm, rightElbow, facing * new Vector3(.23f, 0, 1));
            }
        }

        void PoseLob(Quaternion facing)
        {
            float lift = Mathf.SmoothStep(0, 1, (lobTime - .15f) / .30f);
            float weight = lobReach * Mathf.Min(Mathf.Clamp01(lobTime / .12f), Mathf.Clamp01((.72f-lobTime)/.20f));
            float side = leftLob ? -1 : 1;
            var arm = leftLob ? leftArm : rightArm;
            var elbow = leftLob ? leftElbow : rightElbow;
            var upper = arm.rotation;
            AimArm(arm, elbow, facing * Vector3.Lerp(new Vector3(.22f*side,-.85f,-.4f), new Vector3(.2f*side,.45f,.9f), lift));
            arm.rotation = Quaternion.Slerp(upper, arm.rotation, weight);
            var lower = elbow.rotation;
            AimArm(elbow, leftLob ? leftHand : rightHand, facing * Vector3.Lerp(new Vector3(.12f*side,-.4f,.8f), new Vector3(.1f*side,.85f,.7f), lift));
            elbow.rotation = Quaternion.Slerp(lower, elbow.rotation, weight);
            lobTime += Time.deltaTime * lobRate;
            if (lobTime >= .72f) gesture = null;
        }
        internal void PoseFloatRing(Quaternion facing)
        {
            float sweep = Mathf.Sin(Time.time * 2.4f);
            AimArm(leftArm, leftElbow, facing * new Vector3(-.8f,-.42f,.15f));
            AimArm(rightArm, rightElbow, facing * new Vector3(.8f,-.42f,.15f));
            AimArm(leftElbow, leftHand, facing * new Vector3(-.35f,-.18f,.65f + .24f*sweep));
            AimArm(rightElbow, rightHand, facing * new Vector3(.35f,-.18f,.65f - .24f*sweep));
            AimArm(leftThigh,leftShin,facing * new Vector3(-.1f,-1,.23f*sweep));
            AimArm(rightThigh,rightShin,facing * new Vector3(.1f,-1,-.23f*sweep));
        }
        internal Vector3 RefreshmentMouth(Vector3 serving, Quaternion facing, float reach, float nod)
        {
            // A low tray calls for bent knees on dry land. At swimming depth it is already at chest height.
            float bend = reach * Mathf.Clamp01((model.position.y + 1.1f - serving.y) / .9f);
            var axis = facing * Vector3.right;
            float ankle = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            BendToReach(facing, -65f * bend, 112f * bend, 50f * bend, ankle);
            if (neck) neck.rotation = Quaternion.AngleAxis(nod - 10f * bend, axis) * neck.rotation;
            return Bone(HumanBodyBones.Head).position + facing * new Vector3(0, .055f, .105f);
        }
        float rightGrip, leftGrip;

        void PoseGrip(bool left, float weight, float radius, Quaternion facing)
        {
            if (weight < .002f) return;
            var arm = left ? leftArm : rightArm;
            var elbow = left ? leftElbow : rightElbow;
            var hand = left ? leftHand : rightHand;
            float side = left ? -1f : 1f;
            float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
            var reach = facing * new Vector3(side * radius * .35f, -length * .57f, length * .50f);
            ReachFor(arm.position + reach, facing * new Vector3(side, -.5f, -.45f), weight, left);
        }

        public Vector3 GripPoint(ItemGrip grip = default)
        {
            var wrist = grip.left ? leftHand : rightHand;
            var elbow = grip.left ? leftElbow : rightElbow;
            return wrist.position + (wrist.position - elbow.position).normalized * grip.beyondWrist + model.up * grip.lift;
        }

        public Vector3 ReachFor(Vector3 worldPoint, Vector3 elbowDirection, float weight, bool left = false)
        {
            var arm = left ? leftArm : rightArm;
            var elbow = left ? leftElbow : rightElbow;
            var wrist = left ? leftHand : rightHand;
            ReachHand(arm, elbow, wrist, worldPoint - arm.position, elbowDirection, weight);
            return wrist.position;
        }

        void BendToReach(Quaternion facing, float thighAngle, float kneeAngle, float spineAngle,
            float ankleHeight, float plantWeight = 1f)
        {
            var axis = facing * Vector3.right;
            var thigh = Quaternion.AngleAxis(thighAngle, axis);
            var knee = Quaternion.AngleAxis(kneeAngle, axis);
            leftThigh.rotation = thigh * leftThigh.rotation;
            rightThigh.rotation = thigh * rightThigh.rotation;
            leftShin.rotation = knee * leftShin.rotation;
            rightShin.rotation = knee * rightShin.rotation;
            var spine = Bone(HumanBodyBones.Spine);
            spine.rotation = Quaternion.AngleAxis(spineAngle, axis) * spine.rotation;
            model.position += Vector3.up * (ankleHeight - Mathf.Min(leftFoot.position.y, rightFoot.position.y)) * plantWeight;
        }
    }
}
