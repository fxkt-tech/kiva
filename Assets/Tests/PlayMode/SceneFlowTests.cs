using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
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
        public IEnumerator CancelInTheLobbyClosesTheTopmostScreenFirst()
        {
            yield return OpenLobby();
            var lobby = Find<LobbyUI>();
            var mode = (Button)typeof(LobbyUI).GetField("mode", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lobby);
            mode.onClick.Invoke();
            yield return Until(() => Find<LobbyLevelSelection>(), "关卡列表");

            UIManager.Instance.Cancel();
            yield return Until(() => !Find<LobbyLevelSelection>(), "关闭关卡列表");
            Assert.That(Find<LobbyUI>(), Is.Not.Null);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Lobby"));
        }
    }
}
