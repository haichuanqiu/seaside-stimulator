using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlWater
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class GoodWaterBeachWalk : MonoBehaviour
    {
        CharacterController walker;
        GoodWaterSurface water;
        Camera view;
        Vector3 overviewPosition;
        Quaternion overviewRotation;
        bool overview;
        float yaw, pitch = 16f, verticalSpeed;
        [Header("Sand tracks")]
        [SerializeField, Min(0.1f)] float stepSpacing = 0.72f;
        [SerializeField, Min(0f)] float imprintDepth = 0.065f;
        [SerializeField, Range(0f, 1f)] float waterPerStep = 0.13f;
        [SerializeField, Range(0f, 1f)] float carriedWater;
        public float CarriedWater => carriedWater;
        readonly GoodWaterSandTracks tracks = new GoodWaterSandTracks();

        void Start()
        {
            walker = GetComponent<CharacterController>();
            tracks.Reset(carriedWater);
            view = Camera.main;
            if (!view)
            {
                Debug.LogError("Beach player requires a MainCamera in the preview.", this);
                enabled = false;
                return;
            }

            foreach (var surface in FindObjectsByType<GoodWaterSurface>(FindObjectsSortMode.None))
                if (surface.gameObject.scene == gameObject.scene)
                {
                    water = surface;
                    break;
                }

            if (water) water.firstPersonCamera = view;
            overviewPosition = view.transform.position;
            overviewRotation = view.transform.rotation;
            yaw = transform.eulerAngles.y;
            FollowPlayer();
        }

        void OnEnable()
        {
            if (water && view && !overview) water.firstPersonCamera = view;
        }

        void OnDisable()
        {
            if (water && water.firstPersonCamera == view) water.firstPersonCamera = null;
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.tabKey.wasPressedThisFrame)
            {
                overview = !overview;
                if (water) water.firstPersonCamera = overview ? null : view;
                if (overview)
                    view.transform.SetPositionAndRotation(overviewPosition, overviewRotation);
            }
            if (overview)
            {
                UpdateCarriedWater(WaterDepth(), Time.deltaTime);
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * 0.16f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.16f, 3f, 72f);
            }

            var direction = Vector3.zero;
            if (keys != null)
            {
                direction.x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
                direction.z = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            }

            MovePlayer(direction, Time.deltaTime);
        }

        float WaterDepth() => water ? water.SampleHeight(transform.position) - transform.position.y : 0f;

        void UpdateCarriedWater(float depth, float dt)
        {
            carriedWater = tracks.UpdateMoisture(depth, dt);
        }

        void MovePlayer(Vector3 direction, float dt)
        {
            Vector3 start = transform.position;
            float depth = WaterDepth();
            UpdateCarriedWater(depth, dt);
            bool swimming = depth > 0.95f;
            if (swimming)
                verticalSpeed = Mathf.Clamp((depth - 1.02f) * 4f, -1f, 2f);
            else
                verticalSpeed = Mathf.Max(-15f, (walker.isGrounded ? -1f : verticalSpeed) - 15f * dt);

            float speed = Mathf.Lerp(3.3f, 1.9f, Mathf.Clamp01(depth));
            Vector3 motion = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(direction, 1f) * speed;
            walker.Move((motion + Vector3.up * verticalSpeed) * dt);
            tracks.Record(water, walker, start, transform.position, !swimming, stepSpacing, imprintDepth, waterPerStep);
            carriedWater = tracks.CarriedWater;
        }

        void LateUpdate()
        {
            if (!overview) FollowPlayer();
        }

        void FollowPlayer()
        {
            Vector3 pivot = transform.position + Vector3.up * 1.15f;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 back = rotation * Vector3.back;
            float distance = 4.2f;
            if (Physics.SphereCast(pivot, 0.2f, back, out var hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0.15f, hit.distance - 0.05f);
            view.transform.SetPositionAndRotation(pivot + back * distance, rotation);
        }
    }
}
