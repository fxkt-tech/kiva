using System;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Kiva.Core;
using Kiva.UI;
using static Kiva.UI.NightUi;

namespace Kiva.Lobby
{
    public sealed class LobbyModulePage : LobbyCatalogPage
    {
        const float Gap = 9;
        ModuleDefinition module;
        MechDefinition weaponOwner;
        RectTransform portrait, sheet;
        SettingsScrollRect scroll;
        GridLayoutGroup grid;

        public static void OpenList(Transform parent, ModuleDefinition[] catalog, MechDefinition[] profiles, Texture2D glyphs, Action closed)
        {
            var page = Create<LobbyModulePage>(parent, "模块", glyphs, closed);
            page.MakeList(catalog, profiles);
            page.Layout();
            Focus(page.current ? page.current : page.back);
        }

        void MakeList(ModuleDefinition[] catalog, MechDefinition[] profiles)
        {
            scroll = MakeScroller(body);
            grid = scroll.content.gameObject.AddComponent<GridLayoutGroup>();
            grid.spacing = Vector2.one * Gap;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            var shown = new HashSet<ModuleDefinition>();
            foreach (var entry in catalog)
                if (entry && !entry.IsWeapon) AddCard(entry, null);
            foreach (var profile in profiles)
                AddCard(profile.Sword, profile);

            void AddCard(ModuleDefinition entry, MechDefinition owner)
            {
                if (!entry || !shown.Add(entry)) return;
                var button = Card(grid.transform, entry, from =>
                {
                    scroll.StopMovement();
                    scroll.StopWheel();
                    OpenModule(entry, from, owner);
                });
                if (!current) current = button;
            }
        }

        internal static Button Card(Transform parent, ModuleDefinition entry, Action<Button> open)
        {
            var face = Place(parent, entry.Title, 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            face.texture = entry.Cover;
            face.material = GameAssets.Get<Material>(SettingsGraphic.SymbolsAddress);
            face.uvRect = new Rect(36, 0, 1, 1);
            var button = face.gameObject.AddComponent<SettingsButton>();
            ButtonColors(button, face, new Color32(204, 204, 204, 255));
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color32(233, 233, 233, 255);
            button.colors = colors;
            BindClick(button, () => open(button));
            var title = Label(face.transform, entry.Title, 0, 0, 0, 0, 18, Paper, Body, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            var label = title.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = new Vector2(1, .27f);
            label.offsetMin = new Vector2(3, 2);
            label.offsetMax = new Vector2(-3, 0);
            return button;
        }

        internal static void ShowDetail(LobbyCatalogPage owner, ModuleDefinition entry, MechDefinition weaponOwner, Texture2D glyphs, Action closed)
        {
            var detail = Create<LobbyModulePage>(owner.transform.parent, entry.Title, glyphs, closed, owner);
            detail.module = entry;
            detail.weaponOwner = weaponOwner;
            detail.portrait = Place(detail.body, "模型展示", 0, Top, 0, 0);
            var image = detail.portrait.gameObject.AddComponent<RawImage>();
            if (entry.IsWeapon && entry.Cover)
            {
                image.texture = entry.Cover;
                image.raycastTarget = false;
            }
            else
            {
                detail.portrait.gameObject.AddComponent<ModuleModelView>().Show(entry);
                var hint = Label(detail.body, "按住鼠标左键拖动旋转", 0, 0, 240, 26, 14, Secondary, Body);
                hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.zero;
                hint.rectTransform.anchoredPosition = new Vector2(0, 46);
            }
            detail.sheet = Graphic(detail.body, "模块资料", SettingsGraphic.Part.DialogSurface, 0, Top, 0, 0,
                new Color32(247, 247, 245, 235)).rectTransform;
            detail.scroll = MakeScroller(detail.sheet);
            detail.Layout();
            Focus(detail.back);
        }

        internal static SettingsScrollRect MakeScroller(Transform parent)
        {
            var r = Place(parent, "滚动区域", 0, 0, 0, 0);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            r.gameObject.AddComponent<RectMask2D>();
            var list = r.gameObject.AddComponent<SettingsScrollRect>();
            list.viewport = r;
            list.content = Place(r, "内容", 0, 0, 0, 0);
            list.horizontal = false;
            list.movementType = ScrollRect.MovementType.Clamped;
            list.scrollSensitivity = 3;
            return list;
        }

        protected override void Arrange(float width, float height)
        {
            if (grid)
            {
                scroll.viewport.anchoredPosition = Vector2.down * Top;
                scroll.viewport.sizeDelta = new Vector2(width, height);
                int columns = Mathf.Clamp(Mathf.FloorToInt((width + Gap) / (Mathf.Max(126, lastSize.y * .18f) + Gap)), 1, 8);
                float edge = (width - (columns - 1) * Gap) / columns;
                grid.constraintCount = columns;
                grid.cellSize = Vector2.one * edge;
                int rows = Mathf.CeilToInt(grid.transform.childCount / (float)columns);
                scroll.content.sizeDelta = new Vector2(width, Mathf.Max(0, rows * (edge + Gap) - Gap));
            }
            else
            {
                float panel = Mathf.Clamp(width * .33f, 300, 400);
                float area = width - panel - 25;
                float edge = Mathf.Min(area, height - 35);
                portrait.sizeDelta = Vector2.one * edge;
                portrait.anchoredPosition = new Vector2((area - edge) / 2, -Top - (height - 35 - edge) / 2);
                sheet.anchoredPosition = new Vector2(width - panel, -Top);
                sheet.sizeDelta = new Vector2(panel, height);
                scroll.viewport.anchoredPosition = new Vector2(20, -18);
                scroll.viewport.sizeDelta = new Vector2(panel - 40, height - 36);
                DrawInfo(panel - 40);
            }
        }

        void DrawInfo(float width)
        {
            var content = scroll.content;
            Clear(content);
            float y = 0;
            void TextRow(string value, int size, Color ink, bool bold)
            {
                var text = Label(content, value, 0, y, width, 1, size, ink, Body);
                if (bold) text.fontStyle = FontStyle.Bold;
                float height = Mathf.Ceil(text.preferredHeight) + 6;
                text.rectTransform.sizeDelta = new Vector2(width, height);
                y += height;
            }
            TextRow((module.IsWeapon ? "专属武器" : "道具") + " · " + module.Category, 22, Ink, true);
            y += 6;
            TextRow(module.Description, 16, Secondary, false);
            if (weaponOwner)
            {
                y += 18;
                TextRow("绑定角色 · " + weaponOwner.Title, 17, Ink, true);
            }
            if (module.Controls.Length > 0)
            {
                y += 24;
                TextRow("操作", 17, Ink, true);
                foreach (var entry in module.Controls)
                {
                    y += 8;
                    var cap = Graphic(content, entry.Label, SettingsGraphic.Part.DialogSurface, 0, y + 1, 52, 27, Ink);
                    Caption(cap.transform, entry.Label, 0, 52, 27, 15, Paper);
                    var text = Label(content, entry.Value, 64, y, width - 64, 1, 15, Ink, Body);
                    float h = Mathf.Max(29, text.preferredHeight + 5);
                    text.rectTransform.sizeDelta = new Vector2(width - 64, h);
                    y += h;
                }
            }
            if (module.Specifications.Length > 0)
            {
                y += 24;
                TextRow("参数", 17, Ink, true);
                foreach (var entry in module.Specifications)
                {
                    y += 6;
                    Label(content, entry.Label, 0, y, width * .56f, 28, 15, Secondary, Body);
                    Label(content, entry.Value, width * .56f, y, width * .44f, 28, 16, Ink, Body, TextAnchor.MiddleRight);
                    y += 28;
                }
            }
            content.sizeDelta = new Vector2(width, y + 4);
        }

        protected override void SelectionChanged(GameObject selected)
        {
            if (!grid || selected.transform.parent != grid.transform) return;
            current = selected.GetComponent<Button>();
            var card = (RectTransform)selected.transform;
            float top = -card.anchoredPosition.y;
            float bottom = top + card.rect.height - scroll.viewport.rect.height;
            scroll.content.anchoredPosition = Vector2.up * Mathf.Clamp(scroll.content.anchoredPosition.y, Mathf.Max(0, bottom), top);
        }
    }
}
