using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.Lobby;
using static Kiva.UI.NightUi;

namespace Kiva.UI
{
    public sealed class SettingsPanel : MonoBehaviour, IScreen
    {
        const float PageWidth = 558, PageHeight = 568, Inset = 24, Width = PageWidth - 2 * Inset;
        const float RowHeight = 77, ViewTop = 133, ViewHeight = 350, FooterY = 501;
        const float DefaultSeconds = 10;
        static readonly string[] Categories = { "界面", "操作", "画面", "音频" };
        static readonly Color Ink = new Color32(245, 243, 255, 255);
        static readonly Color Muted = new Color32(187, 195, 221, 255);
        static readonly Color Accent = new Color32(216, 206, 255, 255);
        static readonly Color RuleTint = new Color32(169, 182, 221, 67);
        static readonly Color Face = new Color32(51, 59, 89, 201);
        static readonly Color Deep = new Color32(25, 32, 55, 219);
        static readonly Color ActiveFace = new Color32(96, 91, 139, 240);
        static readonly Color ActiveBase = new Color32(59, 61, 98, 245);

        [SerializeField] RectTransform page;
        [SerializeField] Texture2D workshopView;
        readonly List<Selectable[]> navigationRows = new List<Selectable[]>();
        RectTransform rows, footer;
        CanvasGroup controls, sheet;
        ScrollRect scroll;
        Text timer;
        Selectable fallback;
        Action close, leave;
        bool pending, closing, showKeys;
        float deadline, reveal;
        string category = Categories[0], stageTitle, displayFocus;
        Vector2 rest;
        DisplaySnapshot before;

        struct DisplaySnapshot
        {
            bool custom, windowed;
            int width, height, visibleWidth, visibleHeight;
            FullScreenMode mode;

            public static DisplaySnapshot Capture()
            {
                var s = GameSettings.Current;
                return new DisplaySnapshot
                {
                    custom = s.customDisplay,
                    windowed = s.windowed,
                    width = s.width,
                    height = s.height,
                    visibleWidth = Screen.width,
                    visibleHeight = Screen.height,
                    mode = Screen.fullScreenMode
                };
            }

            public void Restore()
            {
                var s = GameSettings.Current;
                s.customDisplay = custom;
                s.windowed = windowed;
                s.width = width;
                s.height = height;
                s.RequestDisplay(new Vector2Int(visibleWidth, visibleHeight), mode);
            }
        }

        void Awake()
        {
            sheet = page.GetComponent<CanvasGroup>();
            rest = page.anchoredPosition;
        }

        public void Open(Action onClose, Action onLeave = null, string status = null)
        {
            close = onClose;
            leave = onLeave;
            stageTitle = status;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            sheet.interactable = sheet.blocksRaycasts = true;
            Draw();
            StartCoroutine(Animate(true));
            if (UIManager.Instance) UIManager.Instance.Push(this);
        }

        // Stays open through the closing animation; Back ignores repeats while it plays.
        public bool IsOpen => this && isActiveAndEnabled;

        IEnumerator Animate(bool opening)
        {
            float target = opening ? 1f : 0f;
            do
            {
                reveal = Mathf.MoveTowards(reveal, target, Time.unscaledDeltaTime / .18f);
                float t = Mathf.SmoothStep(0, 1, reveal);
                page.anchoredPosition = rest + new Vector2(38, 18) * (1 - t);
                sheet.alpha = t;
                if (reveal != target)
                    yield return null;
            } while (reveal != target);
            if (!opening)
                close();
        }

        void Draw(float offset = 0, string focusName = null)
        {
            Clear(page);
            navigationRows.Clear();
            var content = Place(page, "设置内容", 0, 0, PageWidth, PageHeight);
            controls = content.gameObject.AddComponent<CanvasGroup>();
            Header(content);
            var viewport = Place(content, "选项列表", Inset, ViewTop, Width, ViewHeight);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            rows = Place(viewport, "设置项", 0, 0, Width, 0);
            scroll.content = rows;

            float y = 0;
            if (category == "界面")
                y = CrosshairPreview();
            foreach (var item in GameSettings.Items)
                if (item.category == category)
                    y += Row(item, y);
            if (category == "操作")
                y = KeyGuide(y);
            rows.sizeDelta = new Vector2(Width, y);
            rows.anchoredPosition = Vector2.up * Mathf.Clamp(offset, 0, Mathf.Max(0, y - ViewHeight));
            if (y > ViewHeight)
                ScrollRail(content);

            Rule(content, FooterY - 10);
            footer = Place(content, "设置操作", Inset, FooterY, Width, 44);
            var reset = ActionButton(footer, "恢复本页默认", 0, 0, 143, 43, ResetCategory);
            if (leave == null)
                NavRow(reset);
            else
                NavRow(reset, ActionButton(footer, "返回大厅", 249, 0, 119, 43, leave),
                ActionButton(footer, "继续", 380, 0, 130, 43, Back, true));
            WireNavigation();
            foreach (var line in navigationRows)
                foreach (var item in line)
                    if (item.name == focusName)
                    {
                        Focus(item);
                        return;
                    }
            Focus(fallback);
        }

        void Header(RectTransform content)
        {
            float titleX = Inset;
            if (leave == null)
            {
                var back = ActionButton(content, "返回", Inset, 17, 42, 42, Back, caption: "");
                Shape(back.transform, "返回箭头", SettingShape.Kind.Chevron, 16, 14, 9, 14, Ink, Ink);
                NavRow(back);
                titleX += 55;
            }
            Label(content, "设置", titleX, 10, 180, 58, 43, Ink, NightUi.Display);
            if (!string.IsNullOrEmpty(stageTitle))
                Label(content, stageTitle, 258, 22, 276, 32, 18, Muted, Body, TextAnchor.MiddleRight);
            var tabs = new Selectable[Categories.Length];
            float tabWidth = (Width - 8 * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < Categories.Length; i++)
            {
                string tab = Categories[i];
                var button = ActionButton(content, tab, Inset + i * (tabWidth + 8), 76, tabWidth, 40, () =>
                {
                    if (category == tab)
                        return;
                    category = tab;
                    Draw();
                }, tab == category);
                tabs[i] = button;
                if (tab == category)
                    fallback = button;
            }
            NavRow(tabs);
        }

        static LobbyCrystalFrame Glass(RectTransform rect, bool active, float cut)
        {
            var graphic = rect.gameObject.AddComponent<LobbyCrystalFrame>();
            graphic.Style(cut, active ? 1.8f : 1, active ? ActiveFace : Face, active ? ActiveBase : Deep,
                active ? Accent : new Color32(172, 184, 218, 125), new Color32(119, 130, 177, 70));
            return graphic;
        }

        static void FocusEdge(Selectable control, float cut)
        {
            var r = Place(control.transform, "焦点折光", 0, 0, 0, 0);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var rim = r.gameObject.AddComponent<LobbyCrystalFrame>();
            rim.raycastTarget = false;
            rim.Style(cut, 2, new Color32(171, 161, 255, 32), Color.clear, Ink, new Color32(177, 172, 246, 85));
            var overlay = r.gameObject.AddComponent<CanvasGroup>();
            overlay.interactable = overlay.blocksRaycasts = false;
            control.gameObject.AddComponent<LobbyPlaqueFocus>().Bind(overlay, true);
        }

        static Button ActionButton(Transform parent, string name, float x, float y, float w, float h,
            Action action, bool active = false, string caption = null)
        {
            var rect = Place(parent, name, x, y, w, h);
            var button = SelectableButton(Glass(rect, active, 7), action);
            button.transition = Selectable.Transition.None;
            FocusEdge(button, 7);
            if (caption != "")
                Label(rect, caption ?? name, 0, 0, w, h, 17, active ? Ink : Muted, Body, TextAnchor.MiddleCenter);
            return button;
        }

        static void Rule(Transform parent, float y) =>
            Panel(parent, "分隔线", Inset, y, Width, 1, RuleTint);

        void ScrollRail(RectTransform content)
        {
            var rail = Panel(content, "滚动轨道", PageWidth - 14, ViewTop, 4, ViewHeight, RuleTint);
            rail.raycastTarget = true;
            var handle = Panel(rail.transform, "滚动位置", 0, 0, 4, 1, Muted);
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
        }

        float CrosshairPreview()
        {
            const float height = 146;
            var mask = Place(rows, "准星预览", 0, 0, Width, height);
            Glass(mask, false, 11).raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            SilkUi.Art(mask, "关卡实景", workshopView, 0, 0, Width, height);
            var centre = Place(mask, "准星图案", Width / 2, height / 2, 34, 34);
            centre.pivot = Vector2.one * .5f;
            centre.gameObject.AddComponent<CanvasRenderer>();
            var sight = centre.gameObject.AddComponent<WorkshopGlyph>();
            sight.raycastTarget = false;
            sight.Show(0, true, false, true, true);
            sight.enabled = GameSettings.Current.crosshair;
            return height + 8;
        }

        float Row(SettingItem item, float y)
        {
            bool resolution = item.kind == SettingItem.Kind.Resolution;
            float height = resolution ? RowHeight + 41 : RowHeight;
            var row = Place(rows, item.label, 0, y, Width, height);
            Label(row, item.label, 0, 4, 208, 37, 21, Ink, Body);
            if (item.kind == SettingItem.Kind.Slider && item.label != "门中门层数")
                SliderRow(row, item);
            else if (item.kind == SettingItem.Kind.Options && item.names.Length == 2)
                ToggleRow(row, item);
            else
                StepRow(row, item, resolution);
            if (!string.IsNullOrEmpty(item.help))
                Label(row, item.help, 0, height - 37, Width, 35, 15, Muted, Body);
            Panel(row, "分隔线", 0, height - 1, Width, 1, RuleTint);
            return height;
        }

        void ToggleRow(RectTransform row, SettingItem item)
        {
            var options = new Selectable[2];
            float buttonWidth = Mathf.Max(item.names[0].Length, item.names[1].Length) > 3 ? 115 : 92;
            for (int i = 0; i < 2; i++)
            {
                int choice = i;
                string key = item.label + "/" + item.names[i];
                options[i] = ActionButton(row, key, Width - (2 - i) * buttonWidth - (1 - i) * 6, 5, buttonWidth, 33,
                    () => Change(item, choice, key), i == item.Index, item.names[i]);
            }
            ListRow(options);
        }

        void SliderRow(RectTransform row, SettingItem item)
        {
            var track = Place(row, item.label + "滑轨", 245, 5, 192, 33);
            track.gameObject.AddComponent<Image>().color = Color.clear;
            Panel(track, "轨道", 8, 15, 176, 3, RuleTint);
            var travel = Place(track, "游标范围", 8, 6, 176, 21);
            var handle = Shape(travel, "水晶游标", SettingShape.Kind.Diamond, 0, 0, 15, 21, Ink, Accent);
            handle.rectTransform.sizeDelta = new Vector2(15, 0);
            handle.rectTransform.pivot = Vector2.one * .5f;
            handle.rectTransform.anchoredPosition = Vector2.zero;
            var slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.handleRect = handle.rectTransform;
            slider.wholeNumbers = true;
            slider.maxValue = item.steps;
            slider.SetValueWithoutNotify(item.Index);
            FocusEdge(slider, 6);
            var value = Label(row, item.Value, 445, 4, 65, 36, 19, Accent, Body, TextAnchor.MiddleRight);
            slider.onValueChanged.AddListener(v => { item.Choose(Mathf.RoundToInt(v)); value.text = item.Value; });
            ListRow(slider);
        }

        void StepRow(RectTransform row, SettingItem item, bool resolution)
        {
            Button Step(int direction, float x, string caption)
            {
                string key = item.label + caption;
                return ActionButton(row, key, x, 5, 39, 33, () =>
                {
                    int choice = resolution ? direction : Mathf.Clamp(item.Index + direction, 0, item.steps);
                    Change(item, choice, key);
                }, caption: caption);
            }
            var minus = Step(-1, 306, "−");
            Label(row, item.Value, 347, 5, 121, 33, 16, Ink, Body, TextAnchor.MiddleCenter);
            ListRow(minus, Step(1, 471, "＋"));
            if (!resolution)
                return;
            var presets = GameSettings.ResolutionPresets;
            var buttons = new Selectable[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                var preset = presets[i];
                string key = item.label + "/" + preset.name;
                buttons[i] = ActionButton(row, key, 279 + i * 79, 46, 73, 30, () =>
                {
                    var settings = GameSettings.Current;
                    if (settings.width == preset.size.x && settings.height == preset.size.y)
                        return;
                    PreviewDisplay(() => { settings.SetResolution(preset.size); settings.ApplyDisplay(); }, key);
                }, preset.size == GameSettings.Current.Resolution, preset.name);
            }
            ListRow(buttons);
        }

        float KeyGuide(float y)
        {
            var toggle = ActionButton(rows, "按键说明", 0, y + 8, 132, 35, () =>
            {
                showKeys = !showKeys;
                Draw(showKeys ? float.MaxValue : rows.anchoredPosition.y, "按键说明");
            }, showKeys);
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
                float x = (i % 2) * 260, line = y + (i / 2) * 27;
                Label(rows, keys[i, 0], x, line, 108, 26, 15, Ink, Body);
                Label(rows, keys[i, 1], x + 102, line, 146, 26, 15, Muted, Body, TextAnchor.MiddleRight);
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
            if (item.kind != SettingItem.Kind.Resolution && choice == item.Index)
                return;
            if (item.display)
            {
                PreviewDisplay(() => item.Choose(choice, false), focusName);
                return;
            }
            item.Choose(choice);
            Draw(rows.anchoredPosition.y, focusName);
        }

        void PreviewDisplay(Action apply, string focusName)
        {
            before = DisplaySnapshot.Capture();
            displayFocus = focusName;
            pending = true;
            apply();
            Draw(rows.anchoredPosition.y, focusName);
            deadline = Time.unscaledTime + DefaultSeconds;
            controls.interactable = controls.blocksRaycasts = false;
            footer.gameObject.SetActive(false);
            var banner = Place(page, "显示设置确认栏", Inset, FooterY - 3, Width, 51);
            timer = Label(banner, "", 0, 0, 269, 51, 16, Ink, Body);
            UpdateTimer(DefaultSeconds);
            var keep = ActionButton(banner, "保留", 274, 4, 109, 43, () => Resolve(true), true);
            var revert = ActionButton(banner, "还原", 393, 4, 117, 43, () => Resolve(false));
            navigationRows.Clear();
            NavRow(keep, revert);
            WireNavigation();
            fallback = keep;
            Focus(keep);
        }

        void UpdateTimer(float seconds) =>
            timer.text = GameSettings.Current.DisplayChanging ? "正在切换画面尺寸…" :
                $"保留 {Screen.width} × {Screen.height}？\n{Mathf.CeilToInt(seconds)} 秒后自动还原";

        void Resolve(bool keep)
        {
            var settings = GameSettings.Current;
            if (!pending || (keep && settings.DisplayChanging))
                return;
            if (!keep)
                before.Restore();
            else if (settings.width > 0 && settings.height > 0)
                settings.SetResolution(new Vector2Int(Screen.width, Screen.height));
            pending = false;
            settings.Save();
            Draw(rows.anchoredPosition.y, displayFocus);
        }

        void ResetCategory()
        {
            var items = Array.FindAll(GameSettings.Items, item => item.category == category);
            void ResetPage()
            {
                foreach (var item in items)
                    item.ResetValue();
                GameSettings.Current.Apply();
            }
            if (Array.Exists(items, item => item.display && item.Changed))
                PreviewDisplay(() => { ResetPage(); GameSettings.Current.ApplyDisplay(); }, "恢复本页默认");
            else
            {
                ResetPage();
                GameSettings.Current.Save();
                Draw(rows.anchoredPosition.y, "恢复本页默认");
            }
        }

        public void Back()
        {
            if (pending)
            {
                Resolve(false);
                return;
            }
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
            if (pending)
            {
                before.Restore();
                GameSettings.Current.Save();
                pending = false;
            }
            closing = false;
            reveal = 0;
        }

        void Update()
        {
            if (!pending)
                return;
            float remaining = deadline - Time.unscaledTime;
            if (remaining <= 0)
                Resolve(false);
            else
                UpdateTimer(remaining);
        }

        void LateUpdate()
        {
            if (!closing && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                Focus(fallback);
        }
    }
}
