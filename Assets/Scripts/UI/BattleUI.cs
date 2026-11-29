using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;

namespace Kiva.UI
{
    // The level's root screen. The pause sheet opens above it on UIManager's stack,
    // so cancel closes the sheet first and only pauses when nothing is open.
    public sealed class BattleUI : SceneUI
    {
        static readonly Color BannerInk = new Color32(245, 243, 255, 255);
        static readonly Color BannerShade = new Color32(11, 13, 26, 168);

        [SerializeField] WorkshopHud hud;
        [SerializeField] CanvasGroup hudGroup;
        [SerializeField] Button pauseButton;
        [SerializeField] SettingsPanel settings;
        Action togglePause, leave;
        string stageTitle;
        GameObject priorFocus;
        public WorkshopHud Hud => hud;

        public void Bind(Action toggle, Action returnToLobby, string title)
        {
            togglePause = toggle;
            leave = returnToLobby;
            stageTitle = title;
            NightUi.BindClick(pauseButton, togglePause);
        }

        public override void Back() => togglePause?.Invoke();

        public void SetPaused(bool paused)
        {
            hudGroup.interactable = hudGroup.blocksRaycasts = !paused;
            hudGroup.alpha = paused ? 0f : 1f;
            if (paused)
            {
                priorFocus = EventSystem.current.currentSelectedGameObject;
                settings.Open(togglePause, leave, stageTitle);
            }
            else
            {
                settings.Close();
                EventSystem.current.SetSelectedGameObject(priorFocus);
                priorFocus = null;
            }
        }

        // Shown when the player reaches the exit, before the scene fades back to the lobby.
        public void ShowCompleted(string title)
        {
            hudGroup.alpha = 0;
            hudGroup.interactable = hudGroup.blocksRaycasts = false;
            pauseButton.interactable = false;

            var band = new GameObject("通关", typeof(RectTransform), typeof(Image));
            band.transform.SetParent(transform, false);
            var area = (RectTransform)band.transform;
            area.anchorMin = new Vector2(0, .38f);
            area.anchorMax = new Vector2(1, .62f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            var shade = band.GetComponent<Image>();
            shade.color = BannerShade;
            shade.raycastTarget = false;

            var label = new GameObject("文字", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(area, false);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = label.GetComponent<Text>();
            text.font = NightUi.Display;
            text.fontSize = 44;
            text.lineSpacing = 1.15f;
            text.color = BannerInk;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.text = string.IsNullOrEmpty(title) ? "通关" : $"{title}\n<size=26>通关 · 即将返回大厅</size>";
        }
    }
}
