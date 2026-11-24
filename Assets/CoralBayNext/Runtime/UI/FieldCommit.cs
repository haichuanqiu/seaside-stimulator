using System;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    internal static class FieldCommit
    {
        // Refreshes use SetTextWithoutNotify, so focus changes alone never create an edit.
        public static void Bind(InputField field, Func<string> target, Action<string> commit)
        {
            string editedTarget = null;
            field.onValueChanged.AddListener(_ => editedTarget = target());
            field.onEndEdit.AddListener(text =>
            {
                string id = editedTarget;
                editedTarget = null;
                if (id != null && id == target() && !field.wasCanceled) commit(text);
            });
        }
    }
}
