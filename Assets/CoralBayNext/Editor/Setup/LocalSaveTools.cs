using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    public static class LocalSaveTools
    {
        [MenuItem("Tools/Coral Bay/清除全部本地存档")]
        static void ClearLocalSaves()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("无法清除存档", "请先停止运行，避免游戏将内存中的数据重新写入存档。", "确定");
                return;
            }

            var directory = Application.persistentDataPath;
            if (string.IsNullOrWhiteSpace(directory))
            {
                EditorUtility.DisplayDialog("无法清除存档", "Unity 未提供本地存档目录。", "确定");
                return;
            }

            if (!EditorUtility.DisplayDialog("清除全部本地存档？",
                "将删除此项目的全部本地存档文件、照片和 PlayerPrefs，无法撤销。\n\n存档目录：\n" + directory,
                "删除全部", "取消")) return;

            try
            {
                if (Directory.Exists(directory))
                {
                    foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                    foreach (var subdirectory in Directory.GetDirectories(directory)) Directory.Delete(subdirectory, true);
                }
                PlayerPrefs.DeleteAll();
                PlayerPrefs.Save();
                EditorUtility.DisplayDialog("已清除本地存档", "本项目的本地存档和 PlayerPrefs 已清除。", "确定");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorUtility.DisplayDialog("清除未完成", "部分数据可能已被删除。\n" + error.Message, "确定");
            }
        }
    }
}
