using System;
using System.Collections.Generic;
using Kiva.Core;
using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;
using static Kiva.UI.NightUi;

namespace Kiva.Lobby
{
    public sealed class LobbyMechPage : LobbyCatalogPage
    {
        RectTransform preview, identity, details, overview;
        MechDefinition profile;
        ModuleModelView modelView;
        SettingsScrollRect actionList, voiceList;
        AudioSource voicePreview;
        bool voiceAudition;
        const float LeftWidth = 224, RightWidth = 266, RightTop = 52, RightBottom = 40;
        const float DetailInset = 6, HeaderHeight = 38, DetailTop = 55, DetailWidth = RightWidth - DetailInset * 2;
        const float ListWidth = DetailWidth - 12, RowHeight = 42, RowGap = 7;

        [Serializable]
        sealed class PreviewCatalog { public PreviewEntry[] entries; }

        [Serializable]
        sealed class PreviewEntry { public string group, title, id, path; public bool loop, sword; }

        public static void Open(Transform parent, MechDefinition mech, Texture2D glyphs, Action closed,
            IReadOnlyList<MechDefinition> choices = null, Action<MechDefinition> selectMech = null)
        {
            var page = Create<LobbyMechPage>(parent, mech.Title, glyphs, closed, section: "机型");
            page.Build(mech);
            if (choices != null && selectMech != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    var alternate = choices[i];
                    var label = "切换到" + alternate.Title;
                    var button = ActionButton(page.body, label, i * 138, 49, 132, 26, Ink, () =>
                    {
                        page.StopVoice();
                        page.Back();
                        selectMech(alternate);
                    }, label, ink: Paper);
                    if (!page.current) page.current = button;
                }
            }
            page.Layout();
            Focus(page.current ? page.current : page.back);
            page.PlayVoice(mech.IntroductionVoice, audition: false);
        }

        void Build(MechDefinition mech)
        {
            profile = mech;
            preview = Place(body, "机体展示", 0, 0, 0, 0);
            var shadow = Graphic(preview, "接触阴影", SettingsGraphic.Part.GroundShadow, 0, 0, 0, 0,
                new Color32(22, 23, 24, 65)).rectTransform;
            shadow.pivot = Vector2.one * .5f;
            var model = Place(preview, "模型展示", 0, 0, 0, 0);
            model.anchorMin = Vector2.zero;
            model.anchorMax = Vector2.one;
            model.gameObject.AddComponent<RawImage>().raycastTarget = false;
            modelView = model.gameObject.AddComponent<ModuleModelView>();
            modelView.Show(mech, shadow);

            BuildIdentity(mech);
            BuildDetails(mech);
        }

        // Left and right reference panels use a 1280 x 720 design space.
        enum Mark { Crest, Flame, Rank, Promotion, Strength, Agility, Intellect, Will, Strike, Dive,
            Formation, Spiral, Health, Attack, Defense, Lock }
        static readonly Color Slate = new Color32(64, 64, 63, 225);
        static readonly Color Glass = new Color32(245, 245, 242, 90);
        static readonly Color Muted = new Color32(81, 81, 79, 255);
        static readonly Color DetailRow = new Color32(74, 76, 74, 255);
        static readonly Color DetailTab = new Color32(216, 218, 212, 255);
        static readonly Color DetailActive = new Color32(43, 46, 45, 255);
        readonly Button[] tabs = new Button[3];
        readonly Graphic[] tabMarks = new Graphic[3];
        readonly Text[] tabLabels = new Text[3];
        readonly Graphic[] tabIndicators = new Graphic[3];

        RawImage Icon(Transform parent, Mark mark, float x, float y, float size, Color? tint = null)
        {
            var image = Place(parent, mark.ToString(), x, y, size, size).gameObject.AddComponent<RawImage>();
            int cell = (int)mark;
            image.texture = profile.ProfileMarks;
            image.uvRect = new Rect((cell % 4) * .25f, (3 - cell / 4) * .25f, .25f, .25f);
            image.color = tint ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        static Text Words(Transform parent, string value, float x, float y, float w, float h, int size,
            Color ink, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = Caption(parent, value, x, w, h, size, ink, align);
            t.rectTransform.anchoredPosition = new Vector2(x, -y);
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        static void Shadow(Graphic graphic, float depth)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .25f);
            shadow.effectDistance = new Vector2(0, -depth);
        }

        void BuildIdentity(MechDefinition mech)
        {
            identity = Place(body, "机体资料", 0, 0, LeftWidth, 375);
            Panel(identity, "身份底色", 0, 17, LeftWidth, 46, new Color32(70, 70, 70, 58));
            Icon(identity, Mark.Crest, 3, 0, 55);
            Shadow(Words(identity, mech.Title, 66, -3, 150, 35, 30, Color.white, bold: true), 2);
            Icon(identity, Mark.Flame, 67, 34, 22);
            for (int i = 0; i < mech.Rarity; i++) Icon(identity, Mark.Rank, 98 + i * 21.5f, 33, 22);
            Panel(identity, "身份标线", 0, 62, LeftWidth, 1, new Color(1, 1, 1, .5f));
            Panel(identity, "强调色", 0, 61, 4, 2, Yellow);
            for (int i = 0; i < Mathf.Min(4, mech.Traits.Count); i++)
            {
                float x = (i % 2) * 113, y = 65 + (i / 2) * 16;
                Graphic(identity, mech.Traits[i], SettingsGraphic.Part.DialogSurface, x, y, 111, 15, Glass);
                Words(identity, mech.Traits[i], x, y, 111, 15, 13, Muted, TextAnchor.MiddleCenter);
            }

            var bar = Graphic(identity, "能力值栏", SettingsGraphic.Part.DialogSurface, 0, 105,
                LeftWidth, 21, new Color32(60, 60, 59, 192));
            Shadow(bar, 2);
            Words(identity, "能力值", 5, 105, 80, 21, 15, Color.white);
            Words(identity, "•••", 190, 105, 32, 21, 12, Color.white, TextAnchor.MiddleCenter);
            Attribute(0, Mark.Strength, "力量", mech.Strength);
            Attribute(1, Mark.Agility, "敏捷", mech.Agility);
            Attribute(2, Mark.Intellect, "知识", mech.Intellect);
            Attribute(3, Mark.Will, "意志", mech.Will);
            CombatStat(0, Mark.Health, mech.Health);
            CombatStat(1, Mark.Attack, mech.Attack);
            CombatStat(2, Mark.Defense, mech.Defense);

            Panel(identity, "技能栏", 0, 247, LeftWidth, 10, Glass);
            Words(identity, "技能", 5, 241, 80, 23, 15, Muted, bold: true);
            for (int i = 0; i < Mathf.Min(4, mech.SkillRanks.Count); i++)
            {
                float x = 3 + 56 * i;
                var face = Graphic(identity, "技能徽章", SettingsGraphic.Part.SkillDial, x, 269, 52, 52,
                    i == 3 ? new Color32(236, 78, 42, 255) : new Color32(90, 90, 89, 255));
                Shadow(face, 2);
                Icon(identity, Mark.Strike + i, x + 9, 278, 34);
                Graphic(identity, "技能等级", SettingsGraphic.Part.Pill, x + 9, 317, 35, 12, Slate);
                Words(identity, "RANK " + mech.SkillRanks[i], x + 9, 317, 35, 12, 8, Color.white, TextAnchor.MiddleCenter);
            }
            for (int i = 0; i < Mathf.Min(2, mech.Talents.Count); i++)
            {
                float x = 4 + i * 110;
                var badge = Graphic(identity, "锁定天赋", SettingsGraphic.Part.Pill, x, 346, 104, 22, Slate);
                Shadow(badge, 2);
                Icon(identity, Mark.Lock, x + 6, 351, 12);
                Words(identity, mech.Talents[i], x + 19, 346, 77, 22, 13, Paper, TextAnchor.MiddleCenter);
            }
        }

        void Attribute(int index, Mark icon, string name, int value)
        {
            float x = index * 56;
            if (index > 0) Panel(identity, "栏间隔", x, 154, .8f, 48, new Color(0, 0, 0, .15f));
            if (index == 0 || index == 3)
                Panel(identity, "属性图章", x + 13, 137, 30, 30, index == 0 ? Yellow : Muted);
            Icon(identity, icon, x + 13, 137, 30);
            Words(identity, name, x, 170, 56, 16, 12, Muted, TextAnchor.MiddleCenter);
            Words(identity, value.ToString(), x, 186, 56, 18, 16, Ink, TextAnchor.MiddleCenter, true);
        }

        void CombatStat(int index, Mark icon, int value)
        {
            float x = index * 77;
            if (index > 0) Panel(identity, "数值间隔", x - 5, 217, 1, 13, new Color(0, 0, 0, .22f));
            Icon(identity, icon, x + 4, 214, 18, Muted);
            Words(identity, value.ToString(), x + 22, 213, 48, 20, 15, Muted);
        }

        void BuildDetails(MechDefinition mech)
        {
            details = Place(body, "机型养成资料", 0, 0, RightWidth, 0);

            string[] titles = { "总览", "动作列表", "语音列表" };
            SettingsGraphic.Part[] marks = { SettingsGraphic.Part.Interface, SettingsGraphic.Part.Play, SettingsGraphic.Part.Speaker };
            const float gap = 2;
            float tabWidth = (DetailWidth - gap * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                var button = ActionButton(details, titles[i], DetailInset + i * (tabWidth + gap), 0,
                    tabWidth, HeaderHeight, DetailTab, () => SelectTab(tab), shape: SettingsGraphic.Part.DialogSurface);
                tabs[i] = button;
                tabMarks[i] = Graphic(button.transform, "标签图标", marks[i], 7, 12, 14, 14, Muted);
                tabLabels[i] = Words(button.transform, titles[i], 26, 0, tabWidth - 29, HeaderHeight, 13, Ink, bold: true);
                tabIndicators[i] = Panel(button.transform, "当前标签", 0, HeaderHeight - 2, tabWidth, 2, Yellow);
            }
            Panel(details, "标签分隔线", DetailInset, HeaderHeight + 5, DetailWidth, 2, new Color32(247, 247, 243, 245));

            overview = Place(details, "总览内容", DetailInset, DetailTop, DetailWidth, 0);
            BuildOverview(mech);
            SelectTab(0);
        }

        void BuildOverview(MechDefinition mech)
        {
            var level = Graphic(overview, "等级", SettingsGraphic.Part.DialogSurface, 0, 0, DetailWidth, 91, DetailRow);
            Panel(level.transform, "等级标线", 0, 12, 3, 67, Yellow);
            Words(level.transform, "等级", 14, 10, 120, 20, 13, Paper, bold: true);
            Words(level.transform, "LEVEL/ " + mech.Level, 13, 30, 151, 48, 29, Paper, bold: true);
            Shape(level.transform, "等级图形", SettingShape.Kind.Spark, DetailWidth - 66, 20, 46, 49,
                new Color32(226, 222, 203, 170), new Color32(226, 222, 203, 60));

            var promotion = Graphic(overview, "精英化阶段", SettingsGraphic.Part.DialogSurface, 0, 99, DetailWidth, 56, Paper);
            Words(promotion.transform, "精英化阶段", 12, 0, 112, 56, 14, Ink, bold: true);
            for (int i = 0; i < 4; i++)
            {
                Color fill = i < mech.Promotion ? Yellow : new Color32(211, 207, 194, 255);
                Shape(promotion.transform, "精英化刻度", SettingShape.Kind.Diamond, DetailWidth - 90 + i * 19, 22, 12, 12, fill, fill);
            }

            var potential = Graphic(overview, "潜能展示", SettingsGraphic.Part.DialogSurface, 0, 161, DetailWidth, 46, Paper);
            Words(potential.transform, "潜能", 12, 0, 100, 46, 14, Ink, bold: true);
            Words(potential.transform, $"{mech.Potential} / 5", DetailWidth - 86, 0, 74, 46, 18, Ink, TextAnchor.MiddleRight, true);

            Words(overview, mech.Designation, 1, 221, DetailWidth - 2, 24, 16, Muted, bold: true);
            Words(overview, mech.Role, 1, 247, DetailWidth - 2, 21, 13, Muted);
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

            overview.gameObject.SetActive(index == 0);
            if (index == 1 && !actionList) BuildActionList();
            if (actionList)
            {
                if (index != 1 && actionList.gameObject.activeSelf) modelView.EndActionPreview();
                actionList.gameObject.SetActive(index == 1);
            }
            if (index == 2 && !voiceList) BuildVoiceList();
            if (voiceList)
            {
                if (index != 2 && voiceAudition) StopVoice();
                voiceList.gameObject.SetActive(index == 2);
            }
        }

        SettingsScrollRect MakeDetailList(string name)
        {
            var list = LobbyModulePage.MakeScroller(details);
            list.gameObject.name = name;
            list.viewport.anchorMin = Vector2.zero;
            list.viewport.offsetMin = new Vector2(DetailInset, 0);
            list.viewport.offsetMax = new Vector2(DetailInset + DetailWidth, -DetailTop);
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
                modelView.Play(Resources.Load<AnimationClip>($"{profile.AssetFolder}/{entry.path}"), entry.loop, entry.sword)))
                return;

            if (!modelView.HasCharacterPortrait || profile.Designation != "VERMILION")
            {
                Words(actionList.content, "暂无动作", 0, 0, ListWidth, RowHeight, 13, Muted);
                FinishList(actionList, RowHeight);
                return;
            }

            float y = 0;
            var catalog = Resources.Load<TextAsset>(actionFolder + "Available");
            var availableActions = catalog ? new HashSet<string>(
                catalog.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal) : null;
            foreach (var (group, actions) in ActionGroups)
            {
                y = ListGroup(actionList, group, y);
                foreach (var (name, id) in actions)
                {
                    var key = profile.ActionPrefix + id;
                    var path = actionFolder + key;
                    bool available = modelView.HasCharacterPortrait && (availableActions?.Contains(key)
                        ?? modelView.CanPlay(Resources.Load<AnimationClip>(path)));
                    if (!available && id == "battle_attack_05") continue;
                    ListEntry(actionList, name, y, () => modelView.Play(Resources.Load<AnimationClip>(path)), available);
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
                    PlayVoice(entry.id, audition: true, path: entry.path)))
                return;

            Words(voiceList.content, "暂无语音", 0, 0, ListWidth, RowHeight, 13, Muted);
            FinishList(voiceList, RowHeight);
        }

        bool FillPreviewList(SettingsScrollRect list, string path, Action<PreviewEntry> play)
        {
            var asset = Resources.Load<TextAsset>(path);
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

        void PlayVoice(string id, bool audition, string path = null)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(profile.VoiceFolder) || !AudioManager.Instance) return;
            var resource = string.IsNullOrEmpty(path) ? $"{profile.VoiceFolder}/{id}" : $"{profile.AssetFolder}/{path}";
            var clip = Resources.Load<AudioClip>(resource);
            if (!clip) return;
            StopVoice();
            if (!voicePreview) voicePreview = AudioManager.Instance.CreateCharacterVoice(gameObject);
            voiceAudition = audition;
            voicePreview.clip = clip;
            voicePreview.Play();
        }

        void StopVoice()
        {
            voiceAudition = false;
            if (!voicePreview) return;
            voicePreview.Stop();
            voicePreview.clip = null;
        }

        protected override void OnCoveredChanged(bool covered)
        {
            if (covered) StopVoice();
            modelView.SetCovered(covered);
        }

        static readonly (string group, (string name, string id)[] actions)[] ActionGroups =
        {
            ("干员界面", new[] {
                ("总览入场", "ui_overview_start"), ("总览待机", "ui_overview_loop"),
                ("进入放松", "ui_idle_to_relax"), ("放松待机", "ui_relax_loop"), ("放松互动", "ui_relax_react"),
                ("特殊待机一", "ui_relax_sp_01"), ("特殊待机二", "ui_relax_sp_02"),
                ("切到武器", "ui_overview_to_weapon"), ("武器待机", "ui_overview_weapon_loop"),
                ("武器返回总览", "ui_weapon_to_overview"), ("武器切到装备", "ui_weapon_to_equip_01"),
                ("切到装备", "ui_overview_to_equip"), ("装备待机", "ui_overview_equip_loop"),
                ("装备返回总览", "ui_equip_to_overview"), ("切到技能", "ui_overview_to_skill"),
                ("技能待机", "ui_overview_skill_loop"), ("技能返回总览", "ui_skill_to_overview"),
                ("切到能力扩延", "ui_overview_to_ungrade"), ("能力扩延待机", "ui_overview_ungrade_loop"),
                ("能力扩延返回", "ui_ungrade_to_overview")
            }),
            ("待机与对话", new[] {
                ("对话待机", "dialog_state_idle_loop"), ("点头", "dialog_virtual_single_idle_nod"),
                ("戴上耳机", "dialog_virtual_state_earphone_start"), ("戴耳机待机", "dialog_virtual_state_earphone_loop"),
                ("摘下耳机", "dialog_virtual_state_earphone_end")
            }),
            ("战斗", new[] {
                ("普攻一段", "battle_attack_01"), ("普攻二段", "battle_attack_02"),
                ("普攻三段", "battle_attack_03"), ("普攻四段", "battle_attack_04"), ("普攻五段", "battle_attack_05"),
                ("重击", "battle_power_attack"), ("冲刺攻击", "battle_dash_attack"),
                ("空中攻击起手", "battle_air_atk_start"), ("空中攻击循环", "battle_air_atk_loop"),
                ("空中攻击收招", "battle_air_atk_end"), ("战技", "battle_normal_skill"),
                ("连携技", "battle_combo_skill"), ("终结技", "battle_skill_ult"), ("倒地", "battle_dead"),
                ("终结技镜头", "battle_skill_ult_cam")
            }),
            ("交互", new[] {
                ("坐下", "interact_sit_start"), ("坐姿待机", "interact_sit_loop"),
                ("起身", "interact_sit_end"), ("特殊坐姿", "interact_sit_sp"),
                ("坐姿打牌", "interact_sit_playcard_loop"), ("拍照", "interact_camera_01"),
                ("收礼", "interact_receive_gift"), ("炸弹交互收尾", "interact_bomb_end")
            }),
            ("其他", new[] { ("特殊变换", "uncommon_trs") })
        };

        protected override void Arrange(float width, float height)
        {
            float scale = Mathf.Min(lastSize.x / 1280, lastSize.y / 720);
            float inset = (lastSize.x - width) * .5f;
            float rightX = lastSize.x - inset - RightWidth * scale;
            float top = lastSize.y * .5f - 201 * scale;
            identity.localScale = details.localScale = new Vector3(scale, scale, 1);
            identity.anchoredPosition = new Vector2(28 * scale - inset, -top - 14 * scale);
            details.anchoredPosition = new Vector2(rightX, -RightTop * scale);
            details.sizeDelta = new Vector2(RightWidth, Mathf.Max(0, lastSize.y / Mathf.Max(scale, .001f) - RightTop - RightBottom));
            float cx = lastSize.x * .5f - inset;
            float centerWidth = lastSize.x - (LeftWidth + RightWidth + 72) * scale;
            if (modelView.HasCharacterPortrait)
            {
                float portraitWidth = Mathf.Min(lastSize.y, centerWidth);
                preview.anchoredPosition = new Vector2(cx - 12 * scale - portraitWidth * .5f, 0);
                preview.sizeDelta = new Vector2(portraitWidth, lastSize.y);
                return;
            }
            float edge = Mathf.Min(height - 33, centerWidth);
            float previewY = Top + (height - edge - 33) * .5f;
            preview.anchoredPosition = new Vector2(cx - edge / 2, -previewY);
            preview.sizeDelta = Vector2.one * edge;
        }
    }
}
