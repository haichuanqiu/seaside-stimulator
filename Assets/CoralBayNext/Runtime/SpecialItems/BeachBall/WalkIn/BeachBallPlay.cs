using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed class BeachBallPlay
    {
        readonly IslandResident actor;
        readonly WalkBeachBall ball;
        readonly ResidentCatchGame game;
        internal BeachBallPlay(WalkBeachBall item, IslandResident host)
        {
            ball = item;
            actor = host;
            game = ResidentCatchGame.For(host.island);
        }
        IslandResident playmate, thrower;
        bool hostPlaying, guestPlaying;
        internal bool Includes(IslandResident guest) => guest == actor || guest == playmate;

        internal ResidentActivityPose PoseFor(IslandResident who, bool stationary)
        {
            if (!Includes(who)) return default;
            var pose = new ResidentActivityPose { faceTarget = thrower == who };
            if (ball.Holder == who.transform)
            {
                pose.motion = WalkMotion.Idle;
                pose.rightHandRadius = ball.BallRadius;
            }
            else if (stationary && !pose.faceTarget && (who == actor ? hostPlaying : guestPlaying))
                pose.motion = WalkMotion.Receive;
            return pose;
        }
        internal bool HasResident => actor && actor.isActiveAndEnabled;
        internal bool BelongsTo(IslandResident guest) => actor == guest;
        bool OwnsBall => ball && ball.ReservedBy(actor);
        bool pickedUp;
        bool ApproachingPickup => !pickedUp && OwnsBall && !ball.Holder;
        bool offered, joined, positioningBall;
        Vector3 pickupSpot, pickupStance;
        internal bool Offering => offered && !joined && !actor.partner && OwnsBall && (!ball.Holder || HoldingBall);
        float nextInvite, invitationAge;
        float lastSoloEffort = .5f;
        internal void FollowHand()
        {
            if (Offering && !actor.Paused)
            {
                invitationAge += actor.Delta;
                if (invitationAge >= nextInvite)
                {
                    nextInvite = invitationAge + .7f;
                    InviteNearBall();
                }
            }
            if (!positioningBall && ball.Holder && ball.Holder.TryGetComponent<IslandResident>(out var holder))
                ball.transform.position = holder.Hands.GripPoint(ball.Grip());
        }

        bool HoldingBall => ball && ball.Holder == actor.transform;
        internal bool Join()
        {
            if (!Offering) return false;
            joined = true;
            ball.PendingReturn = this;
            return true;
        }

        internal bool ApproachBall() => ApproachBall(actor);

        bool ApproachBall(IslandResident who)
        {
            if (ball.Holder) return false;
            var p = ball.transform.position;
            if (!who.CanNavigate) return false;
            if (Vector3.Distance(who.transform.position + Vector3.up * .9f, p) < 1.25f && who.Sees(ball))
            {
                who.StopRoute();
                return true;
            }
            // Sample a reachable stance beside the ball, regardless of what supports it.
            var toward = Vector3.ProjectOnPlane(who.transform.position - p, Vector3.up).normalized;
            if (toward.sqrMagnitude < .1f) toward = Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                var probe = p + Quaternion.Euler(0, i * 45, 0) * toward * .85f;
                probe.y = Mathf.Clamp(who.transform.position.y, p.y - 1.1f, p.y - ball.BallRadius);
                if (IslandResidents.Sample(probe, .8f, out var feet) &&
                    Vector3.Distance(feet + Vector3.up * .9f, p) < 1.5f && who.Route(feet, .25f)) return true;
            }
            return who.Route(p, 1.1f);
        }

        IEnumerator MoveBall(IslandResident who, Vector3 surfacePoint, bool placing)
        {
            positioningBall = true;
            try
            {
                bool StillHeld() => OwnsBall && who && ball.Holder == who.transform;
                yield return placing
                    ? who.PlaceItem(ball.transform, surfacePoint, ball.Grip(), StillHeld)
                    : who.PickUpItem(ball.transform, surfacePoint, ball.Grip(), StillHeld);
            }
            finally { positioningBall = false; }
        }

        IEnumerator ReturnBall()
        {
            if (!actor.Route(pickupStance, .65f)) yield break;
            yield return actor.Travel();
            if (!HoldingBall || !actor.arrived || Vector3.Distance(actor.transform.position + Vector3.up * .9f, pickupSpot) > 1.8f)
                yield break;
            if (Physics.CheckSphere(pickupSpot + Vector3.up * .04f, ball.BallRadius * .85f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) yield break;
            actor.FacePoint(pickupSpot);
            yield return MoveBall(actor, pickupSpot, true);
            if (HoldingBall)
            {
                ball.PutDown(actor.transform);
                ball.PendingReturn = null;
            }
        }

        internal IEnumerator FinishReturn()
        {
            try
            {
                if (OwnsBall && !ball.Holder) yield return RecoverBall();
                if (HoldingBall) yield return ReturnBall();
            }
            finally { EndBallGame(); }
        }

        static void SetChasePace(IslandResident who, Vector3 target)
        {
            var offset = target - who.transform.position;
            offset.y = 0f;
            // Keep running until close to the ball, even if it rolls across the start threshold.
            if (offset.sqrMagnitude >= 2.5f * 2.5f) who.SetRunning(true);
            else if (offset.sqrMagnitude <= 1.6f * 1.6f) who.SetRunning(false);
        }

        IEnumerator RecoverBall() => RecoverBall(actor, 22f);

        IEnumerator RecoverBall(IslandResident who, float timeout)
        {
            float untilRepath = 0;
            bool Participating() => who && who.isActiveAndEnabled && (who == actor || actor.partner == who);
            for (float t = 0; t < timeout && OwnsBall && Participating() && !ball.Holder; t += actor.Delta)
            {
                var position = ball.transform.position;
                SetChasePace(who, position);
                bool withinReach = Vector3.Distance(who.visual.position + Vector3.up * .9f, position) < 1.5f ||
                    Vector3.Distance(who.Hands.GripPoint(), position) < 1.1f;
                if (!actor.Paused && withinReach &&
                    (!Physics.Linecast(who.Hands.GripPoint(), position, out var obstruction, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || obstruction.transform.IsChildOf(ball.transform)) &&
                    ball.TryPack(who.transform))
                {
                    who.StopRoute();
                    who.SetRunning(false);
                    who.FacePoint(position);
                    yield return MoveBall(who, position, false);
                    yield break;
                }
                if (t >= untilRepath)
                {
                    if (!ApproachBall(who) && who.InWater)
                        who.Route(new Vector3(position.x, who.transform.position.y, position.z), 2f);
                    untilRepath = t + .55f;
                }
                yield return null;
            }
            if (Participating() && OwnsBall)
            {
                who.StopRoute();
                who.SetRunning(false);
            }
        }

        // Choose a visible apex above both hands and solve the two halves of the flight.
        static bool ThrowAt(IslandResident who, WalkBeachBall item, Vector3 target, float arcHeight = .85f)
        {
            who.FacePoint(target);
            var start = who.Hands.GripPoint(item.Grip());
            float apex = Mathf.Max(start.y, target.y) + arcHeight;
            float gravity = Mathf.Max(.1f, -Physics.gravity.y);
            float rise = Mathf.Sqrt(2f * (apex - start.y) / gravity);
            float fall = Mathf.Sqrt(2f * (apex - target.y) / gravity);
            var horizontal = Vector3.ProjectOnPlane(target - start, Vector3.up);
            float flight = rise + fall;
            // Compensate the beach ball's mild damping over the flight.
            var velocity = horizontal * (1f / flight + item.Damping * .5f)
                + Vector3.up * gravity * rise;
            return item.Throw(new Ray(start, velocity), who.transform, velocity);
        }

        bool PickSoloTarget(float distance, out Vector3 spot)
        {
            var origin = actor.transform.position;
            var heading = Vector3.ProjectOnPlane(actor.visual.forward,Vector3.up).normalized;
            var homeward = Vector3.ProjectOnPlane(pickupStance-origin,Vector3.up);
            if (homeward.magnitude + distance > 9f) heading = homeward.normalized;
            float angle = UnityEngine.Random.value < .75f ? UnityEngine.Random.Range(-55f,55f) :
                UnityEngine.Random.Range(65f,130f) * (UnityEngine.Random.value < .5f ? -1 : 1);
            for (int i = 0; i < 16; i++)
            {
                var dir = Quaternion.AngleAxis(angle + 45f*i, Vector3.up) * heading;
                var target = origin + dir * (i < 8 ? distance : UnityEngine.Random.Range(1.2f, 2f));
                if (Vector3.Distance(target, pickupStance) > 10f ||
                    !IslandResidents.Sample(target, 1.1f, out spot) || spot.y < actor.island.sea - .3f ||
                    Physics.Linecast(actor.Hands.GripPoint(), spot + Vector3.up, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || !actor.Route(spot, .35f)) continue;
                actor.StopRoute();
                return true;
            }
            // A narrow deck still has room for a short upward lob beside the resident.
            spot = origin;
            return false;
        }

        IEnumerator SoloToss(bool first)
        {
            // After a strong toss, favour a gentler one without enforcing a fixed sequence.
            float effort = Mathf.Clamp01(UnityEngine.Random.value + (.5f-lastSoloEffort)*.45f);
            bool canChase = PickSoloTarget(Mathf.Lerp(1.3f,7.2f,effort),out var spot);
            if (!canChase) spot += actor.visual.forward * .45f;
            actor.FacePoint(spot);
            if (!first && canChase && UnityEngine.Random.value < .55f &&
                actor.Route(Vector3.Lerp(actor.transform.position, spot, UnityEngine.Random.Range(.14f,.38f)), .7f))
            {
                for (float t = 0; t < 1.8f && actor.HasRoute && !joined && !actor.partner; t += actor.Delta)
                    yield return null;
                actor.StopRoute();
            }
            if (joined || actor.partner || !HoldingBall) yield break;
            actor.FacePoint(spot);
            thrower = actor;
            float range = Vector3.ProjectOnPlane(spot-actor.transform.position,Vector3.up).magnitude;
            effort = Mathf.InverseLerp(.6f,7.2f,range);
            float windup = Mathf.Lerp(.27f,.52f,effort) * UnityEngine.Random.Range(.92f,1.08f);
            float arc = UnityEngine.Random.value < .32f ? UnityEngine.Random.Range(1.35f,2.05f) :
                Mathf.Lerp(.32f,.98f,effort) * UnityEngine.Random.Range(.8f,1.17f);
            actor.avatar.BeginSoloLob(effort,windup);
            yield return actor.Rest(windup);
            if (HoldingBall && !joined && !actor.partner)
            {
                if (!ThrowAt(actor, ball, spot + Vector3.up * ball.BallRadius, arc))
                {
                    thrower = null;
                    // The hand may be against the table or a wall. Step clear before the next wind-up.
                    if (canChase && actor.Route(spot, .35f))
                    {
                        for (float t = 0; t < 2f && actor.HasRoute && !joined && !actor.partner; t += actor.Delta)
                            yield return null;
                        actor.StopRoute();
                    }
                    else offered = false;
                    yield break;
                }
                lastSoloEffort = effort;
                thrower = null;
                if (canChase) actor.Route(spot, .7f);
                for (float t = 0; t < 3f && OwnsBall && ball.InFlight; t += actor.Delta)
                {
                    if (canChase) SetChasePace(actor, spot);
                    yield return null;
                }
                if (OwnsBall && !ball.Holder) yield return RecoverBall();
                actor.SetRunning(false);
            }
            thrower = null;
        }

        static bool TryCatchIncoming(IslandResident who, WalkBeachBall item)
        {
            var chest = who.transform.position + Vector3.up * 1.3f;
            var offset = item.transform.position - chest;
            who.FacePoint(item.transform.position);
            if ((offset.sqrMagnitude < 1f || Vector3.Distance(item.transform.position, who.Hands.GripPoint()) < .9f) &&
                who.Sees(item) && item.TryPack(who.transform)) return true;

            // Step toward the predicted pass only when it is heading into reach.
            var velocity = item.Velocity;
            float ahead = Mathf.Clamp(Vector3.Dot(-offset, velocity) / Mathf.Max(.01f, velocity.sqrMagnitude), 0, .4f);
            var step = Vector3.ProjectOnPlane(offset + velocity * ahead, Vector3.up);
            if (step.sqrMagnitude > .5f && step.sqrMagnitude < 6.25f && !who.HasRoute)
                who.Route(who.transform.position + step, .65f);
            return false;
        }

        bool InMatch => OwnsBall && joined && game && game.IsActive(actor) && actor.island.player &&
            Vector3.Distance(actor.island.player.transform.position, actor.transform.position) < 15f;

        IEnumerator PlayerCatch()
        {
            var player = actor.island.player.transform;
            int misses = 0;
            while (InMatch && HoldingBall && misses < 3)
            {
                actor.FacePoint(player.position);
                game.Prompt(GameText.Get("BeachBallPlay.PlayerCatch"));
                yield return actor.Rest(.65f);
                if (!InMatch) yield break;
                thrower = actor;
                actor.avatar.BeginLob();
                for (float windup = 0; windup < .4f && InMatch; windup += actor.Delta)
                {
                    actor.FacePoint(player.position);
                    yield return null;
                }
                thrower = null;
                if (!InMatch || !ThrowAt(actor, ball, player.position + Vector3.up * 1.35f)) yield break;

                // The ordinary empty hand and held item own all player input and inventory changes.
                for (float t = 0; InMatch && t < 30f; t += actor.Delta)
                {
                    actor.FacePoint(player.position);
                    if (ball.Holder == player)
                        game.Prompt(GameText.Get("BeachBallPlay.PlayerCatch.2"));
                    else if (!ball.InFlight) break;
                    else if (ball.LastThrower == player)
                    {
                        bool cleanExchange = ball.CaughtFrom == actor.transform;
                        if (!actor.Paused && TryCatchIncoming(actor, ball))
                        {
                            if (cleanExchange && ball.CaughtFrom == player)
                            {
                                misses = 0;
                                if (game.Score(actor)) yield break;
                            }
                            break;
                        }
                    }
                    yield return null;
                }
                actor.StopRoute();
                if (!InMatch) yield break;
                if (ball.Holder && !HoldingBall)
                {
                    game.End(actor, GameText.Get("BeachBallPlay.PlayerCatch.3"));
                    yield break;
                }
                if (!HoldingBall)
                {
                    misses++;
                    if (misses >= 3)
                    {
                        game.End(actor, GameText.Get("BeachBallPlay.PlayerCatch.4"));
                        yield break;
                    }
                    game.Prompt(GameText.Get("BeachBallPlay.PlayerCatch.5"));
                    yield return RecoverBall();
                }
            }
        }

        const float PartnerSpacing = 7.5f;
        const float InviteRadius = 20f;
        const float RunToGameDistance = 5f;
        Vector3 inviteOrigin;

        bool RouteForPass(IslandResident from, IslandResident to, out Vector3 target)
        {
            var start = to.transform.position;
            var across = Vector3.ProjectOnPlane(start - from.transform.position, Vector3.up).normalized;
            float side = Random.value < .5f ? -1f : 1f;
            float stride = Random.Range(3f, 3.6f);
            for (int i = 0; i < 6; i++)
            {
                // Try both sides, then diagonals toward and away from the thrower.
                var heading = Quaternion.AngleAxis((65f + 25f * (i / 2)) * side, Vector3.up) * across;
                side = -side;
                if (!IslandResidents.Sample(start + heading * stride, .55f, out target) ||
                    target.y < actor.island.sea - .1f) continue;
                float spacing = Vector3.Distance(from.transform.position, target);
                if (spacing < 5.5f || spacing > 10f || Vector3.Distance(target, pickupStance) > 16f ||
                    Physics.Linecast(from.Hands.GripPoint(), target + Vector3.up * 1.3f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (to.CanWalkDirectlyTo(target) && to.Route(target, .25f)) return true;
            }
            target = default;
            return false;
        }

        IEnumerator ResidentPasses()
        {
            var guest = actor.partner;
            actor.FacePoint(guest.transform.position);
            while (OwnsBall && guest && guest.WavingTo(actor)) yield return null;
            if (!OwnsBall || !guest || actor.partner != guest) yield break;
            // Keep the accepted route unless the host moved to retrieve a solo toss.
            if ((actor.transform.position - inviteOrigin).sqrMagnitude > 1.5f * 1.5f && !RouteToGame(guest)) yield break;
            yield return guest.Travel(() => OwnsBall && actor.partner == guest);
            if (!OwnsBall || !guest || actor.partner != guest || !guest.arrived || !guest.Sees(ball)) yield break;
            guestPlaying = true;
            int exchanges = 0;
            int passLimit = 2 * Random.Range(2, 5);
            for (int pass = 0; pass < passLimit && OwnsBall && guest && actor.partner == guest; pass++)
            {
                var from = pass % 2 == 0 ? actor : guest;
                var to = pass % 2 == 0 ? guest : actor;
                to.SetRunning(true);
                if (!RouteForPass(from, to, out var landing)) break;
                var aim = landing + Vector3.up * 1.3f;
                // Occasionally lead the runner a little too far. A good catch is still possible.
                if (Random.value < .22f)
                {
                    var lead = Vector3.ProjectOnPlane(landing - to.transform.position, Vector3.up).normalized;
                    var longPass = landing + lead * Random.Range(1.3f, 2.2f);
                    if (IslandResidents.Sample(longPass, .55f, out var ground) && ground.y > actor.island.sea - .1f &&
                        to.CanWalkDirectlyTo(ground) && !Physics.Linecast(from.Hands.GripPoint(), ground + Vector3.up,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) aim = ground + Vector3.up;
                }
                from.FacePoint(aim);
                thrower = from;
                from.avatar.BeginLob();
                yield return actor.Rest(.35f);
                if (!OwnsBall || !actor.partner) yield break;
                thrower = null;
                if (!ThrowAt(from, ball, aim)) break;
                for (float t = 0; t < 2f && actor.partner && OwnsBall && ball.InFlight; t += actor.Delta)
                {
                    if (!actor.Paused && TryCatchIncoming(to, ball)) break;
                    yield return null;
                }
                if (!actor.partner || !OwnsBall) yield break;
                to.StopRoute();
                if (!ball.Holder)
                {
                    from.FacePoint(ball.transform.position);
                    yield return RecoverBall(to, 8f);
                }
                if (!OwnsBall || !guest || actor.partner != guest || ball.Holder != to.transform) break;
                exchanges++;
            }
            if (!OwnsBall || !guest || actor.partner != guest || exchanges < 2 || !HoldingBall || Random.value >= .55f) yield break;
            hostPlaying = guestPlaying = false;
            actor.SetRunning(false);
            guest.SetRunning(false);
            if (!guest.RouteBeside(actor)) yield break;
            actor.FacePoint(guest.transform.position);
            yield return guest.Travel(() => OwnsBall && actor.partner == guest);
            if (OwnsBall && guest && actor.partner == guest && guest.arrived &&
                Vector3.Distance(actor.transform.position, guest.transform.position) <= 2.8f && guest.CanSeeNeighbor(actor))
                yield return ResidentConversation.Exchange(actor, guest, Random.Range(2, 4));
        }

        internal void ReleasePlaymate()
        {
            var guest = playmate;
            playmate = null;
            guestPlaying = false;
            if (thrower == guest) thrower = null;
            if (!guest || actor.partner != guest) return;
            if (ball && ball.Holder == guest.transform) ball.PutDown(guest.transform);
            actor.EndPair(ball, Random.Range(8f, 18f));
        }
        bool InviteNearBall()
        {
            // Redirect another pickup first, even when an idle spectator is closer.
            for (int pass = 0; pass < 2; pass++)
            foreach (var other in actor.island.guests)
            {
                if (!other || other == actor) continue;
                var pickup = (other.Item as WalkBeachBall)?.Play;
                if (pass == 0 ? pickup == null || !pickup.ApproachingPickup : !other.CanJoin) continue;
                if (TryInvite(other, pickup)) return true;
            }
            return false;
        }

        bool TryInvite(IslandResident other, BeachBallPlay pickup)
        {
            var origin = actor.transform.position;
            if (!Offering || other.partner || other.InWater || !other.ReadyToSocialize ||
                ball.Interest(other.Age, other.island.Hour) <= 0 ||
                (other.transform.position - origin).sqrMagnitude > InviteRadius * InviteRadius || !other.Sees(ball)) return false;
            if (!actor.TryPairWith(other, ball, () => RouteToGame(other), pickup?.ball, true)) return false;
            if (pickup != null && pickup.ApproachingPickup) pickup.ball.Release(other);
            playmate = other;
            inviteOrigin = origin;
            return true;
        }

        bool RouteToGame(IslandResident other)
        {
            var origin = actor.transform.position;
            var direction = Vector3.ProjectOnPlane(other.transform.position - origin, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = actor.transform.forward;
            for (int i = 0; i < 6; i++)
            {
                var target = origin + Quaternion.Euler(0, 60 * i, 0) * direction * PartnerSpacing;
                if (!IslandResidents.Sample(target, .65f, out var spot) || spot.y < actor.island.sea - .15f ||
                    Physics.Linecast(origin + Vector3.up, spot + Vector3.up, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || !other.Route(spot, .35f)) continue;
                other.RunForRoute(RunToGameDistance);
                return true;
            }
            return false;
        }

        bool JoinNearbyGame()
        {
            foreach (var host in actor.island.guests)
                if (host && host != actor && host.Item is WalkBeachBall item && item.Play != null &&
                    item.Play.TryInvite(actor, this)) return true;
            return false;
        }

        internal IEnumerator PlayCatch()
        {
            try
            {
                // A rolling ball may have moved since it was first spotted.
                for (int attempt = 0; attempt < 3 && OwnsBall; attempt++)
                {
                    if (JoinNearbyGame()) yield break;
                    yield return actor.Travel(() => OwnsBall);
                    if (!OwnsBall || !actor.arrived || !actor.Sees(ball)) yield break;
                    if (Vector3.Distance(actor.transform.position + Vector3.up * .9f, ball.transform.position) < 1.5f) break;
                    if (attempt == 2 || !ApproachBall()) yield break;
                }
                if (!OwnsBall || JoinNearbyGame() || !ball.TryPack(actor.transform)) yield break;
                pickedUp = true;
                pickupSpot = ball.transform.position;
                pickupStance = actor.transform.position;
                hostPlaying = true;
                actor.FacePoint(pickupSpot);
                offered = true;
                InviteNearBall();
                nextInvite = .7f;
                yield return MoveBall(actor, pickupSpot, false);
                bool first = true;
                while (offered && OwnsBall && HoldingBall && !joined && !actor.partner && invitationAge < 30f)
                {
                    yield return SoloToss(first);
                    first = false;
                }
                offered = false;
                if (joined)
                {
                    yield return PlayerCatch();
                    game.End(actor);
                }
                else if (actor.partner)
                {
                    if (HoldingBall) yield return ResidentPasses();
                    ReleasePlaymate();
                }
                hostPlaying = false;
                actor.StopRoute();
                actor.SetRunning(false);
                if (OwnsBall && !ball.Holder) yield return RecoverBall();
                if (HoldingBall) yield return ReturnBall();
            }
            finally { EndBallGame(); }
        }

        internal void EndBallGame()
        {
            if (!ball || ball.Play != this) return;
            if (game) game.End(actor);
            joined = offered = false;
            if (ball)
            {
                if (HoldingBall) ball.PutDown(actor.transform);
                ReleasePlaymate();
                ball.Release(actor);
            }
            positioningBall = hostPlaying = false;
            thrower = null;
            actor.RestFromSocializing(UnityEngine.Random.Range(8f, 18f));
            actor.StopRoute();
            actor.SetRunning(false);
        }

    }
}
