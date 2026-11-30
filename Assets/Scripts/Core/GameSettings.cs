using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Kiva.Portals;

namespace Kiva.Core
{
    // The lobby and gameplay apply the same saved settings.
    [Serializable]
    public sealed class GameSettings
    {
        public float sensitivity = 1;
        public bool invertY;
        public int fieldOfView = 70, portalDepth = -1, frameCap;
        public bool vSync = true;
        public int shadowResolution = 2048;
        public bool customDisplay, windowed;
        public int width, height;
        public bool crosshair = true, hints = true;
        public bool flightCamera = true;
        public float masterVolume = 85, musicVolume = 65, uiVolume = 75, sfxVolume = 85, voiceVolume = 85;
        public string lobbyTrack;
        public bool sunderedPrinceEquipped;
        public string activeMech;
        public string[] equippedSwords = Array.Empty<string>();

        internal bool IsSwordEquipped(string id) => id == "SunderedPrince"
            ? sunderedPrinceEquipped : Array.IndexOf(equippedSwords ?? Array.Empty<string>(), id) >= 0;

        internal void ToggleSword(string id)
        {
            if (id == "SunderedPrince") sunderedPrinceEquipped = !sunderedPrinceEquipped;
            else
            {
                var swords = new List<string>(equippedSwords ?? Array.Empty<string>());
                if (!swords.Remove(id)) swords.Add(id);
                equippedSwords = swords.ToArray();
            }
            Save();
        }

        static readonly Vector2Int DefaultResolutionLimit = new Vector2Int(2560, 1440);
        internal static readonly (string name, Vector2Int size)[] ResolutionPresets = {
            ("1080P", new Vector2Int(1920, 1080)),
            ("2K", DefaultResolutionLimit),
            ("4K", new Vector2Int(3840, 2160))
        };
        FullScreenMode launchMode;
        int displayRequest;
        static GameSettings current, defaults;
        // Raised by Apply so systems such as audio pick up new values without GameSettings knowing them.
        public static event Action<GameSettings> Applied;
        public static GameSettings Current => current ??= Load();
        public static GameSettings Defaults => defaults ??= new GameSettings().Normalised();
        static string SavePath => Path.Combine(Application.persistentDataPath, "settings.json");

        GameSettings Normalised()
        {
            launchMode = Screen.fullScreenMode;
            if (portalDepth < 0)
                portalDepth = Resources.Load<PortalRenderSettings>("Portals/Rendering").MaxDepth;
            sensitivity = Mathf.Clamp(sensitivity, .2f, 3);
            fieldOfView = Mathf.Clamp(fieldOfView, 60, 100);
            portalDepth = Mathf.Clamp(portalDepth, 0, 4);
            return this;
        }

        static GameSettings Load()
        {
            var loaded = new GameSettings();
            try
            {
                var file = SavePath;
                if (!File.Exists(file) && Application.productName == "Kiva")
                    file = Path.Combine(Path.GetDirectoryName(Application.persistentDataPath), "百鸟卷", "settings.json");
                if (File.Exists(file))
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(file), loaded);
            }
            catch (Exception e)
            {
                Debug.LogWarning("设置读取失败，使用默认值：" + e.Message);
                loaded = new GameSettings();
            }
            return loaded.Normalised();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(SavePath, JsonUtility.ToJson(this, true));
            }
            catch (Exception e) { Debug.LogWarning("设置保存失败：" + e.Message); }
        }

        public void Apply()
        {
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Application.targetFrameRate = frameCap > 0 ? frameCap : -1;
            Applied?.Invoke(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = defaults = null;
            Applied = null;
        }

        static Vector2Int DefaultResolution(int desktopWidth, int desktopHeight)
        {
            var limit = DefaultResolutionLimit;
            float scale = Mathf.Min(1f, Mathf.Min((float)limit.x / desktopWidth, (float)limit.y / desktopHeight));
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(desktopWidth * scale)),
                Mathf.Max(1, Mathf.RoundToInt(desktopHeight * scale)));
        }

        public Vector2Int Resolution
        {
            get
            {
                if (width > 0 && height > 0)
                    return new Vector2Int(width, height);
                var display = Screen.mainWindowDisplayInfo;
                if (display.width > 0 && display.height > 0)
                    return DefaultResolution(display.width, display.height);
                return DefaultResolution(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            }
        }

        public async void ApplyDisplay()
        {
            var size = Resolution;
            var mode = customDisplay ? (windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow) : launchMode;
            int request = ++displayRequest;
            Screen.SetResolution(size.x, size.y, mode);
            // Windows can send a desktop-sized resize after applying the request,
            // especially on startup or when changing window modes.
            for (int i = 0; i < 3; i++)
                await Awaitable.NextFrameAsync();
            if (request != displayRequest)
                return;
            if (Screen.width != size.x || Screen.height != size.y || Screen.fullScreenMode != mode)
                Screen.SetResolution(size.x, size.y, mode);
        }

        public void SetResolution(Vector2Int size)
        {
            width = size.x;
            height = size.y;
        }

        internal List<Vector2Int> DisplaySizes()
        {
            var available = new HashSet<Vector2Int> { Resolution };
            foreach (var preset in ResolutionPresets)
                available.Add(preset.size);
            foreach (var r in Screen.resolutions)
                available.Add(new Vector2Int(r.width, r.height));
            var sizes = new List<Vector2Int>(available);
            sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return sizes;
        }

        void StepResolution(int direction)
        {
            var sizes = DisplaySizes();
            SetResolution(sizes[(sizes.IndexOf(Resolution) + direction + sizes.Count) % sizes.Count]);
        }

        public static readonly SettingItem[] Items = {
            SettingItem.Slider("音频", "总音量", s => s.masterVolume, (s, v) => s.masterVolume = v, 0, 100, 1, "0"),
            SettingItem.Slider("音频", "背景音乐", s => s.musicVolume, (s, v) => s.musicVolume = v, 0, 100, 1, "0"),
            SettingItem.Slider("音频", "界面音效", s => s.uiVolume, (s, v) => s.uiVolume = v, 0, 100, 1, "0"),
            SettingItem.Slider("音频", "动作音效", s => s.sfxVolume, (s, v) => s.sfxVolume = v, 0, 100, 1, "0"),
            SettingItem.Slider("音频", "角色语音", s => s.voiceVolume, (s, v) => s.voiceVolume = v, 0, 100, 1, "0"),
            SettingItem.Slider("操作", "鼠标灵敏度", s => s.sensitivity, (s, v) => s.sensitivity = v, .2f, 3, .1f, "0.0")
                .Help("转动视角的快慢。1.0 是默认手感，数值越大转得越快。"),
            SettingItem.Toggle("操作", "反转 Y 轴", s => s.invertY, (s, v) => s.invertY = v)
                .Help("开启后，鼠标向前推视角向下，向后拉视角向上。"),
            new SettingItem(SettingItem.Kind.Options, "画面", "显示模式", new[] { "窗口", "全屏" }, 0,
                s => (s.customDisplay ? !s.windowed : Screen.fullScreen) ? 1 : 0,
                (s, i) =>
                {
                    s.windowed = i == 0;
                    s.customDisplay = true;
                }, null)
                .Display(s => s.customDisplay, s => s.customDisplay = false)
                .Help("在窗口与无边框全屏之间切换。").InSection("显示"),
            new SettingItem(SettingItem.Kind.Resolution, "画面", "画面尺寸", null, 0, null, (s, d) => s.StepResolution(d),
                s =>
                {
                    var size = s.Resolution;
                    return size.x + " × " + size.y;
                })
                .Display(s => s.width > 0 && s.height > 0, s => s.width = s.height = 0)
                .Help("从常用尺寸和显示器支持的分辨率中选择。").InSection("显示"),
            SettingItem.Toggle("画面", "垂直同步", s => s.vSync, (s, v) => s.vSync = v)
                .Help("让帧率跟随显示器刷新率，消除画面撕裂，可能略增操作延迟。").InSection("性能"),
            SettingItem.Choice("画面", "帧率上限", s => s.frameCap, (s, v) => s.frameCap = v,
                new[] { 0, 30, 60, 120, 144, 240 }, new[] { "不限", "30", "60", "120", "144", "240" })
                .Help("限制最高帧率，降低发热和风扇噪音。").InSection("性能"),
            SettingItem.Choice("画面", "阴影精度", s => s.shadowResolution, (s, v) => s.shadowResolution = v,
                new[] { 1024, 2048, 4096 }, new[] { "低", "中", "高" })
                .Help("关卡主光投影的清晰度。进入关卡时生效。").InSection("性能"),
            SettingItem.Slider("画面", "门中门层数", s => s.portalDepth, (s, v) => s.portalDepth = Mathf.RoundToInt(v), 0, 4, 1, "0")
                .Help("从一扇门里最多能连续看穿几层门。0 时门内只显示纸面，层数越高越耗性能。").InSection("性能"),
            SettingItem.Slider("画面", "视野角", s => s.fieldOfView, (s, v) => s.fieldOfView = Mathf.RoundToInt(v), 60, 100, 5, "0")
                .Help("视野的宽窄。数值大看得更广，但画面边缘会拉伸。").InSection("镜头"),
            SettingItem.Toggle("画面", "飞行镜头动效", s => s.flightCamera, (s, v) => s.flightCamera = v)
                .Help("超过 6 米/秒后，视野逐渐拉宽，画面边缘出现拖影和速度线。制动和碰撞会带来镜头回弹。").InSection("镜头"),
            SettingItem.Toggle("界面", "准星", s => s.crosshair, (s, v) => s.crosshair = v)
                .Help("屏幕中央的瞄准标记，同时显示两扇门是否已放置。"),
            SettingItem.Toggle("界面", "操作提示", s => s.hints, (s, v) => s.hints = v)
                .Help("显示关卡提示和装置无法安装的原因。"),
        };
    }
}
