using CoralBayNext.Presentation;
using UnityEngine;

namespace CoralBayNext.Testing
{
    // Drive the actions after hardware input is decoded, even when Game View has no focus.
    internal sealed class LabPlayerInput
    {
        readonly IslandWalkPlayer player;
        readonly ResidentItem target;
        bool positioned;
        float nextPulse;

        internal LabPlayerInput(IslandWalkPlayer player, ResidentItem target)
        {
            this.player = player;
            this.target = target;
            nextPulse = Time.unscaledTime + .45f;
        }

        internal void Tick()
        {
            if (Time.unscaledTime < nextPulse) return;
            if (target is WalkSlide slide)
            {
                if (positioned) return;
                var body = player.GetComponent<CharacterController>();
                body.enabled = false;
                var forward = Vector3.ProjectOnPlane(slide.Direction, Vector3.up).normalized;
                player.transform.position = slide.UsePosition + forward * .18f + Vector3.up * .12f;
                body.enabled = true;
                Physics.SyncTransforms();
                positioned = true;
                return;
            }
            if (target is WalkFacility seat)
            {
                if (seat is RefreshmentTray && LabGame.Occupant(seat) == player) return;
                if (LabGame.Occupant(seat) != player)
                {
                    LabGame.LookAt(player, seat.UsePosition);
                    if (!LabGame.AimingAt(player, seat)) return;
                }
                LabGame.ConfirmFacility(player);
            }
            else if (target is WalkBeachBall ball)
            {
                if (LabGame.InFlight(ball)) return;
                if (LabGame.BallHolder(ball) == player.transform)
                    LabGame.LookAt(player, player.cameraAnchor.position + player.transform.forward * 5 + Vector3.up);
                else
                {
                    LabGame.LookAt(player, ball.GetComponent<SphereCollider>().bounds.center);
                    if (!Physics.Raycast(LabGame.Aim(player), out var hit, 3.5f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<WalkBeachBall>() != ball) return;
                }
                LabGame.Primary(player);
            }
            nextPulse = Time.unscaledTime + .55f;
        }
    }
}
