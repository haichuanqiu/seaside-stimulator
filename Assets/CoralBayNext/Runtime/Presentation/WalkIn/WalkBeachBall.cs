using UnityEngine;

namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(MeshRenderer))]
    public sealed class WalkBeachBall : MonoBehaviour, IIslandInteraction
    {
        Rigidbody body;
        SphereCollider shell;
        CharacterController ignoredWalker;
        MeshRenderer skin;
        Vector3 home;
        Quaternion facing;
        bool walking, packed;
        public Sprite icon;
        float Radius => shell.radius * Mathf.Abs(transform.lossyScale.x);

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            shell = GetComponent<SphereCollider>();
            skin = GetComponent<MeshRenderer>();
            home = transform.localPosition;
            facing = transform.localRotation;
        }

        void FixedUpdate()
        {
            var player = IslandWalkPlayer.Active;
            if (!player)
            {
                if (walking) ResetEntity();
                return;
            }
            if (!walking)
            {
                if (!GetComponentInParent<NodeView>()) return;
                walking = true;
                body.isKinematic = false;
            }
            if (packed) return;
            var p = body.worldCenterOfMass;
            float radius = Radius;
            float level = WalkWater.PoolSurface(p-Vector3.up*radius,out var pool)
                ? pool : WalkWater.SeaHeight(p,Time.time,WalkWater.MeanSeaLevel);
            float depth = (level + radius - p.y) / Mathf.Max(.01f,radius);
            IgnoreWalker(depth > 0f ? player.GetComponent<CharacterController>() : null);
            if (depth <= 0f) return;
            float immersion = Mathf.Clamp01(depth);
            var drift = player.Paused || player.MenuOpen ? Vector3.zero :
                WalkFloatingProp.AvoidPlayer(Vector3.zero, p, radius, level, player);
            var drag = (Vector3.ClampMagnitude(drift, .8f) - body.linearVelocity) * (3.2f * immersion);
            body.AddForce(Vector3.up * (-Physics.gravity.y * 4f * immersion) + drag, ForceMode.Acceleration);
        }

        void IgnoreWalker(CharacterController walker)
        {
            if (walker == ignoredWalker) return;
            if (ignoredWalker && shell.enabled) Physics.IgnoreCollision(shell, ignoredWalker, false);
            ignoredWalker = walker;
            if (walker) Physics.IgnoreCollision(shell, walker, true);
        }

        internal void Pack()
        {
            IgnoreWalker(null);
            walking = true;
            packed = true;
            StopBody();
            shell.enabled = skin.enabled = false;
        }

        void StopBody()
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }

        internal bool Throw(Camera camera, Transform player)
        {
            if (!packed) return false;
            var ray = camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
            float radius = Radius;
            float distance = .65f + radius;
            var spawn = ray.GetPoint(distance);
            foreach (var obstacle in Physics.OverlapCapsule(ray.origin,spawn,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (!obstacle.transform.IsChildOf(player)) return false;
            body.position = spawn;
            transform.position = spawn;
            packed = false;
            shell.enabled = skin.enabled = true;
            body.isKinematic = false;
            body.linearVelocity = ray.direction * 8f + Vector3.up * 1.5f;
            body.angularVelocity = camera.transform.right * 5f;
            return true;
        }

        internal void ResetEntity()
        {
            if (!walking || !body) return;
            IgnoreWalker(null);
            StopBody();
            walking = packed = false;
            transform.SetLocalPositionAndRotation(home,facing);
            body.position = transform.position;
            body.rotation = transform.rotation;
            shell.enabled = skin.enabled = true;
        }

        void OnDisable() => ResetEntity();
        void IIslandInteraction.ResetInteraction(InteractionReset reason) => ResetEntity();
    }
}
