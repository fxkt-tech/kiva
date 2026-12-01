using UnityEngine;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.Workshop;

namespace Kiva.UI
{
    public sealed class WorkshopHud : MonoBehaviour
    {
        [Tooltip("关卡提示文字，几秒后自动消失。")]
        [SerializeField] Text hint, toolName;
        [Tooltip("准星；颜色和开合状态表示装置能否安装。背包图标显示点火与加力状态。")]
        [SerializeField] WorkshopGlyph sight, pack;
        [Tooltip("道具槽图标，顺序与 WorkshopTool 一致。")]
        [SerializeField] WorkshopGlyph[] slots;
        [Tooltip("当前选中道具下方的标记，与道具槽一一对应。")]
        [SerializeField] Image[] marks;
        float hintUntil, labelUntil;

        public void Hint(string value, float seconds = 3) { hint.text = value; hintUntil = Time.unscaledTime + seconds; }
        public void Selected(WorkshopTool tool) { toolName.text = WorkshopToolSpec.For(tool).name; labelUntil = Time.unscaledTime + 1.2f; }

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
