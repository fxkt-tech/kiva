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
    // Lives only while it is on screen: the caller instantiates the prefab, Back fades it out
    // and destroys it. Nothing is kept between visits.
    public sealed class LobbyLevelSelection : MonoBehaviour, IScreen
    {
        [Tooltip("取消键和返回时选中的按钮。")]
        [SerializeField] Button back;
        [Tooltip("打开和关闭时渐变用的画布组。")]
        [SerializeField] CanvasGroup fade;
        [Tooltip("页面内容根节点，面包屑画在这里。")]
        [SerializeField] RectTransform content;
        Button initialFocus;
        Action closed;
        bool closing;

        // Open while visible, including the closing animation, so cancel cannot fall through to the lobby.
        public bool IsOpen => this && isActiveAndEnabled;

        public void Open(Action onClosed, Action<LevelDefinition> play)
        {
            closed = onClosed;
            fade.interactable = true;
            fade.alpha = 0;
            PageBreadcrumb.Draw(content, 0, 52, "关卡选择");
            NightUi.BindClick(back, Back);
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
            transform.SetAsLastSibling();
            NightUi.Focus(initialFocus ? initialFocus : back);
            if (UIManager.Instance) UIManager.Instance.Push(this);
            StartCoroutine(Reveal());
        }

        public void Back()
        {
            if (closing) return;
            closing = true;
            fade.interactable = false;
            StopAllCoroutines();
            StartCoroutine(Hide());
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

        IEnumerator Reveal()
        {
            while (fade.alpha != 1f)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, Time.unscaledDeltaTime / .12f);
                yield return null;
            }
        }

        IEnumerator Hide()
        {
            while (fade.alpha != 0f)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, 0f, Time.unscaledDeltaTime / .12f);
                yield return null;
            }
            // Tell the owner first, then go away so the next visit starts from the prefab again.
            closed?.Invoke();
            Destroy(gameObject);
        }
    }
}
