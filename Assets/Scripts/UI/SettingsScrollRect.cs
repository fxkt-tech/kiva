using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kiva.UI
{
    public sealed class SettingsScrollRect : ScrollRect
    {
        float target;
        bool easing;

        public override void OnScroll(PointerEventData data)
        {
            if (!IsActive() || data.scrollDelta.y == 0) return;
            StopMovement();
            float current = content.anchoredPosition.y;
            float delta = -data.scrollDelta.y * scrollSensitivity;
            // Reversing the wheel should respond immediately, even during a long previous flick.
            if (!easing || (target - current) * delta < 0) target = current;
            target = Mathf.Clamp(target + delta, 0, Mathf.Max(0, content.rect.height - viewport.rect.height));
            easing = true;
        }

        protected override void LateUpdate()
        {
            if (easing)
            {
                var position = content.anchoredPosition;
                // A stalled render frame should not spend the entire remaining wheel distance at once.
                float blend = 1 - Mathf.Exp(-22 * Mathf.Min(Time.unscaledDeltaTime, 1f / 30));
                position.y = Mathf.Lerp(position.y, target, blend);
                if (Mathf.Abs(position.y - target) < .1f)
                {
                    position.y = target;
                    easing = false;
                }
                SetContentAnchoredPosition(position);
            }
            base.LateUpdate();
        }

        public void StopWheel() => easing = false;

        public override void OnBeginDrag(PointerEventData data)
        {
            StopWheel();
            base.OnBeginDrag(data);
        }

        protected override void SetNormalizedPosition(float value, int axis)
        {
            StopWheel();
            base.SetNormalizedPosition(value, axis);
        }
    }
}
