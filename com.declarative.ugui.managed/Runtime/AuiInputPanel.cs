// SPDX-License-Identifier: MPL-2.0
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Armagan.AUI.Managed
{
    /// <summary>Native text-entry adapter for the original AUI input result contract.
    /// Existing explicitly wired scene panels remain supported. Otherwise the view
    /// lazily creates an editor over the baked input label, using its own font and layout.</summary>
    public sealed class AuiInputPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_InputField field;
        private AuiView target;
        private int elem;
        private int limit;
        private GameObject inlineEditor;
        private TMP_Text label;
        private bool labelWasEnabled;
        private bool inline;
        private bool closing;
        private bool editing;
        private bool invalidated;

        // A baked slot is not a data record. Invalidate before rebinding or
        // releasing it; defer teardown to avoid TMP reentrancy during updates.
        internal void InvalidateRange(AuiView view, int first, int count)
        {
            if (editing && target == view && elem >= first && elem - first < count)
                invalidated = true;
        }

        internal void InvalidateSubtree(AuiView view, GameObject root)
        {
            if (!editing || target != view || root == null || view.elemObjects == null ||
                elem < 0 || elem >= view.elemObjects.Length) return;
            var item = view.elemObjects[elem];
            if (item != null && (item == root || item.transform.IsChildOf(root.transform)))
                invalidated = true;
        }

        internal static AuiInputPanel Resolve(AuiView view)
        {
            if (!Application.isPlaying || view == null) return null;
            var existing = GameObject.Find("AUI Managed Input Panel");
            if (existing != null && existing.TryGetComponent<AuiInputPanel>(out var custom))
                return custom;
            var adapter = view.GetComponent<AuiInputPanel>();
            return adapter != null ? adapter : view.gameObject.AddComponent<AuiInputPanel>();
        }

        public void OpenTextMax(string initial, AuiView view, int id, int maxlength)
        {
            if (closing || view == null || !view.isActiveAndEnabled) return;
            if (editing) Cancel();
            if (EventSystem.current == null)
            {
                Debug.LogWarning("[AUI] Text input requires an active EventSystem with the project's input module.", view);
                return;
            }
            if (view.elemObjects == null || id < 0 || id >= view.elemObjects.Length ||
                view.elemObjects[id] == null || !view.elemObjects[id].activeInHierarchy) return;
            if (view.elemButtons[id] != null && !view.elemButtons[id].IsInteractable()) return;

            inline = panel == null || field == null;
            if (inline && !BuildInline(view, id)) return;
            target = view;
            editing = true;
            invalidated = false;
            elem = id;
            limit = Mathf.Max(0, maxlength);
            field.characterLimit = limit;
            field.SetTextWithoutNotify(initial ?? "");
            panel.SetActive(true);
            target.SetInputEditing(elem,true);
            RefreshInlineTint();
            field.Select();
            field.ActivateInputField();
        }

        private bool BuildInline(AuiView view, int id)
        {
            label = view.elemText[id];
            if (label == null || label.font == null)
            {
                Debug.LogWarning("[AUI] Text input needs a baked TMP label with a font.", view);
                return false;
            }

            inlineEditor = new GameObject("AUI Text Editor", typeof(RectTransform), typeof(Image));
            inlineEditor.SetActive(false);
            var rect = (RectTransform)inlineEditor.transform;
            rect.SetParent(label.rectTransform, false);
            Stretch(rect);
            var hit = inlineEditor.GetComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.SetParent(rect, false);
            Stretch(viewportRect);

            var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var textRect = (RectTransform)textObject.transform;
            textRect.SetParent(viewportRect, false);
            Stretch(textRect);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = label.font;
            text.fontSharedMaterial = label.fontSharedMaterial;
            text.fontSize = label.fontSize;
            text.fontStyle = label.fontStyle;
            text.fontWeight = label.fontWeight;
            text.characterSpacing = label.characterSpacing;
            text.lineSpacing = label.lineSpacing;
            text.alignment = label.alignment;
            text.color = label.color;
            text.richText = false;
            text.enableWordWrapping = false;
            text.raycastTarget = false;

            field = inlineEditor.AddComponent<TMP_InputField>();
            field.targetGraphic = hit;
            field.transition = Selectable.Transition.None;
            var navigation = field.navigation;
            navigation.mode = Navigation.Mode.None;
            field.navigation = navigation;
            field.textViewport = viewportRect;
            field.textComponent = text;
            var hint = view.GetInputPlaceholder(id);
            if (!string.IsNullOrEmpty(hint))
            {
                var hintObject = Instantiate(textObject, viewportRect, false);
                hintObject.name = "Placeholder";
                var hintText = hintObject.GetComponent<TextMeshProUGUI>();
                hintText.text = hint;
                var hintColor = text.color;
                hintColor.a *= .55f;
                hintText.color = hintColor;
                hintText.overflowMode = TextOverflowModes.Ellipsis;
                field.placeholder = hintText;
            }
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.customCaretColor = true;
            field.caretColor = text.color;
            field.onSubmit.AddListener(OnNativeEndEdit);
            field.onEndEdit.AddListener(OnNativeEndEdit);
            panel = inlineEditor;
            labelWasEnabled = label.enabled;
            label.enabled = false;
            return true;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private void OnNativeEndEdit(string value)
        {
            if (!editing || closing) return;
            if (field == null || field.wasCanceled || !CanEditTarget()) Cancel();
            else Submit();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                if (editing || inlineEditor != null) Close();
                return;
            }
            if (!CanEditTarget()) { Cancel(); return; }
            RefreshInlineTint();
        }

        private void RefreshInlineTint()
        {
            if (!inline || label == null || field == null || field.textComponent == null) return;
            Color tint = label.color;
            if(field.textComponent.color != tint) field.textComponent.color = tint;
            if(field.caretColor != tint) field.caretColor = tint;
            tint.a *= .55f;
            if(field.placeholder != null && field.placeholder.color != tint) field.placeholder.color = tint;
        }

        private bool CanEditTarget()
        {
            return editing && !invalidated && target != null && target.isActiveAndEnabled && target.IsVisible() &&
                target.elemObjects != null && elem >= 0 && elem < target.elemObjects.Length &&
                target.elemObjects[elem] != null && target.elemObjects[elem].activeInHierarchy &&
                (target.elemButtons[elem] == null || target.elemButtons[elem].IsInteractable());
        }

        public bool IsOpen() => editing && !closing;

        public void Submit()
        {
            var view = target;
            if (closing || !editing) return;
            if (view == null || field == null) { Close(); return; }
            if (!CanEditTarget()) { Cancel(); return; }
            int id = elem;
            string value = field.text ?? "";
            // TMP limits interactive input; clamp again for pasted, scripted or
            // pre-existing over-limit values, as the original VRChat adapter does.
            if (limit > 0 && value.Length > limit) value = value.Substring(0, limit);
            Close();
            view.inputResultId = id;
            view.inputResult = value;
            view._OnInputResult();
        }

        public void Cancel()
        {
            if (closing) return;
            var view = target;
            int id = elem;
            // An invalidated edit may now refer to a different record.
            bool notify = editing && !invalidated && view != null;
            Close();
            if (!notify || view == null) return;
            view.inputResultId = id;
            view._OnInputCancelled();
        }

        private void OnDisable()
        {
            if (editing) Cancel();
        }

        private void Close()
        {
            // Deactivation can synchronously raise TMP end-edit again. Clear the
            // target before touching the field so a result is dispatched only once.
            closing = true;
            if(target != null) target.SetInputEditing(elem,false);
            target = null;
            editing = false;
            invalidated = false;
            if (field != null) field.DeactivateInputField();
            if (panel != null) panel.SetActive(false);
            if (inline)
            {
                if (label != null) label.enabled = labelWasEnabled;
                if (inlineEditor != null) Destroy(inlineEditor);
                inlineEditor = null;
                label = null;
                panel = null;
                field = null;
                inline = false;
            }
            closing = false;
        }
    }
}
