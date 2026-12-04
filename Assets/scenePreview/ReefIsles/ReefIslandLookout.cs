using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seaside.ReefIsles
{
    [DisallowMultipleComponent]
    public sealed class ReefIslandLookout : MonoBehaviour
    {
        [System.Serializable] public struct Lookout
        {
            public string name;
            public Vector3 eye, target;
            [Range(0, 24)] public float hour;
        }
        public Camera sceneCamera;
        public IslandDayNightManager clock;
        public GameObject beachWalker;
        public Lookout[] views;
        IIslandSeaSurface sea;
        IslandWalkPlayer player;
        float lookoutFov, lookoutNearClip;
        int lastLookout;
        float walkHeading;

        void Awake()
        {
            player = beachWalker.GetComponent<IslandWalkPlayer>();
            sea = GetComponentInChildren<IIslandSeaSurface>();
            lookoutFov = sceneCamera.fieldOfView;
            lookoutNearClip = sceneCamera.nearClipPlane;
            walkHeading = beachWalker.transform.eulerAngles.y;
        }

        void Start() => BeginWalk();

        public void BeginWalk()
        {
            if (!player || beachWalker.activeSelf) return;
            beachWalker.SetActive(true);
            player.Initialize(sceneCamera, beachWalker.transform.position, walkHeading);
            sea?.BeginWalk(player.GetComponent<CharacterController>(), sceneCamera);
        }

        public void Show(int index)
        {
            if (views == null || index < 0 || index >= views.Length) return;
            lastLookout = index;
            var view = views[index];
            if (beachWalker && beachWalker.activeSelf)
            {
                walkHeading = sceneCamera.transform.eulerAngles.y;
                beachWalker.SetActive(false);
                if (Application.isPlaying)
                {
                    sea?.ResetInteraction(InteractionReset.WalkEnded);
                    sceneCamera.fieldOfView = lookoutFov;
                    sceneCamera.nearClipPlane = lookoutNearClip;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            sceneCamera.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target-view.eye));
            clock.SetHour(view.hour);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.tabKey.wasPressedThisFrame)
            {
                if (beachWalker.activeSelf) Show(lastLookout);
                else BeginWalk();
            }
            if (keys.digit1Key.wasPressedThisFrame) Show(0);
            if (keys.digit2Key.wasPressedThisFrame) Show(1);
            if (keys.digit3Key.wasPressedThisFrame) Show(2);
            if (keys.digit4Key.wasPressedThisFrame) BeginWalk();
            if (player && player.isActiveAndEnabled && keys.vKey.wasPressedThisFrame)
                player.SetThirdPerson(!player.ThirdPerson);
        }
    }
}
