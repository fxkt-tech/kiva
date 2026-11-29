using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;
using static Kiva.UI.NightUi;

namespace Kiva.UI
{
    public sealed class SettingsPanel : MonoBehaviour, IScreen
    {
        const float ViewTop = 80, RowHeight = 56, FooterButtonWidth = 115;
        const string ResetLabel = "恢复默认";
        static readonly string[] Categories = { "画面", "音频", "操作", "界面" };
        static readonly SettingsGraphic.Part[] TabIcons = { SettingsGraphic.Part.Screen, SettingsGraphic.Part.Speaker,
            SettingsGraphic.Part.Controls, SettingsGraphic.Part.Interface };
        static readonly Color Muted = new Color32(193, 195, 191, 255);
        static readonly Color Rail = new Color32(86, 88, 87, 255);

        [SerializeField] RectTransform page;
        [SerializeField] Texture2D workshopView;
        readonly List<Selectable[]> navigationRows = new List<Selectable[]>();
        RectTransform rows, overlay;
        CanvasGroup controls, sheet;
        ScrollRect scroll;
        Selectable fallback, overlayTrigger;
        Button quitButton;
        ConfirmationDialog confirmation;
        Action close, leave;
        bool closing, showKeys;
        string category = Categories[0];
        Vector2 layoutSize;
        bool ConfirmationOpen => confirmation && confirmation.IsOpen;
        float PageWidth => layoutSize.x;
        float Inset => Mathf.Max(48, (PageWidth - 1280) * .5f + 48);
        float Width => PageWidth - 2 * Inset;
        float ControlWidth => Mathf.Clamp(Width * .25f, 228, 300);
        float FooterY => layoutSize.y - 60;
        float ViewHeight => FooterY - ViewTop - 18;

        public void Open(Action onClose, Action onLeave = null)
        {
            close = onClose;
            leave = onLeave;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            sheet = page.GetComponent<CanvasGroup>();
            sheet.interactable = sheet.blocksRaycasts = true;
            Canvas.ForceUpdateCanvases();
            Draw();
            StartCoroutine(Animate(true));
            if (UIManager.Instance) UIManager.Instance.Push(this);
        }

        public bool IsOpen => this && isActiveAndEnabled;

        IEnumerator Animate(bool opening)
        {
            if (opening) sheet.alpha = 0;
            float target = opening ? 1 : 0;
            while (!Mathf.Approximately(sheet.alpha, target))
            {
                sheet.alpha = Mathf.MoveTowards(sheet.alpha, target, Time.unscaledDeltaTime / .12f);
                yield return null;
            }
            if (!opening) close();
        }

        void Draw(float offset = 0, string focusName = null)
        {
            Clear(page);
            overlay = null;
            quitButton = null;
            navigationRows.Clear();
            layoutSize = page.rect.size;
            if (layoutSize.x < 1 || layoutSize.y < 1) return;
            var content = Place(page, "设置内容", 0, 0, PageWidth, layoutSize.y);
            controls = content.gameObject.AddComponent<CanvasGroup>();
            Header(content);
            scroll = Scroller(content, "选项列表", Inset, ViewTop, Width, ViewHeight);
            rows = scroll.content;
            float y = 0;
            string previousSection = null;
            foreach (var item in GameSettings.Items)
            {
                if (item.category != category) continue;
                string section = item.Section ?? (category == "音频" ? "音量" : category == "操作" ? "鼠标与键盘" : "关卡显示");
                if (section != previousSection)
                {
                    if (y > 0) y += 8;
                    Panel(rows, "分组标记", 0, y + 8, 5, 17, Ink);
                    Label(rows, section, 15, y, 180, 33, 17, Ink, Body).fontStyle = FontStyle.Bold;
                    Panel(rows, "分组线", 118, y + 18, Width - 118, 1, new Color32(44, 46, 44, 54));
                    y += 36;
                    previousSection = section;
                }
                y += Row(item, y);
                if (item.label == "准星") y += CrosshairPreview(y);
            }
            if (category == "操作") y = KeyGuide(y);
            rows.sizeDelta = new Vector2(Width, y);
            rows.anchoredPosition = Vector2.up * Mathf.Clamp(offset, 0, Mathf.Max(0, y - ViewHeight));
            if (y > ViewHeight) ScrollRail(content);

            Footer(content);
            WireNavigation();
            foreach (var line in navigationRows)
                foreach (var item in line)
                    if (item.name == focusName) { Focus(item); return; }
            Focus(fallback);
        }

        static ScrollRect Scroller(Transform parent, string name, float x, float y, float w, float h)
        {
            var viewport = Place(parent, name, x, y, w, h);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = viewport.gameObject.AddComponent<SettingsScrollRect>();
            list.viewport = viewport;
            list.horizontal = false;
            // The UI input module sends six scroll units per wheel notch.
            list.scrollSensitivity = 3;
            list.movementType = ScrollRect.MovementType.Clamped;
            list.content = Place(viewport, "列表内容", 0, 0, w, 0);
            return list;
        }

        void Header(RectTransform content)
        {
            Graphic(content, "设置标记", SettingsGraphic.Part.Mark, Inset - 3, 18, 31, 31, Ink);
            Label(content, "设置", Inset + 33, 14, 140, 40, 23, Ink, Body).fontStyle = FontStyle.Bold;
            const float tabW = 84, tabH = 53;
            var tabs = new Selectable[Categories.Length + 1];
            float x = (PageWidth - tabW * Categories.Length) * .5f;
            for (int i = 0; i < Categories.Length; i++)
            {
                string tab = Categories[i];
                bool active = tab == category;
                var b = ActionButton(content, tab, x + i * tabW, 0, tabW, tabH, active ? Yellow : Ink, () =>
                {
                    if (category == tab) return;
                    category = tab;
                    Draw();
                });
                Graphic(b.transform, tab + "图标", TabIcons[i], active ? 8 : 29, 14, 25, 25, active ? Ink : Paper);
                if (active)
                {
                    Caption(b.transform, tab, 35, 44, tabH, 16, Ink).fontStyle = FontStyle.Bold;
                    fallback = b;
                }
                else Panel(b.transform, "分隔", tabW - 1, 17, 1, 19, Rail);
                tabs[i] = b;
            }
            var back = ActionButton(content, "返回", PageWidth - Inset - 37, 15, 37, 37, Ink, Back, shape: SettingsGraphic.Part.Plaque);
            Graphic(back.transform, "关闭图标", SettingsGraphic.Part.Close, 8, 8, 21, 21, Paper);
            tabs[Categories.Length] = back;
            NavRow(tabs);
        }

        void Footer(RectTransform content)
        {
            var footer = Place(content, "设置操作", Inset, FooterY, Width, 51);
            Panel(footer, "分隔线", 0, -7, Width, 1, new Color32(44, 46, 44, 90));
            var reset = FooterButton(footer, 0, ResetLabel, SettingsGraphic.Part.Reset, PlaqueWhite, ResetCategory);
            if (leave == null)
            {
                quitButton = FooterButton(footer, Width - FooterButtonWidth, "退出", SettingsGraphic.Part.Power, ExitRed,
                    OpenQuitDialog, Color.white);
                NavRow(reset, quitButton);
            }
            else NavRow(reset,
                FooterButton(footer, Width - 2 * FooterButtonWidth - 11, "返回大厅", SettingsGraphic.Part.Exit, PlaqueWhite, leave),
                FooterButton(footer, Width - FooterButtonWidth, "继续", SettingsGraphic.Part.Play, Yellow, Back));
        }

        static Button FooterButton(Transform footer, float x, string label, SettingsGraphic.Part icon, Color face, Action action,
            Color? ink = null)
        {
            const float height = 36;
            Graphic(footer, "按钮投影", SettingsGraphic.Part.Plaque, x, 5, FooterButtonWidth, height, new Color32(18, 18, 18, 65));
            var button = ActionButton(footer, label, x, 3, FooterButtonWidth, height, face, action, shape: SettingsGraphic.Part.Plaque);
            Graphic(button.transform, "图标", icon, 7, 6, 24, 24, ink ?? Ink);
            Caption(button.transform, label, 33, FooterButtonWidth - 38, height, 17, ink ?? Ink).fontStyle = FontStyle.Bold;
            return button;
        }

        void OpenQuitDialog()
        {
            if (overlay || closing || !quitButton || ConfirmationOpen) return;
            fallback = quitButton;
            confirmation = ConfirmationDialog.Show(controls, quitButton, "是否退出游戏？",
                ConfirmationDialog.Theme.Red, QuitGame, icon: SettingsGraphic.Part.Power);
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        void ScrollRail(RectTransform content)
        {
            var rail = Panel(content, "滚动轨道", Inset + Width + 12, ViewTop, 5, ViewHeight, new Color32(36, 38, 36, 45));
            rail.raycastTarget = true;
            var handle = Panel(rail.transform, "滚动位置", 0, 0, 0, 0, Ink);
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            var wheel = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
            wheel.callback.AddListener(data => scroll.OnScroll((PointerEventData)data));
            rail.gameObject.AddComponent<EventTrigger>().triggers.Add(wheel);
        }

        float CrosshairPreview(float y)
        {
            const float height = 128;
            var panel = Place(rows, "准星预览", 0, y, Width, height);
            SilkUi.Art(panel, "关卡实景", workshopView, 0, 0, Width, height);
            var centre = Place(panel, "准星图案", Width / 2, height / 2, 34, 34);
            centre.pivot = Vector2.one * .5f;
            centre.gameObject.AddComponent<CanvasRenderer>();
            var sight = centre.gameObject.AddComponent<WorkshopGlyph>();
            sight.raycastTarget = false;
            sight.Show(0, true, false, true, true);
            sight.enabled = GameSettings.Current.crosshair;
            return height + 5;
        }

        float Row(SettingItem item, float y)
        {
            var row = Graphic(rows, item.label, SettingsGraphic.Part.Row, 0, y, Width, RowHeight, Color.white).rectTransform;
            string label = item.kind == SettingItem.Kind.Resolution ? "分辨率" : item.label;
            bool help = !string.IsNullOrEmpty(item.help);
            Label(row, label, 21, help ? 3 : 0, Width - ControlWidth - 70, help ? 31 : RowHeight, 20, Paper, Body);
            if (help) Label(row, item.help, 22, 29, Width - ControlWidth - 70, 22, 13, Muted, Body);
            if (item.kind == SettingItem.Kind.Options && item.names.Length == 2) ToggleRow(row, item);
            else if (item.kind == SettingItem.Kind.Slider && item.label != "门中门层数") SliderRow(row, item);
            else ChoiceRow(row, item);
            return RowHeight + 5;
        }

        void ToggleRow(RectTransform row, SettingItem item)
        {
            float w = ControlWidth;
            var bar = Graphic(row, "分段选择", SettingsGraphic.Part.Pill, Width - 18 - w, 10, w, 36, Rail);
            var options = new Selectable[2];
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                bool selected = i == item.Index;
                string key = item.label + "/" + item.names[i];
                options[i] = ActionButton(bar.transform, key, i * w / 2, 0, w / 2, 36, selected ? Paper : Color.clear,
                    () => Change(item, index, key), item.names[i], SettingsGraphic.Part.Pill, selected ? Ink : Paper);
            }
            ListRow(options);
        }

        void SliderRow(RectTransform row, SettingItem item)
        {
            float w = ControlWidth - 52;
            var track = Place(row, item.label + "滑轨", Width - 18 - ControlWidth, 10, w, 36);
            track.gameObject.AddComponent<Image>().color = Color.clear;
            var groove = Panel(track, "轨道", 9, 16, w - 18, 4, Rail);
            var fill = Panel(groove.transform, "已设值", 0, 0, 0, 0, Yellow);
            var travel = Place(track, "滑动范围", 9, 12, w - 18, 12);
            var handle = Graphic(travel, "滑块", SettingsGraphic.Part.Pill, 0, 0, 20, 0, Paper);
            handle.rectTransform.pivot = Vector2.one * .5f;
            var slider = track.gameObject.AddComponent<Slider>();
            ButtonColors(slider, handle, Paper);
            slider.handleRect = handle.rectTransform;
            slider.fillRect = fill.rectTransform;
            slider.wholeNumbers = true;
            slider.maxValue = item.steps;
            slider.SetValueWithoutNotify(item.Index);
            var value = Label(row, item.Value, Width - 65, 9, 47, 38, 19, Paper, Body, TextAnchor.MiddleRight);
            slider.onValueChanged.AddListener(v => { item.Choose(Mathf.RoundToInt(v)); value.text = item.Value; });
            ListRow(slider);
        }

        void ChoiceRow(RectTransform row, SettingItem item)
        {
            Button trigger = null;
            trigger = ActionButton(row, item.label + "选项", Width - 18 - ControlWidth, 10, ControlWidth, 36, Paper,
                () => OpenChoices(item, trigger), shape: SettingsGraphic.Part.Pill);
            Caption(trigger.transform, item.Value, 17, ControlWidth - 55, 36, 17, Ink, TextAnchor.MiddleLeft);
            Graphic(trigger.transform, "展开", SettingsGraphic.Part.Arrow, ControlWidth - 30, 11, 15, 15, Ink);
            ListRow(trigger);
        }

        void OpenChoices(SettingItem item, Button trigger)
        {
            bool resolution = item.kind == SettingItem.Kind.Resolution;
            var sizes = resolution ? GameSettings.Current.DisplaySizes() : null;
            if (resolution)
            {
                var presets = GameSettings.ResolutionPresets;
                for (int i = presets.Length - 1; i >= 0; i--)
                {
                    sizes.Remove(presets[i].size);
                    sizes.Insert(0, presets[i].size);
                }
            }
            int selected = resolution ? sizes.IndexOf(GameSettings.Current.Resolution) : item.Index;
            int count = resolution ? sizes.Count : item.steps + 1;
            OpenOverlay("展开选项", trigger);
            var blocker = Panel(overlay, "收起选项", 0, 0, PageWidth, layoutSize.y, new Color32(12, 14, 14, 38));
            var dismiss = SelectableButton(blocker, CloseOverlay);
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };

            var r = (RectTransform)trigger.transform;
            var corner = page.InverseTransformPoint(r.TransformPoint(new Vector2(r.rect.xMin, r.rect.yMin)));
            float x = corner.x - page.rect.xMin, y = page.rect.yMax - corner.y + 4;
            const float optionH = 35;
            float height = Mathf.Min(count * optionH, optionH * 6);
            if (y + height > FooterY) y -= height + r.rect.height + 8;
            y = Mathf.Clamp(y, 4, layoutSize.y - height - 4);
            var box = Panel(overlay, "选项底板", x, y, ControlWidth, height + 4, Ink);
            var list = Scroller(box.transform, "可选值", 2, 2, ControlWidth - 4, height);
            list.content.sizeDelta = new Vector2(ControlWidth - 4, count * optionH);
            var buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                string title = resolution ? ResolutionTitle(sizes[i]) : item.names != null ? item.names[i] : i.ToString();
                var b = ActionButton(list.content, title, 0, i * optionH, ControlWidth - 4, optionH,
                    i == selected ? Yellow : Paper, () =>
                    {
                        CloseOverlay();
                        if (index == selected) return;
                        if (resolution)
                        {
                            var settings = GameSettings.Current;
                            settings.SetResolution(sizes[index]);
                            settings.ApplyDisplay();
                            settings.Save();
                            Draw(rows.anchoredPosition.y, trigger.name);
                        }
                        else Change(item, index, trigger.name);
                    });
                Caption(b.transform, title, 15, ControlWidth - 38, optionH, 16, Ink, TextAnchor.MiddleLeft);
                if (i == selected) Panel(b.transform, "当前值", 0, 0, 5, optionH, Ink);
                b.gameObject.AddComponent<ScrollFocus>().scroll = list;
                buttons[i] = b;
            }
            for (int i = 0; i < count; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = i == 0 ? null : buttons[i - 1], selectOnDown = i == count - 1 ? null : buttons[i + 1] };
            fallback = buttons[Mathf.Clamp(selected, 0, count - 1)];
            Focus(fallback);
        }

        static string ResolutionTitle(Vector2Int size)
        {
            string value = size.x + " × " + size.y;
            foreach (var preset in GameSettings.ResolutionPresets)
                if (preset.size == size) return value + "   " + preset.name;
            return value;
        }

        void OpenOverlay(string name, Selectable trigger)
        {
            overlayTrigger = trigger;
            controls.interactable = controls.blocksRaycasts = false;
            overlay = Place(page, name, 0, 0, PageWidth, layoutSize.y);
        }

        void CloseOverlay()
        {
            if (!overlay) return;
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
            overlay = null;
            controls.interactable = controls.blocksRaycasts = true;
            fallback = overlayTrigger;
            overlayTrigger = null;
            Focus(fallback);
        }

        float KeyGuide(float y)
        {
            var toggle = ActionButton(rows, "按键说明", 0, y + 8, 148, 35, Paper, () =>
            {
                showKeys = !showKeys;
                Draw(showKeys ? float.MaxValue : rows.anchoredPosition.y, "按键说明");
            }, showKeys ? "收起按键说明" : "按键说明");
            ListRow(toggle);
            y += 52;
            if (!showKeys)
                return y;
            string[,] keys = {
                { "移动", "WASD / 方向键" }, { "转动视角", "移动鼠标" }, { "地面跳跃", "空格" }, { "背包点火 / 熄火", "E" },
                { "定向推进", "点按 / 按住 Shift" }, { "垂直上冲", "点按 / 按住空格" }, { "青门 / 放置装置", "鼠标左键" },
                { "朱门", "鼠标右键" }, { "切换道具", "1 / 2 / 3 / 滚轮" }, { "重试 / 重开", "R / T" }, { "暂停 / 继续", "Esc" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                float x = (i % 2) * (Width / 2), line = y + (i / 2) * 27;
                Label(rows, keys[i, 0], x, line, 108, 26, 15, Ink, Body);
                Label(rows, keys[i, 1], x + 108, line, 220, 26, 15, Ink, Body, TextAnchor.MiddleLeft);
            }
            return y + ((keys.GetLength(0) + 1) / 2) * 27 + 4;
        }

        void NavRow(params Selectable[] items) => navigationRows.Add(items);

        void ListRow(params Selectable[] items)
        {
            foreach (var item in items)
                item.gameObject.AddComponent<ScrollFocus>().scroll = scroll;
            NavRow(items);
        }

        static Selectable Nearest(Selectable[] line, Selectable from)
        {
            var source = (RectTransform)from.transform;
            float x = source.TransformPoint(source.rect.center).x;
            Selectable nearest = line[0];
            float best = float.PositiveInfinity;
            foreach (var item in line)
            {
                var r = (RectTransform)item.transform;
                float distance = Mathf.Abs(r.TransformPoint(r.rect.center).x - x);
                if (distance < best)
                {
                    nearest = item;
                    best = distance;
                }
            }
            return nearest;
        }

        void WireNavigation()
        {
            for (int i = 0; i < navigationRows.Count; i++)
            {
                var line = navigationRows[i];
                for (int j = 0; j < line.Length; j++)
                {
                    line[j].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = j > 0 ? line[j - 1] : null,
                        selectOnRight = j + 1 < line.Length ? line[j + 1] : null,
                        selectOnUp = i > 0 ? Nearest(navigationRows[i - 1], line[j]) : null,
                        selectOnDown = i + 1 < navigationRows.Count ? Nearest(navigationRows[i + 1], line[j]) : null
                    };
                }
            }
        }

        void Change(SettingItem item, int choice, string focusName)
        {
            if (choice == item.Index)
                return;
            item.Choose(choice);
            Draw(rows.anchoredPosition.y, focusName);
        }

        void ResetCategory()
        {
            var items = Array.FindAll(GameSettings.Items, item => item.category == category);
            bool resetDisplay = Array.Exists(items, item => item.display && item.Changed);
            foreach (var item in items)
                item.ResetValue();
            var settings = GameSettings.Current;
            settings.Apply();
            if (resetDisplay) settings.ApplyDisplay();
            settings.Save();
            Draw(rows.anchoredPosition.y, ResetLabel);
        }

        public void Back()
        {
            if (ConfirmationOpen) { confirmation.Back(); return; }
            if (overlay) { CloseOverlay(); return; }
            if (closing)
                return;
            closing = true;
            sheet.interactable = sheet.blocksRaycasts = false;
            StopAllCoroutines();
            StartCoroutine(Animate(false));
        }

        public void Close() => gameObject.SetActive(false);

        void OnDisable()
        {
            if (UIManager.Instance) UIManager.Instance.Remove(this);
            closing = false;
            overlay = null;
        }

        void Update()
        {
            if (!closing && !ConfirmationOpen && page.rect.size != layoutSize && page.rect.width > 0 && page.rect.height > 0)
            {
                var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                Draw(rows ? rows.anchoredPosition.y : 0, overlay && overlayTrigger ? overlayTrigger.name : selected ? selected.name : null);
            }
        }

        void LateUpdate()
        {
            if (!closing && !ConfirmationOpen && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                Focus(fallback);
        }
    }
}
