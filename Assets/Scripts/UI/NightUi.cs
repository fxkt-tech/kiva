using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;

namespace Kiva.UI
{
    // Shared typography and controls for the pause menu.
    public static class NightUi
    {
        internal static readonly Color Ink = new Color32(39, 40, 40, 255), Paper = new Color32(246, 246, 242, 255);
        internal static readonly Color PlaqueWhite = new Color32(239, 239, 237, 255);
        internal static readonly Color ExitRed = new Color32(166, 49, 55, 255);
        internal static readonly Color Yellow = new Color32(255, 217, 0, 255);

        static Font body, hand, display;
        public static Font Body => body ? body : body = Resources.Load<Font>("NightUi/Body");
        public static Font Hand => hand ? hand : hand = Resources.Load<Font>("NightUi/Hand");
        public static Font Display => display ? display : display = Resources.Load<Font>("NightUi/Display");

        public static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }
        public static Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Place(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
        public static Text Label(Transform parent, string content, float x, float y, float w, float h, int size, Color ink, Font font = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Place(parent, content, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font ? font : Body;
            t.fontSize = size;
            t.color = ink;
            t.text = content;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }
        public static SettingShape Shape(Transform parent, string name, SettingShape.Kind kind, float x, float y, float w, float h, Color first, Color second)
        {
            var s = Place(parent, name, x, y, w, h).gameObject.AddComponent<SettingShape>();
            s.kind = kind;
            s.color = first;
            s.second = second;
            s.raycastTarget = false;
            return s;
        }
        public static Button SelectableButton(Graphic target, Action click)
        {
            target.raycastTarget = true;
            var b = target.gameObject.AddComponent<Button>();
            b.targetGraphic = target;
            var colors = b.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1, .92f, .78f);
            colors.pressedColor = new Color(.82f, .70f, .66f);
            b.colors = colors;
            if (click != null)
                BindClick(b, click);
            return b;
        }
        internal static SettingsGraphic Graphic(Transform parent, string name, SettingsGraphic.Part part,
            float x, float y, float w, float h, Color color)
        {
            var rect = Place(parent, name, x, y, w, h);
            var graphic = rect.gameObject.AddComponent<SettingsGraphic>();
            graphic.part = part;
            graphic.color = color;
            graphic.raycastTarget = false;
            return graphic;
        }

        internal static Text Caption(Transform parent, string text, float x, float width, float height, int size,
            Color ink, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Label(parent, text, x, 0, width, height, size, ink, Body, alignment);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.gameObject.AddComponent<CenteredButtonText>();
            return label;
        }

        internal static void ButtonColors(Selectable control, Graphic surface, Color face)
        {
            Color normal = face == Paper ? (Color)new Color32(220, 222, 218, 255) : face;
            Color lit = face.a == 0 ? (Color)new Color32(121, 123, 121, 255) :
                face == ExitRed ? (Color)new Color32(190, 63, 67, 255) :
                face == Paper || face == PlaqueWhite ? Color.white : Color.Lerp(face, Color.white, .28f);
            surface.color = Color.white;
            control.targetGraphic = surface;
            var colors = control.colors;
            colors.normalColor = normal;
            colors.highlightedColor = lit;
            colors.selectedColor = Color.Lerp(normal, lit, .60f);
            colors.pressedColor = Color.Lerp(lit, Color.black, .20f);
            colors.disabledColor = normal * new Color(.78f, .78f, .78f, 1);
            colors.fadeDuration = .09f;
            control.colors = colors;
            surface.CrossFadeColor(normal, 0, true, true);
        }

        internal static Button ActionButton(Transform parent, string name, float x, float y, float w, float h,
            Color face, Action action, string caption = "", SettingsGraphic.Part? shape = null, Color? ink = null)
        {
            Graphic surface;
            if (shape.HasValue) surface = Graphic(parent, name, shape.Value, x, y, w, h, face);
            else surface = Panel(parent, name, x, y, w, h, face);
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<SettingsButton>();
            ButtonColors(button, surface, face);
            BindClick(button, action);
            if (caption.Length > 0)
                Caption(surface.transform, caption, 0, w, h, 16, ink ?? Ink);
            return button;
        }

        public static void BindClick(Button button, Action action)
        {
            button.onClick.AddListener(() =>
            {
                UiFeedback.Click();
                action();
            });
        }
        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var obj = parent.GetChild(i).gameObject;
                obj.SetActive(false);
                UnityEngine.Object.Destroy(obj);
            }
        }
        public static void Focus(Selectable item)
        {
            if (item && item.isActiveAndEnabled && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(item.gameObject);
        }
    }
}
