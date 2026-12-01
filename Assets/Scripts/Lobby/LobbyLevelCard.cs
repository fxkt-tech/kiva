using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.UI;
using Kiva.Workshop;

namespace Kiva.Lobby
{
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class LobbyLevelCard : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        [Tooltip("留空表示待开放。关卡的场景必须在构建列表里启用。")]
        [SerializeField] LevelDefinition level;
        [Tooltip("卡片上的关卡预览图。")]
        [SerializeField] RawImage preview;
        [Tooltip("关卡名。")]
        [SerializeField] Text title;
        [Tooltip("卡片编号。")]
        [SerializeField] Text number;
        static readonly Color RestCover = new Color32(216, 219, 220, 255);
        static readonly Color RestNumber = new Color32(199, 201, 198, 255);
        static readonly Color SelectedNumber = new Color32(255, 217, 0, 255);
        Button button;
        bool pointerFocus;

        public LevelDefinition Level => level;

        public Button Bind(Action<LevelDefinition> play)
        {
            bool available = level && level.Scene.BuildIndex >= 0;
            button = GetComponent<Button>();
            button.interactable = available;
            GetComponent<CanvasGroup>().alpha = available ? 1f : .64f;
            var cover = level ? level.Cover : null;
            preview.texture = cover;
            preview.enabled = cover;
            if (available)
            {
                title.text = level.Title;
                NightUi.BindClick(button, () => play(level));
            }
            else title.text = "待开放";
            Highlight(false, 0);
            return button;
        }

        public void OnSelect(BaseEventData data) => Highlight(true);

        public void OnDeselect(BaseEventData data)
        {
            pointerFocus = false;
            Highlight(false);
        }

        public void OnPointerEnter(PointerEventData data) => OnPointerMove(data);

        public void OnPointerMove(PointerEventData data)
        {
            if (data.delta.sqrMagnitude == 0 || pointerFocus || !button || !button.IsInteractable()) return;
            pointerFocus = true;
            NightUi.Focus(button);
            Highlight(true);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (pointerFocus) Highlight(false);
            pointerFocus = false;
        }

        void OnDisable()
        {
            pointerFocus = false;
            Highlight(false, 0);
        }

        void Highlight(bool selected, float duration = .12f)
        {
            preview.CrossFadeColor(selected ? Color.white : RestCover, duration, true, false);
            number.CrossFadeColor(selected ? SelectedNumber : RestNumber, duration, true, false);
        }
    }
}
