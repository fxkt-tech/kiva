using System;
using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;
using Kiva.Workshop;

namespace Kiva.Lobby
{
    [RequireComponent(typeof(Button), typeof(CanvasGroup), typeof(LobbyPlaqueFocus))]
    public sealed class LobbyLevelCard : MonoBehaviour
    {
        [Tooltip("留空表示待开放。关卡的场景必须在构建列表里启用。")]
        [SerializeField] LevelDefinition level;
        [SerializeField] RawImage preview;
        [SerializeField] Text title;

        public LevelDefinition Level => level;

        public Button Bind(Action<LevelDefinition> play)
        {
            bool available = level && level.Scene.BuildIndex >= 0;
            var button = GetComponent<Button>();
            button.interactable = available;
            GetComponent<LobbyPlaqueFocus>().enabled = available;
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
            return button;
        }
    }
}
