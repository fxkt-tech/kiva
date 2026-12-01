using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.UI;
using Kiva.Workshop;

namespace Kiva.Lobby
{
    public sealed class LobbyLevelSelection : MonoBehaviour, IScreen
    {
        [Tooltip("取消键和返回时选中的按钮。")]
        [SerializeField] Button back;
        [Tooltip("打开和关闭时渐变用的画布组。")]
        [SerializeField] CanvasGroup fade;
        [Tooltip("页面内容根节点，面包屑画在这里。")]
        [SerializeField] RectTransform content;
        Button initialFocus;
        Action close;

        // Open while visible, including the closing animation, so cancel cannot fall through to the lobby.
        public bool IsOpen => this && isActiveAndEnabled;

        public void Back() => close?.Invoke();

        public void Bind(Action onClose, Action<LevelDefinition> play)
        {
            close = onClose;
            PageBreadcrumb.Draw(content, 0, 52, "关卡选择");
            NightUi.BindClick(back, onClose);
            Button previous = null;
            foreach (var card in GetComponentsInChildren<LobbyLevelCard>(true))
            {
                var button = card.Bind(play);
                if (!button.interactable) continue;
                if (!initialFocus) initialFocus = button;
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = previous, selectOnUp = back };
                if (previous)
                {
                    var nav = previous.navigation;
                    nav.selectOnRight = button;
                    previous.navigation = nav;
                }
                previous = button;
            }
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = previous };
        }

        public void Show(bool open, Action closed = null)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            fade.interactable = open;
            if (open)
            {
                fade.alpha = 0;
                transform.SetAsLastSibling();
                NightUi.Focus(initialFocus ? initialFocus : back);
                if (UIManager.Instance) UIManager.Instance.Push(this);
            }
            StartCoroutine(Reveal(open, closed));
        }

        void OnDisable()
        {
            if (UIManager.Instance) UIManager.Instance.Remove(this);
        }

        void LateUpdate()
        {
            // Clicking the artwork clears uGUI selection. Keep the open menu navigable.
            if (fade.interactable && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                NightUi.Focus(initialFocus ? initialFocus : back);
        }

        IEnumerator Reveal(bool open, Action closed)
        {
            float target = open ? 1f : 0f;
            while (fade.alpha != target)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, target, Time.unscaledDeltaTime / .12f);
                yield return null;
            }
            if (!open)
            {
                gameObject.SetActive(false);
                closed?.Invoke();
            }
        }
    }
}
