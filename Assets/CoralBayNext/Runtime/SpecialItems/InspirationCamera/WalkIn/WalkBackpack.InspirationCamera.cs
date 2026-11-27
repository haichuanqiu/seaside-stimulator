using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        int CameraSlot => quickSlots.Length - 1;
        [SerializeField] Button cameraButton;

        HeldInspirationCamera taskCamera;
        InspirationPanel assignment;
        bool CameraInHand => taskCamera && rightItem == taskCamera;

        [SerializeField] HeldInspirationCamera rightCamera;

        public HeldInspirationCamera EquipCamera(InspirationPanel owner, InspirationDefinition task, PhotoTaskChecker checker, bool draw)
        {
            if (!taskCamera)
            {
                taskCamera = Instantiate(rightCamera, rightCamera.transform.parent);
                taskCamera.Bind(owner, task, checker);
                assignment = owner;
                cameraButton.gameObject.SetActive(true);
                if (selectedSlot == CameraSlot) SelectSlot(-1);
                if (rightSlot == CameraSlot) SetRight(-1);
            }
            if (draw) SetRight(CameraSlot);
            RefreshSlots();
            SetCaptureHidden(false);
            return taskCamera;
        }

        public void ReleaseCamera()
        {
            if (CameraInHand)
            {
                rightItem = null;
                rightSlot = -1;
            }
            assignment = null;
            if (taskCamera)
            {
                taskCamera.gameObject.SetActive(false);
                Destroy(taskCamera.gameObject);
                taskCamera = null;
            }
            cameraButton.gameObject.SetActive(false);
            RefreshSlots();
            SetCaptureHidden(false);
        }
    }
}
