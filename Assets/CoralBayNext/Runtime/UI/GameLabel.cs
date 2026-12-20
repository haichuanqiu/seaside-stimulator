using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // One-shot defaults. A presenter may have populated the control before it became active.
    [DefaultExecutionOrder(-10000), DisallowMultipleComponent]
    public sealed class GameLabel : MonoBehaviour
    {
        [SerializeField] string key;
        public string Key => key;

        void Awake()
        {
            string value = GameText.Get(key);
            if (TryGetComponent(out InputField field))
            {
                if (string.IsNullOrEmpty(field.text)) field.SetTextWithoutNotify(value);
            }
            else if (TryGetComponent(out Text label))
            {
                if (string.IsNullOrEmpty(label.text)) label.text = value;
            }
            else if (TryGetComponent(out TMP_Text tmp))
            {
                if (string.IsNullOrEmpty(tmp.text)) tmp.text = value;
            }
            else if (TryGetComponent(out TextMesh mesh) && string.IsNullOrEmpty(mesh.text))
                mesh.text = value;
        }

#if UNITY_EDITOR
        public static void Assign(Component target, string textKey)
        {
            if (!GameText.Contains(textKey))
                throw new System.ArgumentException("Unknown GameText key: " + textKey, nameof(textKey));
            // Setup tools may clone a control which already contains preview text.
            switch (target)
            {
                case InputField field: field.SetTextWithoutNotify(string.Empty); break;
                case Text label: label.text = string.Empty; break;
                case TMP_Text tmp: tmp.text = string.Empty; break;
                case TextMesh mesh: mesh.text = string.Empty; break;
                default: throw new System.ArgumentException("Expected a text control", nameof(target));
            }
            UnityEditor.EditorUtility.SetDirty(target);
            if (!target.TryGetComponent(out GameLabel binding))
                binding = target.gameObject.AddComponent<GameLabel>();
            binding.key = textKey;
            UnityEditor.EditorUtility.SetDirty(binding);
        }
#endif
    }
}
