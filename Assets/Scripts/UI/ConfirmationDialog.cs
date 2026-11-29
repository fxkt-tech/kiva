using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kiva.Core;
using static Kiva.UI.NightUi;

namespace Kiva.UI
{
    public sealed class ConfirmationDialog : MonoBehaviour, IScreen
    {
        public enum Theme { Yellow, Red }

        const float Padding = 24, ButtonHeight = 36, ButtonGap = 10;
        static readonly Color AlertRed = new Color32(204, 48, 42, 255);
        CanvasGroup owner;
        bool ownerBlockedRaycasts;
        Selectable trigger;
        Action confirm, cancel;
        RectTransform card, shadow, viewport;
        Text body;
        Button no, yes;

        public bool IsOpen => this && isActiveAndEnabled && owner;

        // The dialog is a sibling of the disabled content so its own controls remain interactive.
        public static ConfirmationDialog Show(CanvasGroup owner, Selectable trigger, string message, Theme theme,
            Action onConfirm, Action onCancel = null, SettingsGraphic.Part? icon = null)
        {
            if (!owner || !owner.isActiveAndEnabled || !owner.interactable) return null;
            var root = Place(owner.transform.parent, "确认弹窗", 0, 0, 0, 0);
            Stretch(root);
            var dialog = root.gameObject.AddComponent<ConfirmationDialog>();
            dialog.owner = owner;
            dialog.ownerBlockedRaycasts = owner.blocksRaycasts;
            dialog.trigger = trigger;
            dialog.confirm = onConfirm;
            dialog.cancel = onCancel;
            owner.interactable = owner.blocksRaycasts = false;
            dialog.Build(message, theme, icon);
            if (UIManager.Instance) UIManager.Instance.Push(dialog);
            Focus(dialog.no);
            return dialog;
        }

        void Build(string message, Theme theme, SettingsGraphic.Part? icon)
        {
            var shade = Panel(transform, "遮罩", 0, 0, 0, 0, new Color32(19, 20, 21, 164));
            shade.raycastTarget = true;
            Stretch(shade.rectTransform);
            shadow = Graphic(transform, "投影", SettingsGraphic.Part.DialogSurface, 0, 0, 0, 0,
                new Color32(17, 18, 19, 65)).rectTransform;
            card = Graphic(transform, "确认面板", SettingsGraphic.Part.DialogSurface, 0, 0, 0, 0,
                new Color32(241, 240, 236, 255)).rectTransform;
            shadow.anchorMin = shadow.anchorMax = shadow.pivot = Vector2.one * .5f;
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one * .5f;
            shadow.anchoredPosition = Vector2.down * 4;

            Color accent = theme == Theme.Red ? AlertRed : Yellow;
            Band(Graphic(card, "主题色带", SettingsGraphic.Part.DialogEdge, 0, 0, 20, 0, accent).rectTransform);
            Band(Panel(card, "主题线", 23, 0, 3, 0, accent).rectTransform);
            Band(Panel(card, "主题细线", 29, 0, 1.5f, 0, accent).rectTransform);

            if (icon.HasValue) Graphic(card, "图标", icon.Value, 53, 42, 31, 31, Ink);
            viewport = Place(card, "正文区域", icon.HasValue ? 97 : 54, Padding, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            body = Label(viewport, message, 0, 0, 0, 0, 24, Ink, Body);
            body.fontStyle = FontStyle.Bold;
            body.raycastTarget = true;
            body.gameObject.AddComponent<CenteredButtonText>();
            var scroll = viewport.gameObject.AddComponent<SettingsScrollRect>();
            scroll.viewport = viewport;
            scroll.content = body.rectTransform;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 3;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            no = ActionButton(card, "否", 0, 0, 115, ButtonHeight, new Color32(203, 204, 200, 255),
                Back, "否", SettingsGraphic.Part.Plaque);
            yes = ActionButton(card, "是", 0, 0, 115, ButtonHeight, accent, () => Finish(confirm),
                "是", SettingsGraphic.Part.Plaque, theme == Theme.Red ? Color.white : Ink);
            Stretch(no.GetComponentInChildren<Text>().rectTransform);
            Stretch(yes.GetComponentInChildren<Text>().rectTransform);
            no.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = yes };
            yes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = no };
            Layout();
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static void Band(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.up;
        }

        void Layout()
        {
            Vector2 room = ((RectTransform)transform).rect.size;
            float width = Mathf.Clamp(room.x - 32, 1, 500);
            float textWidth = Mathf.Max(1, width - viewport.anchoredPosition.x - Padding);
            body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
            float textHeight = Mathf.Max(68, Mathf.Ceil(body.preferredHeight));
            float viewHeight = Mathf.Min(textHeight, Mathf.Max(1, room.y - 32 - 3 * Padding - ButtonHeight));
            viewport.sizeDelta = new Vector2(textWidth, viewHeight);
            body.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
            float height = 3 * Padding + viewHeight + ButtonHeight;
            card.sizeDelta = shadow.sizeDelta = new Vector2(width, height);
            float buttonWidth = Mathf.Clamp((width - 54 - Padding - ButtonGap) * .5f, 1, 115);
            var noRect = (RectTransform)no.transform;
            var yesRect = (RectTransform)yes.transform;
            noRect.sizeDelta = yesRect.sizeDelta = new Vector2(buttonWidth, ButtonHeight);
            yesRect.anchoredPosition = new Vector2(width - Padding - buttonWidth, Padding + ButtonHeight - height);
            noRect.anchoredPosition = yesRect.anchoredPosition + Vector2.left * (buttonWidth + ButtonGap);
        }

        void OnRectTransformDimensionsChange()
        {
            if (yes) Layout();
        }

        void LateUpdate()
        {
            if (!owner || !owner.isActiveAndEnabled)
            {
                gameObject.SetActive(false);
                return;
            }
            if (!EventSystem.current || (UIManager.Instance && !UIManager.Instance.IsTop(this))) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected != yes.gameObject && selected != no.gameObject) Focus(no);
        }

        public void Back() => Finish(cancel);

        void Finish(Action action)
        {
            if (!IsOpen) return;
            gameObject.SetActive(false);
            if (trigger && trigger.IsInteractable()) Focus(trigger);
            action?.Invoke();
        }

        void OnDisable()
        {
            if (UIManager.Instance) UIManager.Instance.Remove(this);
            if (owner)
            {
                owner.interactable = true;
                owner.blocksRaycasts = ownerBlockedRaycasts;
                owner = null;
            }
            Destroy(gameObject);
        }
    }
}
