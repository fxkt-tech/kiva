using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static Kiva.UI.NightUi;

namespace Kiva.UI
{
    internal static class PageBreadcrumb
    {
        internal static Text Draw(RectTransform parent, float left, float right, string current,
            IEnumerable<(string title, Action open)> ancestors = null)
        {
            const float height = 40, gap = 16;
            var row = Place(parent, "面包屑", left, 14, -left - right, height);
            row.anchorMax = Vector2.one;
            row.gameObject.AddComponent<RectMask2D>();
            float x = 0;
            if (ancestors != null)
            {
                foreach (var (title, open) in ancestors)
                {
                    var button = open == null ? null : ActionButton(row, "前往" + title, x, 0, 0, height,
                        Color.clear, open, shape: SettingsGraphic.Part.DialogSurface);
                    var text = Caption(button ? button.transform : row, title, button ? 0 : x, 0, height, 20,
                        new Color32(70, 71, 71, 255));
                    float width = Mathf.Ceil(text.preferredWidth) + 12;
                    text.rectTransform.sizeDelta = new Vector2(width, height);
                    if (button)
                    {
                        ((RectTransform)button.transform).sizeDelta = text.rectTransform.sizeDelta;
                        var colors = button.colors;
                        colors.highlightedColor = new Color(1, 1, 1, .70f);
                        colors.selectedColor = new Color(1, 1, 1, .45f);
                        colors.pressedColor = new Color(1, 1, 1, .85f);
                        button.colors = colors;
                    }
                    x += width;
                    Caption(row, "/", x, gap, height, 20, new Color32(94, 96, 96, 255));
                    x += gap;
                }
            }
            var leaf = Caption(row, current, x, -x, height, 23, Ink, TextAnchor.MiddleLeft);
            leaf.rectTransform.anchorMax = Vector2.one;
            leaf.fontStyle = FontStyle.Bold;
            leaf.horizontalOverflow = HorizontalWrapMode.Wrap;
            leaf.verticalOverflow = VerticalWrapMode.Truncate;
            leaf.resizeTextForBestFit = true;
            leaf.resizeTextMinSize = 16;
            leaf.resizeTextMaxSize = 23;
            return leaf;
        }
    }
}
