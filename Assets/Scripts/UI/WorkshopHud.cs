using UnityEngine;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.Workshop;

namespace Kiva.UI
{
    public sealed class WorkshopHud : MonoBehaviour
    {
        [SerializeField] Text hint, toolName;
        [SerializeField] WorkshopGlyph sight, pack;
        [SerializeField] WorkshopGlyph[] slots;
        [SerializeField] Image[] marks;
        float hintUntil, labelUntil;

        public void Hint(string value, float seconds = 3) { hint.text = value; hintUntil = Time.unscaledTime + seconds; }
        public void Selected(WorkshopTool tool) { toolName.text = WorkshopToolSpec.For(tool).name; labelUntil = Time.unscaledTime + 1.2f; }
        public void SwordSelected(string title) { toolName.text = title; labelUntil = Time.unscaledTime + 1.2f; }

        public void PaintSword(WorkshopGear gear, bool first, bool second, bool powered, bool boosting, bool held)
        {
            Paint((WorkshopTool)(-1), gear, false, first, second, powered, boosting);
            if (held) toolName.enabled = true;
        }

        public void Paint(WorkshopTool tool, WorkshopGear gear, bool valid, bool first, bool second, bool powered, bool boosting)
        {
            int index = (int)tool;
            var options = GameSettings.Current;
            sight.enabled = options.crosshair && WorkshopToolSpec.Owned(gear, index);
            sight.Show(index, true, !valid, first, second);
            for (int i = 0; i < slots.Length; i++)
            {
                bool owned = WorkshopToolSpec.Owned(gear, i);
                slots[i].Show(owned ? i : -1);
                slots[i].color = new Color(1, 1, 1, i == index ? 1 : owned ? .7f : .32f);
                marks[i].enabled = owned && i == index;
            }
            pack.enabled = (gear & WorkshopGear.Jetpack) != 0;
            pack.Show(boosting ? 5 : powered ? 4 : 3);
            toolName.enabled = Time.unscaledTime < labelUntil;
            if (Time.unscaledTime > hintUntil || !options.hints) hint.text = "";
        }
    }
}
