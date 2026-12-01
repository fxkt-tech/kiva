using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.UI;
using static Kiva.UI.NightUi;

namespace Kiva.Lobby
{
    public abstract class LobbyCatalogPage : MonoBehaviour, IScreen
    {
        protected const float Top = 78;
        protected static readonly Color Secondary = new Color32(83, 86, 88, 255);
        protected RectTransform body;
        protected Button back, current;
        protected Vector2 lastSize;
        RectTransform root;
        CanvasGroup input;
        protected Texture2D glyphs;
        Text breadcrumbTitle;
        LobbyCatalogPage parentPage;
        string pageTitle, section;
        Action closed;
        GameObject previousFocus;

        public bool IsOpen => isActiveAndEnabled;

        protected static T Create<T>(Transform parent, string title, Texture2D glyphs, Action closed, LobbyCatalogPage parentPage = null, string section = null) where T : LobbyCatalogPage
        {
            var rect = Place(parent, title + "页", 0, 0, 0, 0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var background = rect.gameObject.AddComponent<SettingsGraphic>();
            background.UseGridBackground();
            var page = rect.gameObject.AddComponent<T>();
            page.root = rect;
            page.closed = closed;
            page.parentPage = parentPage;
            page.pageTitle = title;
            page.section = parentPage ? parentPage.section : section;
            page.glyphs = glyphs;
            page.input = rect.gameObject.AddComponent<CanvasGroup>();
            page.body = Place(rect, "页面内容", 0, 0, 0, 0);
            bool mech = page.section != null;
            var mark = Place(page.body, mech ? "机型图标" : "模块图标", 0, 19, 31, 31).gameObject.AddComponent<RawImage>();
            mark.texture = glyphs;
            // Adjacent cells in the lobby atlas hold the module and chassis icons.
            mark.uvRect = new Rect((mech ? 571f : 315f) / 1024, 347f / 512, 106f / 1024, 106f / 512);
            mark.color = Ink;
            mark.raycastTarget = false;
            page.breadcrumbTitle = PageBreadcrumb.Draw(page.body, 37, 52, title, page.Ancestors());
            page.back = ActionButton(page.body, "返回", 0, 15, 37, 37, Ink, page.Back, shape: SettingsGraphic.Part.Plaque);
            var b = (RectTransform)page.back.transform;
            b.anchorMin = b.anchorMax = b.pivot = Vector2.one;
            Graphic(b, "关闭图标", SettingsGraphic.Part.Close, 8, 8, 21, 21, Paper);
            UIManager.Instance.Push(page);
            return page;
        }

        IEnumerable<(string, Action)> Ancestors()
        {
            var path = new Stack<LobbyCatalogPage>();
            for (var page = parentPage; page; page = page.parentPage) path.Push(page);
            if (section != null)
            {
                var overview = path.Count > 0 ? path.Peek() : this;
                yield return (section, overview == this ? null : () => ReturnTo(overview));
            }
            foreach (var ancestor in path)
                yield return (ancestor.pageTitle, () => ReturnTo(ancestor));
        }

        void ReturnTo(LobbyCatalogPage ancestor)
        {
            if (!UIManager.Instance.IsTop(this)) return;
            // Pop the intervening pages using the same focus and scroll restoration as Back.
            for (var page = this; page != ancestor; page = page.parentPage)
                page.Back();
        }

        protected void Layout()
        {
            lastSize = root.rect.size;
            float inset = Mathf.Max(36, (lastSize.x - 1280) * .5f + 48);
            float width = lastSize.x - 2 * inset, height = lastSize.y - Top - 30;
            body.anchoredPosition = new Vector2(inset, 0);
            body.sizeDelta = new Vector2(width, lastSize.y);
            Arrange(width, height);
        }

        protected static Text Words(Transform parent, string value, float x, float y, float w, float h, int size,
            Color ink, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = Caption(parent, value, x, w, h, size, ink, align);
            t.rectTransform.anchoredPosition = new Vector2(x, -y);
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        protected abstract void Arrange(float width, float height);

        protected void OpenModule(ModuleDefinition entry, Button from, MechDefinition owner)
        {
            if (!input.interactable) return;
            current = from;
            SetCovered(true);
            LobbyModulePage.ShowDetail(this, entry, owner, glyphs, () =>
            {
                SetCovered(false);
                previousFocus = current.gameObject;
                Focus(current);
            });
        }

        protected void RenamePage(string title)
        {
            pageTitle = title;
            gameObject.name = title + "页";
            breadcrumbTitle.text = title;
            breadcrumbTitle.name = title;
        }

        protected void SetCovered(bool covered)
        {
            input.alpha = covered ? 0 : 1;
            input.interactable = input.blocksRaycasts = !covered;
            OnCoveredChanged(covered);
        }

        protected virtual void OnCoveredChanged(bool covered) { }

        protected virtual void LateUpdate()
        {
            if (lastSize != root.rect.size) Layout();
            if (!input.interactable || !EventSystem.current) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (!selected) Focus(current ? current : back);
            else if (selected != previousFocus) SelectionChanged(selected);
            previousFocus = selected;
        }

        protected virtual void SelectionChanged(GameObject selected) { }

        public void Back()
        {
            if (!input.interactable) return;
            gameObject.SetActive(false);
            closed?.Invoke();
            Destroy(gameObject);
        }

        protected void OnDisable()
        {
            if (UIManager.Instance) UIManager.Instance.Remove(this);
        }
    }
}
