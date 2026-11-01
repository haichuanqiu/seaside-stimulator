using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Seaside {
public static class ResortSetup {
 [MenuItem("Coral Atelier/Create Resort Editor Scene")]
 public static void Create(){var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);new GameObject("Coral Atelier").AddComponent<ResortEditor>();var cam=new GameObject("Resort Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.gameObject.AddComponent<AudioListener>();EditorSceneManager.SaveScene(scene,"Assets/Scenes/CoralAtelier.unity");EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/CoralAtelier.unity",true)};Selection.activeObject=GameObject.Find("Coral Atelier");}
}
}
