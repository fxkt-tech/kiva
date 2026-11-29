using System;
using System.Collections;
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

        [UnityTearDown]
        public IEnumerator BackToLobby()
        {
            Time.timeScale = 1;
            yield return Until(() => !UIManager.Instance || !UIManager.Instance.Transitioning, "转场结束");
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
        public IEnumerator CancelInTheLobbyClosesTheTopmostScreenFirst()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var mode = (Button)typeof(LobbyUI).GetField("mode", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lobby);
            mode.onClick.Invoke();
            yield return Until(() => Find<LobbyLevelSelection>(), "关卡列表");

            var page = Find<LobbyLevelSelection>();
            var cards = page.GetComponentsInChildren<LobbyLevelCard>();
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
