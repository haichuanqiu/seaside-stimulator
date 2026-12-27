using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class TitleSaveReset : MonoBehaviour
    {
        public Button open, cancel, confirm;
        public GameObject dialog;
        public Text message;
        ArrivalFlow flow;
        bool resetting;

        internal void Bind(ArrivalFlow arrival)
        {
            flow=arrival;
            open.onClick.AddListener(Ask);
            cancel.onClick.AddListener(Cancel);
            confirm.onClick.AddListener(ResetProgress);
        }

        void Ask()
        {
            if(resetting || flow.IsEntering || flow.islandController.CurrentIsland)return;
            message.text=$"将删除【{flow.ModeName}】的所有岛屿、建筑、背包、任务和照片。\n另一模式不受影响，清空后无法恢复。";
            dialog.SetActive(true);
        }

        void Update()
        {
            if(dialog.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame==true)Cancel();
        }

        void Cancel()
        {
            if(!resetting)dialog.SetActive(false);
        }

        void ResetProgress()
        {
            if(!dialog.activeInHierarchy || resetting || flow.IsEntering || flow.islandController.CurrentIsland)return;
            resetting=true;
            try
            {
                IslandSaveSlot.ClearCurrent();
            }
            catch(Exception error)
            {
                Debug.LogException(error,this);
                message.text="清空失败，请检查存档目录后重试。";
                resetting=false;
                return;
            }

            flow.ReleaseProfile();
            resetting=false;
            Cancel();
        }
    }
}
