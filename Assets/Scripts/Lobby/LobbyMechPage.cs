using System;
using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;
using static Kiva.UI.NightUi;

namespace Kiva.Lobby
{
    public sealed class LobbyMechPage : LobbyCatalogPage
    {
        RectTransform preview, identity, promotion, ribbon, rotateHint;
        MechDefinition profile;
        const float LeftWidth = 224, RightWidth = 266;

        public static void Open(Transform parent, MechDefinition mech, Texture2D glyphs, Action closed)
        {
            var page = Create<LobbyMechPage>(parent, mech.Title, glyphs, closed, section: "机型");
            page.Build(mech);
            page.Layout();
            Focus(page.current ? page.current : page.back);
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
            model.gameObject.AddComponent<RawImage>();
            model.gameObject.AddComponent<ModuleModelView>().Show(mech, shadow);
            rotateHint = Label(body, "按住鼠标左键拖动旋转", 0, 0, 200, 25, 14,
                Secondary, Body, TextAnchor.MiddleCenter).rectTransform;

            BuildIdentity(mech);
            BuildPromotion(mech);
        }

        // Left and right reference panels use a 1280 x 720 design space.
        enum Mark { Crest, Flame, Rank, Promotion, Strength, Agility, Intellect, Will, Strike, Dive,
            Formation, Spiral, Health, Attack, Defense, Lock }
        static readonly Color Slate = new Color32(64, 64, 63, 225);
        static readonly Color Glass = new Color32(245, 245, 242, 90);
        static readonly Color Muted = new Color32(81, 81, 79, 255);
        readonly Button[] tabs = new Button[4];
        readonly Graphic[] tabMarks = new Graphic[4];
        Text detailHeading, detailBody;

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

        void BuildPromotion(MechDefinition mech)
        {
            ribbon = Graphic(body, "黄色斜带", SettingsGraphic.Part.ProfileRibbon, 0, 0, 0, 0, Yellow).rectTransform;
            ribbon.SetAsFirstSibling();
            promotion = Place(body, "机型养成资料", 0, 0, RightWidth, 386);
            VerticalName(mech.Designation);
            Graphic(promotion, "等级网点", SettingsGraphic.Part.ProfileGrid, 3, 0, 78, 53, new Color(0, 0, 0, .11f));
            Words(promotion, mech.Level.ToString(), 1, -4, 96, 63, 63, Slate, bold: true);
            Words(promotion, "精英化", 103, 31, 55, 17, 14, Muted, bold: true);

            var tile = Graphic(promotion, "等级", SettingsGraphic.Part.DialogSurface, 0, 56, 95, 54, Slate);
            Shadow(tile, 2);
            Graphic(promotion, "精英化阶段", SettingsGraphic.Part.DialogSurface, 97, 56, 119, 54,
                new Color32(82, 67, 8, 206));
            Words(promotion, "LEVEL/ " + mech.Level, 10, 58, 85, 17, 13, Color.white, bold: true);
            for (int i = 0; i < 4; i++)
                Shape(promotion, "精英化刻度", SettingShape.Kind.Diamond, 104 + i * 12, 64, 9, 9,
                    i < mech.Promotion ? Paper : Ink, i < mech.Promotion ? Paper : Ink);
            Words(promotion, "等级提升", 6, 86, 72, 21, 13, Paper);
            Words(promotion, "+", 74, 84, 18, 24, 20, Color.white);
            Words(promotion, "能力扩延", 103, 86, 84, 21, 13, Paper);
            Words(promotion, "+", 196, 84, 18, 24, 20, Color.white);
            Icon(promotion, Mark.Promotion, 134, -4, 88);

            // This space normally contains equipment. Only the chassis potential is shown here.
            Shape(promotion, "潜能标识", SettingShape.Kind.Spark, 130, 305, 77, 71,
                new Color(1, 1, 1, .58f), new Color(1, 1, 1, .16f));
            Words(promotion, mech.Potential.ToString(), 109, 312, 47, 51, 43, Ink);
            Words(promotion, "/ 5", 125, 348, 40, 21, 16, Ink);
            detailHeading = Words(promotion, "", 110, 134, 100, 23, 16, Ink, bold: true);
            detailBody = Label(promotion, "", 110, 163, 103, 119, 13, Ink, Body, TextAnchor.UpperLeft);
            string[] titles = { "总览", "能力值", "技能", "潜能" };
            Mark[] marks = { Mark.Crest, Mark.Strength, Mark.Formation, Mark.Promotion };
            for (int i = 0; i < titles.Length; i++)
            {
                int tab = i;
                float y = 29 + i * 91;
                tabs[i] = ActionButton(promotion, titles[i], 220, y, 54, 85, Slate, () => SelectTab(tab),
                    shape: SettingsGraphic.Part.DialogSurface);
                tabMarks[i] = Icon(tabs[i].transform, marks[i], 6, 60, 18);
                Panel(tabs[i].transform, "刻线", 6, 7, 17, 1.5f, new Color(.55f, .55f, .54f, .42f));
            }
            SelectTab(0);
        }

        void VerticalName(string value)
        {
            var text = Words(promotion, value, 0, 0, 271, 55, 54, Color.white, TextAnchor.MiddleCenter, true);
            text.rectTransform.pivot = Vector2.one * .5f;
            text.rectTransform.anchoredPosition = new Vector2(48, -249);
            text.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            float factor = 271 / Mathf.Max(1, text.preferredWidth);
            text.rectTransform.localScale = new Vector3(factor, 1.15f, 1);
            var maker = Words(promotion, "K   I   V   A", 0, 0, 110, 14, 11, Color.white, TextAnchor.MiddleCenter, true);
            maker.rectTransform.pivot = Vector2.one * .5f;
            maker.rectTransform.anchoredPosition = new Vector2(81, -246);
            maker.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            var role = Words(promotion, profile.Role, 0, 0, 90, 15, 14, Yellow, TextAnchor.MiddleCenter, true);
            role.rectTransform.pivot = Vector2.one * .5f;
            role.rectTransform.anchoredPosition = new Vector2(10, -353);
            role.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
        }

        void SelectTab(int index)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = index == i;
                ButtonColors(tabs[i], tabs[i].targetGraphic, selected ? Color.white : Slate);
                tabMarks[i].color = selected ? Ink : new Color32(204, 204, 199, 255);
            }
            detailHeading.text = index == 0 ? "" : tabs[index].name;
            switch (index)
            {
                case 1:
                    detailBody.text = $"力量　{profile.Strength}\n敏捷　{profile.Agility}\n知识　{profile.Intellect}\n意志　{profile.Will}";
                    break;
                case 2:
                    var ranks = new string[profile.SkillRanks.Count];
                    for (int i = 0; i < ranks.Length; i++) ranks[i] = $"技能 {i + 1}   RANK {profile.SkillRanks[i]}";
                    detailBody.text = string.Join("\n", ranks);
                    break;
                case 3:
                    detailBody.text = $"{profile.Potential} / 5";
                    break;
                default:
                    detailBody.text = "";
                    break;
            }
        }

        protected override void Arrange(float width, float height)
        {
            float scale = Mathf.Min(lastSize.x / 1280, lastSize.y / 720);
            float inset = (lastSize.x - width) * .5f;
            float rightX = lastSize.x - inset - RightWidth * scale;
            float top = lastSize.y * .5f - 201 * scale;
            identity.localScale = promotion.localScale = new Vector3(scale, scale, 1);
            identity.anchoredPosition = new Vector2(28 * scale - inset, -top - 14 * scale);
            promotion.anchoredPosition = new Vector2(rightX, -top);
            ribbon.anchoredPosition = new Vector2(rightX, 0);
            ribbon.sizeDelta = new Vector2(RightWidth * scale, top + 385 * scale);
            float edge = Mathf.Min(height - 33, lastSize.x - (LeftWidth + RightWidth + 72) * scale);
            float cx = lastSize.x * .5f - inset;
            float previewY = Top + (height - edge - 33) * .5f;
            preview.anchoredPosition = new Vector2(cx - edge / 2, -previewY);
            preview.sizeDelta = Vector2.one * edge;
            rotateHint.anchoredPosition = new Vector2(cx - rotateHint.rect.width / 2, -previewY - edge - 4);
        }
    }
}
