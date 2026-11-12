using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Seaside.Management {
 // This presentation is self-contained so the builder can run without the management module.
 public sealed class InspirationList : MonoBehaviour {
  bool open;
  Font font;
  GUIStyle heading;
  GUIStyle text;

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Install() {
   if (SceneManager.GetActiveScene().name != "CoralAtelier") return;
   var host = new GameObject("Inspiration List");
   host.AddComponent<InspirationList>();
  }

  void Start() {
   font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" }, 18);
  }

  void Update() {
   var keyboard = Keyboard.current;
   if (keyboard != null && keyboard.iKey.wasPressedThisFrame) open = !open;
  }

  void OnGUI() {
   if (!font) return;
   if (heading == null) {
    heading = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, normal = { textColor = Color.white } };
    text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, wordWrap = true, normal = { textColor = Color.white } };
   }
   if (!open) {
    GUI.Label(new Rect(Screen.width / 2f - 65, Screen.height - 30, 130, 24), global::Seaside.LocalizedText.Get("bbf74d9f5128de47"), text);
    return;
   }
   var rect = new Rect(Screen.width / 2f - 210, Screen.height / 2f - 125, 420, 250);
   GUI.Box(rect, GUIContent.none);
   GUI.Label(new Rect(rect.x + 20, rect.y + 14, 380, 30), global::Seaside.LocalizedText.Get("f6f7d4ab9da9b7c9"), heading);
   GUI.Label(new Rect(rect.x + 20, rect.y + 56, 380, 48), global::Seaside.LocalizedText.Get("c29e16ebdcc41ebe"), text);
   GUI.Label(new Rect(rect.x + 20, rect.y + 116, 380, 48), global::Seaside.LocalizedText.Get("a6dd91aeb1b0db76"), text);
   GUI.Label(new Rect(rect.x + 20, rect.y + 190, 380, 40), global::Seaside.LocalizedText.Get("0429fa37f532cc18"), text);
  }
 }
}
