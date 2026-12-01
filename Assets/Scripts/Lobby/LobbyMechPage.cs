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
        const float LeftWidth = 224, RightWidth = 266;
        const float CardWidth = 108, CardHeight = 144, CardGap = 10;
        readonly Dictionary<MechDefinition, Button> cards = new Dictionary<MechDefinition, Button>();
        SettingsScrollRect roster;
        RectTransform preview, identity;
        Button archive;
        MechDefinition profile;
        ModuleModelView modelView;
        AudioSource voicePreview;
        Action<MechDefinition> selectMech;

        public static void Open(Transform parent, MechDefinition mech, Texture2D glyphs, Action closed,
            IReadOnlyList<MechDefinition> choices = null, Action<MechDefinition> selectMech = null)
        {
            var page = Create<LobbyMechPage>(parent, mech.Title, glyphs, closed, section: "机型");
            page.selectMech = selectMech;
            page.BuildRoster(choices ?? new[] { mech });
            if (!page.cards.ContainsKey(mech)) page.AddCard(mech);
            page.archive = ActionButton(page.body, "档案", 0, 0, 138, 40, Ink, page.OpenArchive, "档案", ink: Paper);
            page.SelectProfile(mech);
        }

        void BuildRoster(IReadOnlyList<MechDefinition> choices)
        {
            roster = LobbyModulePage.MakeScroller(body);
            roster.name = "角色列表";
            roster.scrollSensitivity = CardHeight;
            foreach (var choice in choices)
                if (choice && !cards.ContainsKey(choice)) AddCard(choice);
        }

        void AddCard(MechDefinition mech)
        {
            float y = cards.Count * (CardHeight + CardGap);
            var card = ActionButton(roster.content, mech.Title, 0, y, CardWidth, CardHeight, Ink, () => SelectProfile(mech));
            cards.Add(mech, card);
            var texture = mech.Portrait;
            if (texture)
            {
                Panel(card.transform, "肖像底色", 3, 3, CardWidth - 6, CardHeight - 6, new Color32(80, 82, 81, 255));
                var image = Place(card.transform, "角色缩略图", 3, 3, CardWidth - 6, CardHeight - 6).gameObject.AddComponent<RawImage>();
                float aspect = image.rectTransform.rect.width / image.rectTransform.rect.height;
                float ratio = aspect * texture.height / texture.width;
                float w = Mathf.Min(1, ratio), h = Mathf.Min(1, 1 / ratio);
                image.texture = texture;
                image.uvRect = new Rect((1 - w) / 2, (1 - h) / 2, w, h);
                image.raycastTarget = false;
            }
            Panel(card.transform, "姓名底色", 3, CardHeight - 29, CardWidth - 6, 26, new Color32(32, 33, 32, 210));
            Words(card.transform, mech.Title, 10, CardHeight - 29, CardWidth - 20, 26, 15, Paper, bold: true);
            card.gameObject.AddComponent<ScrollFocus>().scroll = roster;
            roster.content.sizeDelta = new Vector2(CardWidth, y + CardHeight);
        }

        void SelectProfile(MechDefinition mech)
        {
            if (profile == mech) return;
            if (profile)
            {
                ButtonColors(cards[profile], cards[profile].targetGraphic, Ink);
                StopVoice();
                preview.gameObject.SetActive(false);
                identity.gameObject.SetActive(false);
                Destroy(preview.gameObject);
                Destroy(identity.gameObject);
                selectMech?.Invoke(mech);
            }
            RenamePage(mech.Title);
            Build(mech);
            current = cards[mech];
            ButtonColors(current, current.targetGraphic, Yellow);
            Layout();
            Focus(current);
            PlayVoice(mech.IntroductionVoice);
        }

        void OpenArchive()
        {
            if (!UIManager.Instance.IsTop(this)) return;
            current = archive;
            roster.StopMovement();
            roster.StopWheel();
            SetCovered(true);
            LobbyMechArchivePage.Open(this, profile, preview, modelView, glyphs, () =>
            {
                StopVoice();
                preview.SetParent(body, false);
                preview.SetAsFirstSibling();
                modelView.SetArchiveFraming(false);
                SetCovered(false);
                Layout();
                Focus(archive);
            });
        }

        void Build(MechDefinition mech)
        {
            profile = mech;
            preview = Place(body, "机体展示", 0, 0, 0, 0);
            preview.SetAsFirstSibling();
            var shadow = Graphic(preview, "接触阴影", SettingsGraphic.Part.GroundShadow, 0, 0, 0, 0,
                new Color32(22, 23, 24, 65)).rectTransform;
            shadow.pivot = Vector2.one * .5f;
            var model = Place(preview, "模型展示", 0, 0, 0, 0);
            model.anchorMin = Vector2.zero;
            model.anchorMax = Vector2.one;
            model.gameObject.AddComponent<RawImage>().raycastTarget = false;
            modelView = model.gameObject.AddComponent<ModuleModelView>();
            _ = ShowModelAsync(modelView, mech, shadow);

            BuildIdentity(mech);
            BuildWeapon(mech);
        }

        // Preserve the cell order of the four-by-four profile icon atlas.
        enum Mark { Crest, Flame, Rank, Promotion, Strength, Agility, Intellect, Will, Strike, Dive,
            Formation, Spiral, Health, Attack, Defense, Lock }
        static readonly Color Slate = new Color32(64, 64, 63, 225);
        static readonly Color Glass = new Color32(245, 245, 242, 90);
        static readonly Color Muted = new Color32(81, 81, 79, 255);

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

        static void Shadow(Graphic graphic, float depth)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .25f);
            shadow.effectDistance = new Vector2(0, -depth);
        }

        void BuildIdentity(MechDefinition mech)
        {
            identity = Place(body, "机体资料", 0, 0, LeftWidth, 430);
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

            Attribute(0, Mark.Strength, "力量", mech.Strength);
            Attribute(1, Mark.Agility, "敏捷", mech.Agility);
            Attribute(2, Mark.Intellect, "知识", mech.Intellect);
            Attribute(3, Mark.Will, "意志", mech.Will);
            CombatStat(0, Mark.Health, mech.Health);
            CombatStat(1, Mark.Attack, mech.Attack);
            CombatStat(2, Mark.Defense, mech.Defense);

            if (mech.SkillRanks.Count > 0)
            {
                Panel(identity, "技能栏", 0, 229, LeftWidth, 10, Glass);
                Words(identity, "技能", 5, 223, 80, 23, 15, Muted, bold: true);
            }
            for (int i = 0; i < Mathf.Min(4, mech.SkillRanks.Count); i++)
            {
                float x = 3 + 56 * i;
                var face = Graphic(identity, "技能徽章", SettingsGraphic.Part.SkillDial, x, 251, 52, 52,
                    i == 3 ? new Color32(236, 78, 42, 255) : new Color32(90, 90, 89, 255));
                Shadow(face, 2);
                Icon(identity, Mark.Strike + i, x + 9, 260, 34);
                Graphic(identity, "技能等级", SettingsGraphic.Part.Pill, x + 9, 299, 35, 12, Slate);
                Words(identity, "RANK " + mech.SkillRanks[i], x + 9, 299, 35, 12, 8, Color.white, TextAnchor.MiddleCenter);
            }
            for (int i = 0; i < Mathf.Min(2, mech.Talents.Count); i++)
            {
                float x = 4 + i * 110;
                var badge = Graphic(identity, "锁定天赋", SettingsGraphic.Part.Pill, x, 328, 104, 22, Slate);
                Shadow(badge, 2);
                Icon(identity, Mark.Lock, x + 6, 333, 12);
                Words(identity, mech.Talents[i], x + 19, 328, 77, 22, 13, Paper, TextAnchor.MiddleCenter);
            }
        }

        void Attribute(int index, Mark icon, string name, int value)
        {
            float x = index * 56;
            if (index > 0) Panel(identity, "栏间隔", x, 136, .8f, 48, new Color(0, 0, 0, .15f));
            if (index == 0 || index == 3)
                Panel(identity, "属性图章", x + 13, 119, 30, 30, index == 0 ? Yellow : Muted);
            Icon(identity, icon, x + 13, 119, 30);
            Words(identity, name, x, 152, 56, 16, 12, Muted, TextAnchor.MiddleCenter);
            Words(identity, value.ToString(), x, 168, 56, 18, 16, Ink, TextAnchor.MiddleCenter, true);
        }

        void CombatStat(int index, Mark icon, int value)
        {
            float x = index * 77;
            if (index > 0) Panel(identity, "数值间隔", x - 5, 199, 1, 13, new Color(0, 0, 0, .22f));
            Icon(identity, icon, x + 4, 196, 18, Muted);
            Words(identity, value.ToString(), x + 22, 195, 48, 20, 15, Muted);
        }

        void BuildWeapon(MechDefinition mech)
        {
            var weapon = mech.Sword;
            if (!weapon) return;
            Button card = null;
            float top = mech.Talents.Count > 0 ? 368 : mech.SkillRanks.Count > 0 ? 332 : 234;
            card = ActionButton(identity, weapon.Title, 0, top, LeftWidth, 62, Ink,
                () => OpenModule(weapon, card, mech));
            var art = Place(card.transform, "武器图", 4, 3, 56, 56).gameObject.AddComponent<RawImage>();
            art.texture = weapon.Cover;
            art.raycastTarget = false;
            Words(card.transform, weapon.Category, 70, 5, 144, 20, 12, Paper);
            Words(card.transform, weapon.Title, 70, 24, 144, 30, 18, Paper, bold: true);
        }

        async Awaitable ShowModelAsync(ModuleModelView view, MechDefinition mech, RectTransform shadow)
        {
            await view.ShowAsync(mech, shadow);
            if (view && view == modelView) Layout();
        }

        internal void PlayVoice(string id, string path = null)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(profile.VoiceFolder) || !AudioManager.Instance) return;
            var address = string.IsNullOrEmpty(path) ? $"{profile.VoiceFolder}/{id}" : $"{profile.AssetFolder}/{path}";
            _ = PlayVoiceAsync(modelView, address);
        }

        async Awaitable PlayVoiceAsync(ModuleModelView view, string address)
        {
            var clip = await view.Assets.LoadAsync<AudioClip>(address);
            // The page or the selected character may have changed while the clip loaded.
            if (!this || !clip || view != modelView) return;
            StopVoice();
            if (!voicePreview) voicePreview = AudioManager.Instance.CreateCharacterVoice(gameObject);
            voicePreview.clip = clip;
            voicePreview.Play();
        }

        internal void StopVoice()
        {
            if (!voicePreview) return;
            voicePreview.Stop();
            voicePreview.clip = null;
        }

        protected override void OnCoveredChanged(bool covered)
        {
            if (covered) StopVoice();
            modelView.SetCovered(covered);
        }

        protected override void Arrange(float width, float height)
        {
            float scale = Mathf.Min(lastSize.x / 1280, lastSize.y / 720);
            float inset = (lastSize.x - width) * .5f;
            float right = lastSize.x - inset - 32 * scale;
            var archiveRect = (RectTransform)archive.transform;
            roster.viewport.localScale = identity.localScale = archiveRect.localScale = new Vector3(scale, scale, 1);
            roster.viewport.anchoredPosition = new Vector2(32 * scale - inset, -92 * scale);
            roster.viewport.sizeDelta = new Vector2(CardWidth, lastSize.y / scale - 124);
            identity.anchoredPosition = new Vector2(right - LeftWidth * scale, -(lastSize.y * .5f - 220 * scale));
            archiveRect.anchoredPosition = new Vector2(right - archiveRect.rect.width * scale, -lastSize.y + 68 * scale);
            if (preview.parent != body) return;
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
