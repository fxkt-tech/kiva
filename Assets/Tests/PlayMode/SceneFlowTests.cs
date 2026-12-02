using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.Lobby;
using Kiva.Player;
using Kiva.UI;
using Kiva.Workshop;
using Object = UnityEngine.Object;

namespace Kiva.Tests
{
    // Drives the real scenes the way a player would: open the level list, pick a level, pause,
    // resume, leave through the pause sheet, and finish a level.
    public sealed class SceneFlowTests
    {
        const float Timeout = 15;

        static IEnumerator Until(Func<bool> condition, string what)
        {
            float giveUp = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > giveUp) Assert.Fail("等待超时：" + what);
                yield return null;
            }
        }

        static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Exclude);

        static string[] Breadcrumb(Component page) => page.GetComponentsInChildren<RectTransform>()
            .Single(r => r.name == "面包屑").GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        static IEnumerator OpenLobby()
        {
            if (SceneManager.GetActiveScene().name != "Lobby") SceneManager.LoadScene("Lobby");
            yield return Until(() => Find<LobbyUI>() && UIManager.Instance && !UIManager.Instance.Transitioning, "大厅界面");
        }

        static IEnumerator EnterLevel(int position)
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var mode = (Button)typeof(LobbyUI).GetField("mode", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lobby);
            mode.onClick.Invoke();
            yield return Until(() => Find<LobbyLevelSelection>(), "关卡列表");
            var cards = Object.FindObjectsByType<LobbyLevelCard>(FindObjectsInactive.Exclude)
                .OrderBy(card => card.Level ? card.Level.name : "~").ToArray();
            var card = cards[position];
            Assert.That(card.GetComponent<Button>().interactable, Is.True, card.Level.name);
            card.GetComponent<Button>().onClick.Invoke();
            Assert.That(UIManager.Instance.Transitioning, Is.True, "选关后应当开始转场");
            yield return Until(() => SceneManager.GetActiveScene().path == card.Level.Scene.Path, "进入关卡场景");
            yield return Until(() => !UIManager.Instance.Transitioning && Find<BattleUI>(), "关卡界面");
            yield return Until(() => PauseService.InSession, "关卡开始");
        }

        // Content loads asynchronously after play mode starts; availability checks need its catalogue.
        [UnitySetUp]
        public IEnumerator WaitForContent()
        {
            yield return Until(() => GameAssets.Ready, "启动资源");
        }

        // A character portrait loads its model and clips after the page opens.
        static IEnumerator Loaded(ModuleModelView view)
        {
            yield return Until(() => !view || !view.Loading, "角色展示资源");
        }

        static IEnumerator PlayingClip(ModuleModelView view, string name, string what) =>
            Until(() => Playing(view) && Playing(view).name.EndsWith(name, StringComparison.Ordinal), what);

        static IEnumerator VoiceClip(AudioSource voice, string name, string what) =>
            Until(() => voice.clip && voice.clip.name.EndsWith(name, StringComparison.Ordinal), what);

        static string ClipName(string address) => Path.GetFileName(address);

        [UnityTearDown]
        public IEnumerator BackToLobby()
        {
            Time.timeScale = 1;
            yield return Until(() => !UIManager.Instance || !UIManager.Instance.Transitioning, "转场结束");
        }

        [UnityTest]
        public IEnumerator CarriedToolsStayOffTheCharacterEvenInFlight()
        {
            yield return EnterLevel(0);
            var motor = Find<WorkshopMotor>();
            Renderer[] VisibleParts() => motor.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();

            motor.Equip(WorkshopGear.None);
            var character = VisibleParts();
            Assert.That(character, Is.Not.Empty);
            motor.Equip(WorkshopGear.All);
            Assert.That(VisibleParts(), Is.EquivalentTo(character));

            motor.InputFrame(new WorkshopInput { jetpackPressed = true, ascendHeld = true });
            yield return Until(() => motor.JetpackPowered && motor.Body.linearVelocity.y > 1f, "背包点火升空");
            yield return null;
            Assert.That(VisibleParts(), Is.EquivalentTo(character));
        }

        [UnityTest]
        public IEnumerator PauseResumeAndLeaveThroughTheSheet()
        {
            yield return EnterLevel(0);
            Assert.That(GameInput.GameplayEnabled, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1));

            Assert.That(UIManager.Instance.Cancel(), Is.True, "取消键应当暂停");
            Assert.That(PauseService.Paused, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(GameInput.GameplayEnabled, Is.False, "暂停时不应接收游戏输入");
            yield return Until(() => Find<SettingsPanel>(), "暂停设置页");
            Assert.That(Find<SettingsPanel>().GetComponentsInChildren<Button>().Any(b => b.name == "退出"), Is.False);

            // Cancel now closes the sheet, which resumes the level.
            UIManager.Instance.Cancel();
            yield return Until(() => !PauseService.Paused, "继续游戏");
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(GameInput.GameplayEnabled, Is.True);
            Assert.That(Find<SettingsPanel>(), Is.Null);

            UIManager.Instance.Cancel();
            yield return Until(() => Find<SettingsPanel>(), "再次暂停");
            var leave = Find<SettingsPanel>().GetComponentsInChildren<Button>().First(b => b.name == "返回大厅");
            leave.onClick.Invoke();
            Assert.That(UIManager.Instance.Transitioning, Is.True);
            yield return Until(() => SceneManager.GetActiveScene().name == "Lobby" && !UIManager.Instance.Transitioning, "回到大厅");

            Assert.That(Time.timeScale, Is.EqualTo(1), "离开暂停中的关卡后应当恢复时间");
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(PauseService.InSession, Is.False);
            Assert.That(GameInput.GameplayEnabled, Is.False);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            Assert.That(Find<LobbyUI>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator FinishingALevelCelebratesThenReturns()
        {
            yield return EnterLevel(1);
            var gameplay = Find<GameplayScene>();
            typeof(GameplayScene).GetMethod("Complete", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gameplay, null);

            Assert.That(GameInput.GameplayEnabled, Is.False, "通关后不应再接收游戏输入");
            Assert.That(Find<BattleUI>().transform.Find("通关"), Is.Not.Null, "应当显示通关提示");
            Assert.That(UIManager.Instance.Cancel(), Is.True);
            Assert.That(PauseService.Paused, Is.False, "通关演出中不能暂停");

            yield return Until(() => SceneManager.GetActiveScene().name == "Lobby" && !UIManager.Instance.Transitioning, "通关后回到大厅");
            Assert.That(PauseService.InSession, Is.False);
        }

        [UnityTest]
        public IEnumerator CancelQuitConfirmationReturnsToLobbySettings()
        {
            yield return OpenLobby();
            var gear = Find<LobbyUI>().GetComponentsInChildren<Button>().First(b => b.name == "设置");
            gear.onClick.Invoke();
            yield return Until(() => Find<SettingsPanel>(), "大厅设置");
            var settings = Find<SettingsPanel>();
            Button FindButton(string name) => settings.GetComponentsInChildren<Button>().First(b => b.name == name);
            Assert.That(Breadcrumb(settings), Is.EqualTo(new[] { "设置" }));

            var quit = FindButton("退出");
            quit.onClick.Invoke();
            Assert.That(quit.IsInteractable(), Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(FindButton("否").gameObject));
            Assert.That(FindButton("是").IsInteractable(), Is.True);
            var dialog = settings.GetComponentInChildren<ConfirmationDialog>();
            var band = dialog.GetComponentsInChildren<SettingsGraphic>().Single(g => g.part == SettingsGraphic.Part.DialogEdge);
            Assert.That(FindButton("是").colors.normalColor, Is.EqualTo(band.color));
            FindButton("否").onClick.Invoke();
            Assert.That(quit.IsInteractable(), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(quit.gameObject));

            quit.onClick.Invoke();
            UIManager.Instance.Cancel();
            Assert.That(settings.IsOpen && quit.IsInteractable(), Is.True);
            UIManager.Instance.Cancel();
            yield return Until(() => !settings.IsOpen, "返回大厅主页");
        }

        [UnityTest]
        public IEnumerator ConfirmationDialogUsesTheCallersMessageThemeAndActions()
        {
            yield return OpenLobby();
            var gear = Find<LobbyUI>().GetComponentsInChildren<Button>().First(b => b.name == "设置");
            var owner = gear.GetComponentInParent<CanvasGroup>();
            int accepted = 0, cancelled = 0;
            const string message = "应用这项更改？";
            ConfirmationDialog Open() => ConfirmationDialog.Show(owner, gear, message, ConfirmationDialog.Theme.Yellow,
                () => accepted++, () => cancelled++);

            var dialog = Open();
            Assert.That(dialog.GetComponentsInChildren<Text>().Any(t => t.text == message), Is.True);
            var yes = dialog.GetComponentsInChildren<Button>().Single(b => b.name == "是");
            var band = dialog.GetComponentsInChildren<SettingsGraphic>().Single(g => g.part == SettingsGraphic.Part.DialogEdge);
            Assert.That(yes.colors.normalColor, Is.EqualTo(band.color));
            Assert.That((Color32)band.color, Is.EqualTo(new Color32(255, 217, 0, 255)));
            yes.onClick.Invoke();
            yes.onClick.Invoke();
            Assert.That(accepted, Is.EqualTo(1));
            Assert.That(cancelled, Is.Zero);
            dialog = Open();
            Assert.That(UIManager.Instance.Cancel(), Is.True);
            Assert.That(dialog.IsOpen, Is.False);
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(owner.interactable, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(gear.gameObject));
        }

        [UnityTest]
        public IEnumerator EscapeInTheLobbyOpensAndClosesSettings()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var gear = ButtonNamed(lobby, "设置");
            var music = lobby.GetComponentInChildren<Dropdown>();
            var background = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            var editorRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator Escape()
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            try
            {
                if (music.interactable)
                {
                    music.Show();
                    Assert.That(music.GetComponentInChildren<Toggle>(), Is.Not.Null);
                    yield return Escape();
                    yield return Until(() => !music.GetComponentInChildren<Toggle>(), "收起音乐列表");
                    Assert.That(Find<SettingsPanel>(), Is.Null);
                }
                yield return Escape();
                yield return Until(() => Find<SettingsPanel>(), "Esc 打开大厅设置");
                Assert.That(UIManager.Instance.IsTop(Find<SettingsPanel>()), Is.True);
                yield return Escape();
                yield return Until(() => !Find<SettingsPanel>(), "Esc 关闭大厅设置");
                Assert.That(UIManager.Instance.IsTop(lobby), Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(gear.gameObject));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = editorRouting;
#endif
            }
        }

        [UnityTest]
        public IEnumerator RightClickClosesTheChoiceListBeforeLeavingSettings()
        {
            yield return OpenLobby();
            var gear = Find<LobbyUI>().GetComponentsInChildren<Button>().First(b => b.name == "设置");
            gear.onClick.Invoke();
            yield return Until(() => Find<SettingsPanel>(), "打开设置");
            yield return null;
            var panel = Find<SettingsPanel>();
            panel.GetComponentsInChildren<Button>().First(b => b.name == "画面").onClick.Invoke();
            var resolution = panel.GetComponentsInChildren<Button>().First(b => b.name == "画面尺寸选项");
            resolution.onClick.Invoke();
            bool HasChoices() => panel.GetComponentsInChildren<Button>().Any(b => b.name == "收起选项");
            Assert.That(HasChoices(), Is.True);

            var background = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            var editorRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // Configure focus routing before adding the mouse so batchmode can receive its input.
            var mouse = InputSystem.AddDevice<Mouse>();
            IEnumerator RightClick()
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                yield return null;
            }
            try
            {
                yield return RightClick();
                Assert.That(panel.IsOpen, Is.True, "第一次右键应留在设置");
                Assert.That(HasChoices(), Is.False, "第一次右键应收起分辨率列表");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(resolution.gameObject));
                yield return RightClick();
                yield return Until(() => !panel.IsOpen, "关闭设置");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(gear.gameObject));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = editorRouting;
#endif
            }
        }

        [UnityTest]
        public IEnumerator BoundWeaponsAreHeldOnSpawnAndAfterRetry()
        {
            if (!GameAssets.Has("Vermilion/Model") || !GameAssets.Has("Laevat/Model"))
                Assert.Ignore("Requires both local character packs.");
            var settings = GameSettings.Current;
            string previous = settings.activeMech;
            try
            {
                var characters = new[] { ("", "破碎君王"), ("Laevatain", "熔铸火焰") }.AsEnumerable();
                if (GameAssets.Has("Mifu/Model")) characters = characters.Append(("Mifu", "赤缨"));
                foreach (var (id, weapon) in characters)
                {
                    settings.activeMech = id;
                    yield return SceneManager.LoadSceneAsync("Gameplay_01_SurfaceCourt");
                    yield return Until(() => Find<WorkshopMotor>() && Find<WorkshopMotor>().Grounded, "角色落地");
                    var level = Find<FerryPuzzle>();
                    level.CollectInput = _ => {};
                    var bird = Find<VermilionBird>();
                    var blade = bird.GetComponentsInChildren<Transform>().Single(t => t.name == weapon);
                    Assert.That(blade.parent.name, Is.EqualTo("手首.R"));
                    var attacking = typeof(VermilionBird).GetProperty("Attacking", BindingFlags.Instance | BindingFlags.NonPublic);
                    level.ApplyInput(new WorkshopInput { selectMask = 1, primary = true });
                    Assert.That(attacking.GetValue(bird), Is.False);
                    level.ApplyInput(new WorkshopInput { cycle = 1, secondary = true });
                    level.ApplyInput(new WorkshopInput { attack = true });
                    Assert.That(attacking.GetValue(bird), Is.True);
                    Assert.That(blade.gameObject.activeInHierarchy);
                    level.ApplyInput(new WorkshopInput { retry = true });
                    Assert.That(attacking.GetValue(bird), Is.False);
                    Assert.That(bird.GetComponentsInChildren<Transform>().Single(t => t.name == weapon), Is.SameAs(blade));
                }
            }
            finally { settings.activeMech = previous; }
        }

        [UnityTest]
        public IEnumerator WeaponCardsUseTheSuppliedArtAndShowTheirOwner()
        {
            if (!GameAssets.Get<ModuleDefinition>("Modules/ForgebornScathe") || !GameAssets.Get<ModuleDefinition>("Modules/SunderedPrince"))
                Assert.Ignore("Requires the local weapon packs.");
            yield return OpenLobby();
            Find<LobbyUI>().GetComponentsInChildren<Button>().Single(b => b.name == "模块").onClick.Invoke();
            var list = Find<LobbyModulePage>();
            foreach (var (id, weapon, owner) in new[] { ("SunderedPrince", "破碎君王", "余烬"), ("ForgebornScathe", "熔铸火焰", "莱万汀") })
            {
                var art = GameAssets.Get<Texture2D>("UI/WeaponArt/" + id);
                var card = list.GetComponentsInChildren<Button>().Single(b => b.name == weapon);
                Assert.That(art, Is.Not.Null);
                Assert.That(card.GetComponent<RawImage>().texture, Is.SameAs(art));
                card.onClick.Invoke();
                var detail = Object.FindObjectsByType<LobbyModulePage>(FindObjectsInactive.Exclude)
                    .Single(page => UIManager.Instance.IsTop(page));
                var photo = detail.GetComponentsInChildren<RawImage>().Single(i => i.name == "模型展示");
                Assert.That(photo.texture, Is.SameAs(art));
                Assert.That(detail.GetComponentsInChildren<Text>().Any(t => t.text == "绑定角色 · " + owner));
                detail.Back();
                yield return null;
            }
            list.Back();
        }

        [UnityTest]
        public IEnumerator ModuleDetailsReturnToTheSameCardAndLobbyEntry()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var entry = lobby.GetComponentsInChildren<Button>().Single(b => b.name == "模块");
            entry.onClick.Invoke();
            var list = Find<LobbyModulePage>();
            Assert.That(UIManager.Instance.IsTop(list), Is.True);
            Assert.That(Breadcrumb(list), Is.EqualTo(new[] { "模块" }));
            var card = list.GetComponentsInChildren<Button>().Single(b => b.name == "火箭背包");
            Assert.That(card.GetComponent<RawImage>().texture, Is.Not.Null);
            card.onClick.Invoke();
            yield return Until(() => Find<ModuleModelView>()?.GetComponent<RawImage>().texture is RenderTexture, "模块模型");
            var detail = Find<ModuleModelView>().GetComponentInParent<LobbyModulePage>();
            Assert.That(Breadcrumb(detail), Is.EqualTo(new[] { "模块", "/", "火箭背包" }));
            detail.GetComponentsInChildren<Button>().Single(b => b.name == "前往模块").onClick.Invoke();
            Assert.That(UIManager.Instance.IsTop(list), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(card.gameObject));
            Assert.That(UIManager.Instance.Cancel(), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(entry.gameObject));
            yield return null;
            Assert.That(Find<ModuleModelView>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator MechOverviewShowsProfileAndHullWithoutEquipment()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var entry = lobby.GetComponentsInChildren<Button>().Single(b => b.name == "机型");
            entry.onClick.Invoke();
            var overview = Find<LobbyMechPage>();
            Assert.That(Breadcrumb(overview), Is.EqualTo(new[] { "机型", "/", "余烬" }));
            var view = overview.GetComponentInChildren<ModuleModelView>();
            yield return Until(() => view.GetComponent<RawImage>().texture is RenderTexture, "余烬预览");
            var mech = (MechDefinition)typeof(LobbyUI).GetField("currentMech", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lobby);
            if (GameAssets.Has($"{mech.VoiceFolder}/{mech.IntroductionVoice}"))
                yield return Until(() => overview.GetComponent<AudioSource>(), "自我介绍语音");
            if (GameAssets.Has("Vermilion/OverviewStudio"))
            {
                using var content = new AssetScope();
                content.LoadNow("Vermilion/Model");
                var model = content.Get<GameObject>("Vermilion/Model");
                var materials = model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials;
                var iris = materials.Single(m => m.name == "Ember_01");
                Assert.That(iris.shader.name, Is.EqualTo("Kiva/Endfield Character"));
                Assert.That(iris.GetTexture("_MatcapTex"), Is.Not.Null);
                var armor = materials.Single(m => m.name == "Ember_10");
                Assert.That(armor.GetTexture("_CharacterReflection"), Is.InstanceOf<Cubemap>());
            }
            view.OnDrag(new PointerEventData(EventSystem.current) { delta = Vector2.right * 175 });
            yield return null;
            var labels = overview.GetComponentsInChildren<Text>();
            Assert.That(labels.Any(t => t.text == "已装模块" || t.text == "火箭背包"), Is.False);
            CollectionAssert.AreEquivalent(mech.SkillRanks.Take(4).Select(rank => "RANK " + rank),
                labels.Where(t => t.text.StartsWith("RANK ")).Select(t => t.text));
            Assert.That(labels.Any(t => t.text.StartsWith("LEVEL/") || t.text == "精英化阶段" ||
                t.text == "潜能" || t.text == "能力值" || t.text == "动作列表" || t.text == "语音列表"), Is.False);
            var marks = overview.GetComponentsInChildren<RawImage>().Where(i => i.name == "Crest").ToArray();
            Assert.That(marks.Length, Is.GreaterThan(0));
            Assert.That(marks.All(i => i.texture && i.texture.width >= 1024), Is.True);
            Assert.That(mech.HullMeshes().Any(r => mech.Mounts.Any(m => r.transform.IsChildOf(m.Visual))), Is.False);
            var card = ButtonNamed(overview, mech.Title);
            var cardRect = (RectTransform)card.transform;
            Assert.That(cardRect.rect.width / cardRect.rect.height, Is.EqualTo(.75f).Within(.0001f));
            var art = card.GetComponentInChildren<RawImage>();
            Assert.That(art.texture, Is.SameAs(GameAssets.Get<Texture2D>("UI/MechPortraits/" + mech.name)));
            float visibleAspect = art.texture.width * art.uvRect.width / (art.texture.height * art.uvRect.height);
            Assert.That(visibleAspect, Is.EqualTo(art.rectTransform.rect.width / art.rectTransform.rect.height).Within(.0001f));
            var portrait = (RectTransform)view.transform.parent;
            var portraitPosition = portrait.anchoredPosition;
            var portraitSize = portrait.sizeDelta;
            card.onClick.Invoke();
            Assert.That(overview.GetComponentInChildren<ModuleModelView>(), Is.SameAs(view));

            var archiveButton = ButtonNamed(overview, "档案");
            archiveButton.onClick.Invoke();
            var archive = Find<LobbyMechArchivePage>();
            Assert.That(Breadcrumb(archive), Is.EqualTo(new[] { "机型", "/", mech.Title, "/", "档案" }));
            Assert.That(archive.GetComponentInChildren<ModuleModelView>(), Is.SameAs(view));
            Assert.That(portrait.anchoredPosition.x, Is.LessThan(portraitPosition.x));
            Assert.That(archive.GetComponentInChildren<SettingsScrollRect>().name, Is.EqualTo("动作列表内容"));
            var voice = overview.GetComponent<AudioSource>();
            var attack = archive.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == "普攻一段");
            if (attack && attack.interactable)
            {
                attack.onClick.Invoke();
                yield return PlayingClip(view, "battle_attack_01", "普攻一段");
                Assert.That(archive.GetComponentsInChildren<Button>().Single(button => button.name == "武器待机").interactable);
            }
            ButtonNamed(archive, "语音列表").onClick.Invoke();
            Assert.That(archive.GetComponentInChildren<SettingsScrollRect>().name, Is.EqualTo("语音列表内容"));
            if (voice)
            {
                ButtonNamed(archive, "自我介绍").onClick.Invoke();
                yield return VoiceClip(voice, mech.IntroductionVoice, "自我介绍");
                Assert.That(voice.clip.name, Is.EqualTo(mech.IntroductionVoice));
                ButtonNamed(archive, "角色切换 01").onClick.Invoke();
                yield return VoiceClip(voice, "chrbark_switch_01", "角色切换 01");
                Assert.That(overview.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            }
            UIManager.Instance.Cancel();
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(archiveButton.gameObject));
            Assert.That(overview.GetComponentInChildren<ModuleModelView>(), Is.SameAs(view));
            Assert.That(portrait.anchoredPosition, Is.EqualTo(portraitPosition));
            Assert.That(portrait.sizeDelta, Is.EqualTo(portraitSize));
            if (view.HasCharacterPortrait) Assert.That(Playing(view).name, Is.EqualTo(ClipName(mech.OverviewIdle)));
            if (voice) Assert.That(voice.clip, Is.Null);
            UIManager.Instance.Cancel();
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(entry.gameObject));
            yield return null;
            Assert.That(Find<ModuleModelView>(), Is.Null);
        }

        static Button ButtonNamed(Component page, string title) =>
            page.GetComponentsInChildren<Button>().Single(button => button.name == title);

        static AnimationClip Playing(ModuleModelView view) =>
            (AnimationClip)typeof(ModuleModelView).GetField("playing", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);

        [UnityTest]
        public IEnumerator LaevatainMovesHerBonesInTheArchiveAndOnTheField()
        {
            var content = new AssetScope();
            content.LoadNow("Laevat/Model");
            var model = content.Get<GameObject>("Laevat/Model");
            if (!model) Assert.Ignore("需要本地莱万汀资源包");
            var rig = model.GetComponent<Animator>();
            Assert.That(rig, Is.Not.Null, "导入的模型根节点应自带 Animator");
            var avatar = rig.avatar;
            Assert.That(avatar && avatar.isValid && !avatar.isHuman, Is.True, "应使用该模型的 Generic Avatar");
            string previous = GameSettings.Current.activeMech;
            try
            {
                GameSettings.Current.activeMech = "Laevatain";
                yield return OpenLobby();
                ButtonNamed(Find<LobbyUI>(), "机型").onClick.Invoke();
                var overview = Find<LobbyMechPage>();
                yield return Loaded(overview.GetComponentInChildren<ModuleModelView>());
                ButtonNamed(overview, "档案").onClick.Invoke();
                var archive = Find<LobbyMechArchivePage>();
                var view = archive.GetComponentInChildren<ModuleModelView>();
                var root = (GameObject)typeof(ModuleModelView).GetField("animatedModel",
                    BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);
                Assert.That(root.GetComponent<Animator>().avatar, Is.EqualTo(avatar));
                Transform Joint(GameObject model, string name) =>
                    model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

                var thigh = Joint(root, "足.L");
                ButtonNamed(archive, "跑步循环").onClick.Invoke();
                yield return PlayingClip(view, "run_loop", "跑步循环");
                yield return null;
                var start = thigh.localRotation;
                yield return Until(() => Quaternion.Angle(start, thigh.localRotation) > 5, "档案跑步时大腿摆动");
                Assert.That(Playing(view).name, Does.EndWith("run_loop"));
                archive.Back();
                overview.Back();

                yield return SceneManager.LoadSceneAsync("Gameplay_01_SurfaceCourt");
                yield return Until(() => Find<WorkshopMotor>() && Find<WorkshopMotor>().Grounded, "角色落地");
                var level = Find<FerryPuzzle>();
                level.CollectInput = _ => {};
                var bird = Find<VermilionBird>();
                var arm = Joint(bird.gameObject, "腕.R");
                Assert.That(arm.GetComponentInParent<Animator>().avatar, Is.EqualTo(avatar));
                start = arm.localRotation;
                level.ApplyInput(new WorkshopInput { attack = true });
                yield return Until(() => Quaternion.Angle(start, arm.localRotation) > 8, "关卡普攻时持剑手臂挥动");
            }
            finally
            {
                GameSettings.Current.activeMech = previous;
                content.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator RosterSelectionUpdatesTheWeaponArchiveAndEntranceTogether()
        {
            var laevatain = GameAssets.Get<MechDefinition>("Mechs/Laevatain");
            if (!laevatain || !GameAssets.Has("Laevat/Model")) Assert.Ignore("需要本地莱万汀资源包");
            var settings = GameSettings.Current;
            string previous = settings.activeMech;
            try
            {
                settings.activeMech = null;
                yield return OpenLobby();
                ButtonNamed(Find<LobbyUI>(), "机型").onClick.Invoke();
                var overview = Find<LobbyMechPage>();
                var roster = overview.GetComponentInChildren<SettingsScrollRect>();
                var card = ButtonNamed(roster, laevatain.Title);
                card.onClick.Invoke();
                Assert.That(settings.activeMech, Is.EqualTo(laevatain.name));
                Assert.That(Breadcrumb(overview).Last(), Is.EqualTo(laevatain.Title));
                var view = overview.GetComponentInChildren<ModuleModelView>();
                yield return Loaded(view);
                Assert.That(Playing(view).name, Is.EqualTo(ClipName(laevatain.OverviewEntrance)));
                yield return Until(() => overview.GetComponent<AudioSource>(), "自我介绍语音");
                var voice = overview.GetComponent<AudioSource>();
                yield return VoiceClip(voice, laevatain.IntroductionVoice, "自我介绍");
                var offset = roster.content.anchoredPosition;
                var weapon = ButtonNamed(overview, "熔铸火焰");
                weapon.onClick.Invoke();
                Assert.That(Breadcrumb(Find<LobbyModulePage>()).Last(), Is.EqualTo(weapon.name));
                UIManager.Instance.Cancel();
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(weapon.gameObject));
                ButtonNamed(overview, "档案").onClick.Invoke();
                var archive = Find<LobbyMechArchivePage>();
                ButtonNamed(archive, "武器待机").onClick.Invoke();
                yield return PlayingClip(view, "a_actor_laevat_ui_weapon_loop", "武器待机");
                Assert.That(Playing(view).name, Is.EqualTo("a_actor_laevat_ui_weapon_loop"));
                ButtonNamed(archive, "语音列表").onClick.Invoke();
                ButtonNamed(archive, "自我介绍").onClick.Invoke();
                yield return VoiceClip(voice, laevatain.IntroductionVoice, "自我介绍");
                ButtonNamed(archive, "前往机型").onClick.Invoke();
                card.onClick.Invoke();
                Assert.That(Playing(view).name, Is.EqualTo(ClipName(laevatain.OverviewIdle)));
                Assert.That(voice.clip, Is.Null);
                Assert.That(roster.content.anchoredPosition, Is.EqualTo(offset));
                Assert.That(overview.GetComponentInChildren<ModuleModelView>(), Is.SameAs(view));
                ButtonNamed(roster, "余烬").onClick.Invoke();
                Assert.That(settings.activeMech, Is.Null);
                Assert.That(ButtonNamed(overview, "破碎君王"), Is.Not.Null);
                UIManager.Instance.Cancel();
                yield return null;
            }
            finally
            {
                var openArchive = Find<LobbyMechArchivePage>();
                if (openArchive) openArchive.Back();
                var openOverview = Find<LobbyMechPage>();
                if (openOverview) openOverview.Back();
                settings.activeMech = previous;
                settings.Save();
            }
        }

        [UnityTest]
        public IEnumerator LobbyPortraitReturnsToTheSameIdleAfterModeSelection()
        {
            SceneManager.LoadScene("Lobby");
            yield return null;
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var backdrop = lobby.GetComponentInChildren<LobbyBackdrop>();
            var portrait = backdrop.GetComponentInChildren<ModuleModelView>();
            yield return Loaded(portrait);
            if (!portrait.HasCharacterPortrait) Assert.Ignore("需要本地角色资源包");
            var idle = Playing(portrait);
            Assert.That(idle, Is.Not.Null);
            var character = (MechDefinition)typeof(ModuleModelView)
                .GetField("character", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(portrait);
            Assert.That(idle.name, Is.EqualTo(ClipName(character.OverviewIdle)));
            var mode = ButtonNamed(lobby, "行动");
            Assert.That(mode.GetComponentInChildren<Text>().text, Is.EqualTo("行动"));
            mode.onClick.Invoke();
            Assert.That(portrait.isActiveAndEnabled, Is.False);
            UIManager.Instance.Cancel();
            yield return Until(() => portrait.isActiveAndEnabled, "返回主页角色展示");
            Assert.That(backdrop.GetComponentInChildren<ModuleModelView>(), Is.SameAs(portrait));
            Assert.That(Playing(portrait), Is.SameAs(idle));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(mode.gameObject));
        }

        [UnityTest]
        public IEnumerator CancelInTheLobbyClosesTheTopmostScreenFirst()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var mode = (Button)typeof(LobbyUI).GetField("mode", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lobby);
            mode.onClick.Invoke();
            yield return Until(() => Find<LobbyLevelSelection>(), "关卡列表");

            var page = Find<LobbyLevelSelection>();
            var cards = page.GetComponentsInChildren<LobbyLevelCard>();
            Assert.That(Breadcrumb(page), Is.EqualTo(new[] { "关卡选择" }));
            var first = cards[0].GetComponent<Button>();
            var second = cards[1].GetComponent<Button>();
            var pageRect = (RectTransform)page.transform;
            Assert.That(pageRect.rect.size, Is.EqualTo(((RectTransform)lobby.transform).rect.size));
            Assert.That(first.transform.position.x, Is.LessThan(second.transform.position.x));
            Assert.That(first.transform.position.y, Is.EqualTo(second.transform.position.y).Within(.1f));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(first.gameObject));
            first.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Right });
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(second.gameObject));
            second.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Left });
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(first.gameObject));

            UIManager.Instance.Cancel();
            yield return Until(() => !Find<LobbyLevelSelection>(), "关闭关卡列表");
            Assert.That(Find<LobbyUI>(), Is.Not.Null);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(mode.gameObject));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Lobby"));
        }
    }
}
