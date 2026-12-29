// SPDX-License-Identifier: MPL-2.0
using TMPro;
using UnityEngine;

namespace Armagan.AUI.Managed
{
    /// <summary>Ordinary Unity text-entry adapter for AUI's original submit/cancel
    /// contract. Wire Submit and Cancel to the panel's buttons. The visual panel can
    /// be authored independently; no VRChat keyboard or VRCUrl is required.</summary>
    public sealed class AuiInputPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_InputField field;
        private AuiView target;
        private int elem;

        public void OpenTextMax(string initial, AuiView view, int id, int maxlength)
        {
            if (panel == null || field == null || view == null) return;
            if (target != null) Cancel();
            target = view;
            elem = id;
            field.characterLimit = Mathf.Max(0, maxlength);
            field.SetTextWithoutNotify(initial ?? "");
            panel.SetActive(true);
            field.Select();
            field.ActivateInputField();
        }

        public void Submit()
        {
            var view = target;
            if (view == null || field == null) return;
            int id = elem;
            string value = field.text;
            Close();
            view.inputResultId = id;
            view.inputResult = value;
            view._OnInputResult();
        }

        public void Cancel()
        {
            var view = target;
            int id = elem;
            Close();
            if (view == null) return;
            view.inputResultId = id;
            view._OnInputCancelled();
        }

        private void Close()
        {
            target = null;
            if (field != null) field.DeactivateInputField();
            if (panel != null) panel.SetActive(false);
        }
    }
}
