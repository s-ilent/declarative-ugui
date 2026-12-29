// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using LitMotion;
using UnityEngine;
using UnityEngine.UI;

namespace Armagan.AUI.Managed
{
    // Numeric order is the shared compiler's AuiSchema.Eases, not LitMotion's enum.
    internal enum AuiManagedEase
    {
        Linear, InQuad, OutQuad, InOutQuad, InCubic, OutCubic, InOutCubic,
        InQuart, OutQuart, InOutQuart, InSine, OutSine, InOutSine,
        InExpo, OutExpo, InOutExpo, InBack, OutBack, InOutBack,
        InBounce, OutBounce, InOutBounce, InElastic, OutElastic, InOutElastic
    }

    /// <summary>Platform adapter only. All transitions and state decisions remain in AuiView.
    /// Track one handle per target/property because upstream page/modal transitions also
    /// cancel by GameObject, not only by their stored handle.</summary>
    internal sealed class AuiManagedMotion
    {
        private readonly Dictionary<(Component target, int channel), MotionHandle> handles =
            new Dictionary<(Component target, int channel), MotionHandle>();
        private static readonly Ease[] eases = BuildEases();

        private static Ease[] BuildEases()
        {
            var values = (AuiManagedEase[])Enum.GetValues(typeof(AuiManagedEase));
            var result = new Ease[values.Length];
            foreach (var value in values)
                if (!Enum.TryParse(value.ToString(), out result[(int)value]))
                    throw new InvalidOperationException("Unsupported LitMotion easing: " + value);
            return result;
        }

        private static Ease EaseFor(AuiManagedEase ease)
        {
            int index = (int)ease;
            return index >= 0 && index < eases.Length ? eases[index] : Ease.Linear;
        }

        private void Cancel(Component target, int channel)
        {
            if (handles.TryGetValue((target, channel), out var old)) old.TryCancel();
        }

        private MotionHandle Track(Component target, int channel, MotionHandle handle)
        {
            handles[(target, channel)] = handle;
            return handle;
        }

        public MotionHandle TweenFade(CanvasGroup target, float to, float duration, AuiManagedEase ease)
        {
            if (target == null) return default;
            Cancel(target, 0);
            if (!Application.isPlaying || duration <= 0) { target.alpha = to; return default; }
            return Track(target, 0, LMotion.Create(target.alpha, to, duration).WithEase(EaseFor(ease))
                .Bind(target, (v, t) => { if (t != null) t.alpha = v; }));
        }

        public MotionHandle TweenColor(Graphic target, Color to, float duration, AuiManagedEase ease)
        {
            if (target == null) return default;
            Cancel(target, 1);
            if (!Application.isPlaying || duration <= 0) { target.color = to; return default; }
            return Track(target, 1, LMotion.Create(target.color, to, duration).WithEase(EaseFor(ease))
                .Bind(target, (v, t) => { if (t != null) t.color = v; }));
        }

        public MotionHandle TweenScale(RectTransform target, Vector3 to, float duration, AuiManagedEase ease)
        {
            if (target == null) return default;
            Cancel(target, 2);
            if (!Application.isPlaying || duration <= 0) { target.localScale = to; return default; }
            return Track(target, 2, LMotion.Create(target.localScale, to, duration).WithEase(EaseFor(ease))
                .Bind(target, (v, t) => { if (t != null) t.localScale = v; }));
        }

        public MotionHandle TweenAnchorPos(RectTransform target, Vector2 to, float duration, AuiManagedEase ease)
        {
            if (target == null) return default;
            Cancel(target, 3);
            if (!Application.isPlaying || duration <= 0) { target.anchoredPosition = to; return default; }
            return Track(target, 3, LMotion.Create(target.anchoredPosition, to, duration).WithEase(EaseFor(ease))
                .Bind(target, (v, t) => { if (t != null) t.anchoredPosition = v; }));
        }

        public void KillAllTweens(GameObject target)
        {
            foreach (var pair in handles)
                if (pair.Key.target != null && pair.Key.target.gameObject == target) pair.Value.TryCancel();
        }

        public void CancelAll()
        {
            foreach (var handle in handles.Values) handle.TryCancel();
            handles.Clear();
        }
    }
}
