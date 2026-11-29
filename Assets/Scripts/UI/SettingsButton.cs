using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kiva.UI
{
    public sealed class SettingsButton : Button
    {
        bool hovered;

        public override void OnPointerEnter(PointerEventData data)
        {
            hovered = true;
            base.OnPointerEnter(data);
        }

        public override void OnPointerExit(PointerEventData data)
        {
            hovered = false;
            base.OnPointerExit(data);
        }

        protected override void OnDisable()
        {
            hovered = false;
            base.OnDisable();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            // A selected tab or option should still light up when the pointer enters it.
            if (hovered && state == SelectionState.Selected) state = SelectionState.Highlighted;
            base.DoStateTransition(state, instant);
        }
    }
}
