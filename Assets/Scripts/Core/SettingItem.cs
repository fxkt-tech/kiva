using System;
using UnityEngine;

namespace Kiva.Core
{
    // Resolution arrows step through display modes. Other controls select an option or slider index.
    public sealed class SettingItem
    {
        public enum Kind
        {
            Slider, Options, Resolution
        }
        public readonly Kind kind;
        public readonly SettingCategory category;
        public readonly string label;
        public readonly string[] names;
        public readonly int steps;
        public string help;
        public string Section { get; private set; }
        // A slider whose few steps read better as a drop-down list.
        public bool ListsSteps { get; private set; }
        // The settings page shows the crosshair under this row.
        public bool PreviewsCrosshair { get; private set; }
        // These settings also change the actual game window.
        public bool display;
        readonly Func<GameSettings, int> index;
        readonly Action<GameSettings, int> choose;
        readonly Func<GameSettings, string> show;
        Func<GameSettings, bool> changed;
        Action<GameSettings> reset;

        public SettingItem(Kind kind, SettingCategory category, string label, string[] names, int steps, Func<GameSettings, int> index,
            Action<GameSettings, int> choose, Func<GameSettings, string> show)
        {
            this.kind = kind;
            this.category = category;
            this.label = label;
            this.names = names;
            this.steps = steps;
            this.index = index;
            this.choose = choose;
            this.show = show;
        }

        public SettingItem InSection(string section)
        {
            Section = section;
            return this;
        }

        public SettingItem Help(string text)
        {
            help = text;
            return this;
        }

        public SettingItem AsList()
        {
            ListsSteps = true;
            return this;
        }

        public SettingItem WithCrosshairPreview()
        {
            PreviewsCrosshair = true;
            return this;
        }
        public SettingItem Display(Func<GameSettings, bool> isChanged, Action<GameSettings> forget)
        {
            display = true;
            changed = isChanged;
            reset = forget;
            return this;
        }

        public int Index => index(GameSettings.Current);
        public string Value => show != null ? show(GameSettings.Current) : names[Index];
        public bool Changed => changed != null ? changed(GameSettings.Current) : index(GameSettings.Current) != index(GameSettings.Defaults);

        // Change, apply and save in one place.
        public void Choose(int value)
        {
            var settings = GameSettings.Current;
            choose(settings, value);
            settings.Apply();
            if (display)
                settings.ApplyDisplay();
            settings.Save();
        }

        public void ResetValue()
        {
            var settings = GameSettings.Current;
            if (reset != null)
                reset(settings);
            else
                choose(settings, index(GameSettings.Defaults));
        }

        public static SettingItem Slider(SettingCategory category, string label, Func<GameSettings, float> get, Action<GameSettings, float> set,
            float min, float max, float unit, string format)
            => new SettingItem(Kind.Slider, category, label, null, Mathf.RoundToInt((max - min) / unit),
                s => Mathf.RoundToInt((get(s) - min) / unit), (s, i) => set(s, Mathf.Clamp(min + i * unit, min, max)), s => get(s).ToString(format));

        public static SettingItem Toggle(SettingCategory category, string label, Func<GameSettings, bool> get, Action<GameSettings, bool> set,
            string off = "关", string on = "开")
            => new SettingItem(Kind.Options, category, label, new[] { off, on }, 0, s => get(s) ? 1 : 0, (s, i) => set(s, i == 1), null);

        public static SettingItem Choice(SettingCategory category, string label, Func<GameSettings, int> get, Action<GameSettings, int> set,
            int[] values, string[] names)
            => new SettingItem(Kind.Options, category, label, names, values.Length - 1, s => Mathf.Max(0, Array.IndexOf(values, get(s))),
                (s, i) => set(s, values[i]), null);
    }
}
