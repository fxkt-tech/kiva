using System;
using System.Collections.Generic;
using Kiva.Core;
using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;
using static Kiva.UI.NightUi;

namespace Kiva.Lobby
{
    public sealed class LobbyMechArchivePage : LobbyCatalogPage
    {
        const float DetailWidth = 492, HeaderHeight = 38;
        const float DetailTop = 55, ListWidth = DetailWidth - 12, RowHeight = 42, RowGap = 7;
        RectTransform preview, details;
        SettingsScrollRect actionList, voiceList;
        MechDefinition profile;
        ModuleModelView modelView;
        LobbyMechPage owner;
        [Serializable]
        sealed class PreviewCatalog { public PreviewEntry[] entries; }

        [Serializable]
        sealed class PreviewEntry { public string group, title, id, path; public bool loop, sword; }

        static readonly Color Muted = new Color32(81, 81, 79, 255);
        static readonly Color DetailRow = new Color32(74, 76, 74, 255);
        static readonly Color DetailTab = new Color32(216, 218, 212, 255);
        static readonly Color DetailActive = new Color32(43, 46, 45, 255);
        readonly Button[] tabs = new Button[2];
        readonly Graphic[] tabMarks = new Graphic[2];
        readonly Text[] tabLabels = new Text[2];
        readonly Graphic[] tabIndicators = new Graphic[2];

        internal static void Open(LobbyMechPage owner, MechDefinition mech, RectTransform preview,
            ModuleModelView modelView, Texture2D glyphs, Action closed)
        {
            var page = Create<LobbyMechArchivePage>(owner.transform.parent, "档案", glyphs, closed, owner);
            page.owner = owner;
            page.profile = mech;
            page.preview = preview;
            page.modelView = modelView;
            preview.SetParent(page.body, false);
            preview.SetAsFirstSibling();
            modelView.SetArchiveFraming(true);
            modelView.SetCovered(false);
            page.BuildTabs();
            page.Layout();
            Focus(page.current);
        }

        void BuildTabs()
        {
            details = Place(body, "档案列表", 0, 0, DetailWidth, 0);

            string[] titles = { "动作列表", "语音列表" };
            SettingsGraphic.Part[] marks = { SettingsGraphic.Part.Play, SettingsGraphic.Part.Speaker };
            const float gap = 2;
            float tabWidth = (DetailWidth - gap * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                var button = ActionButton(details, titles[i], i * (tabWidth + gap), 0,
                    tabWidth, HeaderHeight, DetailTab, () => SelectTab(tab), shape: SettingsGraphic.Part.DialogSurface);
                tabs[i] = button;
                tabMarks[i] = Graphic(button.transform, "标签图标", marks[i], 7, 12, 14, 14, Muted);
                tabLabels[i] = Words(button.transform, titles[i], 26, 0, tabWidth - 29, HeaderHeight, 13, Ink, bold: true);
                tabIndicators[i] = Panel(button.transform, "当前标签", 0, HeaderHeight - 2, tabWidth, 2, Yellow);
            }
            Panel(details, "标签分隔线", 0, HeaderHeight + 5, DetailWidth, 2, new Color32(247, 247, 243, 245));

            SelectTab(0);
        }

        void SelectTab(int index)
        {
            current = tabs[index];
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = index == i;
                ButtonColors(tabs[i], tabs[i].targetGraphic, selected ? DetailActive : DetailTab);
                tabMarks[i].color = selected ? Yellow : Muted;
                tabLabels[i].color = selected ? Paper : Ink;
                tabIndicators[i].enabled = selected;
            }

            if (index == 0 && !actionList) BuildActionList();
            if (actionList)
            {
                if (index != 0 && actionList.gameObject.activeSelf) modelView.EndActionPreview();
                actionList.gameObject.SetActive(index == 0);
            }
            if (index == 1 && !voiceList) BuildVoiceList();
            if (voiceList)
            {
                if (index != 1 && voiceList.gameObject.activeSelf) owner.StopVoice();
                voiceList.gameObject.SetActive(index == 1);
            }
        }

        SettingsScrollRect MakeDetailList(string name)
        {
            var list = LobbyModulePage.MakeScroller(details);
            list.gameObject.name = name;
            list.viewport.anchorMin = Vector2.zero;
            list.viewport.offsetMin = Vector2.zero;
            list.viewport.offsetMax = new Vector2(DetailWidth, -DetailTop);
            list.scrollSensitivity = (RowHeight + RowGap) * 2;
            return list;
        }

        void FinishList(SettingsScrollRect list, float height)
        {
            list.content.sizeDelta = new Vector2(ListWidth, height);
            var rail = Panel(list.viewport, "滚动轨道", DetailWidth - 6, 0, 5, 0, new Color32(47, 49, 48, 52));
            rail.rectTransform.anchorMin = Vector2.zero;
            rail.rectTransform.offsetMin = new Vector2(DetailWidth - 6, 1);
            rail.rectTransform.offsetMax = new Vector2(DetailWidth - 1, -1);
            rail.raycastTarget = true;
            var handle = Panel(rail.transform, "滚动位置", 0, 0, 0, 0, Paper);
            // The sliding area leaves a visible handle at the extremes even for very long lists.
            var travel = Place(rail.transform, "滑动区域", 0, 0, 5, 0);
            travel.anchorMin = Vector2.zero;
            travel.offsetMin = new Vector2(0, 8);
            travel.offsetMax = new Vector2(5, -8);
            handle.rectTransform.SetParent(travel, false);
            handle.rectTransform.sizeDelta = new Vector2(0, 16);
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            list.verticalScrollbar = bar;
            list.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        static float ListGroup(SettingsScrollRect list, string title, float y)
        {
            Panel(list.content, "分组标线", 0, y + 5, 3, 11, new Color32(137, 110, 12, 255));
            Words(list.content, title, 10, y, ListWidth - 10, 21, 12, Ink, bold: true);
            return y + 23;
        }

        static void ListEntry(SettingsScrollRect list, string title, float y, Action play, bool available = true)
        {
            var button = ActionButton(list.content, title, 0, y, ListWidth, RowHeight, DetailRow, play,
                shape: SettingsGraphic.Part.DialogSurface);
            var cell = Graphic(button.transform, "播放区", SettingsGraphic.Part.DialogEdge, 0, 0, 40, RowHeight, DetailActive);
            if (available)
                Graphic(cell.transform, "播放", SettingsGraphic.Part.Play, 12, 13, 16, 16, Paper);
            else
                Panel(cell.transform, "缺片标记", 15, 20, 10, 2, new Color32(190, 187, 177, 255));
            Words(button.transform, available ? title : title + " · 缺片", 50, 0, ListWidth - 60, RowHeight, 15,
                available ? Paper : new Color32(190, 187, 177, 255));
            button.interactable = available;
            button.gameObject.AddComponent<ScrollFocus>().scroll = list;
        }

        void BuildActionList()
        {
            actionList = MakeDetailList("动作列表内容");
            var actionFolder = profile.AssetFolder + "/Actions/";
            if (modelView.HasCharacterPortrait && FillPreviewList(actionList, actionFolder + "Catalog", entry =>
                _ = modelView.PlayAsync($"{profile.AssetFolder}/{entry.path}", entry.loop, entry.sword)))
                return;

            if (!modelView.HasCharacterPortrait || profile.AssetFolder != MechDefinition.DefaultFolder)
            {
                Words(actionList.content, "暂无动作", 0, 0, ListWidth, RowHeight, 13, Muted);
                FinishList(actionList, RowHeight);
                return;
            }

            float y = 0;
            var catalog = modelView.Assets.Get<TextAsset>(actionFolder + "Available");
            var availableActions = catalog ? new HashSet<string>(
                catalog.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal) : null;
            foreach (var (group, actions) in ActionGroups)
            {
                y = ListGroup(actionList, group, y);
                foreach (var (name, id, traits) in actions)
                {
                    var key = profile.ActionPrefix + id;
                    var path = actionFolder + key;
                    bool available = modelView.HasCharacterPortrait && (availableActions?.Contains(key)
                        ?? GameAssets.Has(path));
                    if (!available && (traits & ClipTraits.Optional) != 0) continue;
                    bool loop = id.EndsWith("_loop", StringComparison.Ordinal);
                    bool sword = (traits & ClipTraits.Sword) != 0;
                    ListEntry(actionList, name, y, () => _ = modelView.PlayAsync(path, loop, sword), available);
                    y += RowHeight + RowGap;
                }
                y += RowGap;
            }
            FinishList(actionList, y - 2 * RowGap);
        }

        void BuildVoiceList()
        {
            voiceList = MakeDetailList("语音列表内容");
            if (AudioManager.Instance && !string.IsNullOrEmpty(profile.VoiceFolder) &&
                FillPreviewList(voiceList, profile.VoiceFolder + "/Catalog", entry =>
                    owner.PlayVoice(entry.id, entry.path)))
                return;

            Words(voiceList.content, "暂无语音", 0, 0, ListWidth, RowHeight, 13, Muted);
            FinishList(voiceList, RowHeight);
        }

        bool FillPreviewList(SettingsScrollRect list, string path, Action<PreviewEntry> play)
        {
            var asset = modelView.Assets.Get<TextAsset>(path);
            var entries = asset ? JsonUtility.FromJson<PreviewCatalog>(asset.text)?.entries : null;
            if (entries == null || entries.Length == 0) return false;
            float y = 0;
            string group = null;
            foreach (var entry in entries)
            {
                if (entry.group != group)
                {
                    if (group != null) y += RowGap;
                    group = entry.group;
                    y = ListGroup(list, group, y);
                }
                ListEntry(list, entry.title, y, () => play(entry));
                y += RowHeight + RowGap;
            }
            FinishList(list, y - RowGap);
            return true;
        }

        [Flags]
        enum ClipTraits
        {
            None = 0,
            // Played with the weapon in hand.
            Sword = 1,
            // Left out of the list when the character has no such clip.
            Optional = 2
        }

        const ClipTraits N = ClipTraits.None, S = ClipTraits.Sword;

        static readonly (string group, (string name, string id, ClipTraits traits)[] actions)[] ActionGroups =
        {
            ("干员界面", new[] {
                ("总览入场", "ui_overview_start", N), ("总览待机", "ui_overview_loop", N),
                ("进入放松", "ui_idle_to_relax", N), ("放松待机", "ui_relax_loop", N), ("放松互动", "ui_relax_react", N),
                ("特殊待机一", "ui_relax_sp_01", N), ("特殊待机二", "ui_relax_sp_02", N),
                ("切到武器", "ui_overview_to_weapon", S), ("武器待机", "ui_overview_weapon_loop", S),
                ("武器返回总览", "ui_weapon_to_overview", S), ("武器切到装备", "ui_weapon_to_equip_01", S),
                ("切到装备", "ui_overview_to_equip", N), ("装备待机", "ui_overview_equip_loop", N),
                ("装备返回总览", "ui_equip_to_overview", N), ("切到技能", "ui_overview_to_skill", N),
                ("技能待机", "ui_overview_skill_loop", N), ("技能返回总览", "ui_skill_to_overview", N),
                ("切到能力扩延", "ui_overview_to_ungrade", N), ("能力扩延待机", "ui_overview_ungrade_loop", N),
                ("能力扩延返回", "ui_ungrade_to_overview", N)
            }),
            ("待机与对话", new[] {
                ("对话待机", "dialog_state_idle_loop", N), ("点头", "dialog_virtual_single_idle_nod", N),
                ("戴上耳机", "dialog_virtual_state_earphone_start", N), ("戴耳机待机", "dialog_virtual_state_earphone_loop", N),
                ("摘下耳机", "dialog_virtual_state_earphone_end", N)
            }),
            ("战斗", new[] {
                ("普攻一段", "battle_attack_01", S), ("普攻二段", "battle_attack_02", S),
                ("普攻三段", "battle_attack_03", S), ("普攻四段", "battle_attack_04", S),
                ("普攻五段", "battle_attack_05", S | ClipTraits.Optional),
                ("重击", "battle_power_attack", S), ("冲刺攻击", "battle_dash_attack", S),
                ("空中攻击起手", "battle_air_atk_start", S), ("空中攻击循环", "battle_air_atk_loop", S),
                ("空中攻击收招", "battle_air_atk_end", S), ("战技", "battle_normal_skill", S),
                ("连携技", "battle_combo_skill", S), ("终结技", "battle_skill_ult", S), ("倒地", "battle_dead", N),
                ("终结技镜头", "battle_skill_ult_cam", N)
            }),
            ("交互", new[] {
                ("坐下", "interact_sit_start", N), ("坐姿待机", "interact_sit_loop", N),
                ("起身", "interact_sit_end", N), ("特殊坐姿", "interact_sit_sp", N),
                ("坐姿打牌", "interact_sit_playcard_loop", N), ("拍照", "interact_camera_01", N),
                ("收礼", "interact_receive_gift", N), ("炸弹交互收尾", "interact_bomb_end", N)
            }),
            ("其他", new[] { ("特殊变换", "uncommon_trs", N) })
        };

        protected override void Arrange(float width, float height)
        {
            float scale = Mathf.Min(lastSize.x / 1280, lastSize.y / 720);
            float inset = (lastSize.x - width) * .5f;
            float right = lastSize.x - 42 * scale - inset;
            details.localScale = new Vector3(scale, scale, 1);
            details.anchoredPosition = new Vector2(right - DetailWidth * scale, -78 * scale);
            details.sizeDelta = new Vector2(DetailWidth, lastSize.y / scale - 110);
            preview.anchoredPosition = new Vector2(18 * scale - inset, -54 * scale);
            preview.sizeDelta = new Vector2(lastSize.x - (DetailWidth + 92) * scale, lastSize.y - 78 * scale);
        }
    }
}
