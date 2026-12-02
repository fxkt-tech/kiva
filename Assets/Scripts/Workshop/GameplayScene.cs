using System.Collections;
using UnityEngine;
using Kiva.Core;
using Kiva.Player;
using Kiva.UI;

namespace Kiva.Workshop
{
    public sealed class GameplayScene : MonoBehaviour
    {
        const float CelebrationSeconds = 2.4f;

        [Tooltip("关卡的玩法、角色和装置。")]
        [SerializeField] FerryPuzzle level;
        [Tooltip("关卡的布局与出生点。")]
        [SerializeField] WorkshopLayout layout;
        [Tooltip("返回大厅时加载的场景。")]
        [SerializeField] SceneReference lobby = new SceneReference();
        BattleUI battle;
        CharacterAssets character;
        bool completing;

        public SceneReference Lobby => lobby;

        void Awake() => level.gameObject.SetActive(false);

        async Awaitable Start()
        {
            await GameAssets.WhenReadyAsync();
            if (!this) return;
            GameSettings.Current.Apply();
            UIManager.Instance.Show<BattleUI>(this, Begin, _ => ReturnToLobby(), LoadCharacterAsync);
        }

        void OnDestroy() => character?.Dispose();

        async Awaitable LoadCharacterAsync()
        {
            var loaded = await CharacterAssets.LoadAsync(ReportLoad);
            if (!this)
            {
                loaded.Dispose();
                return;
            }
            character?.Dispose();
            character = loaded;
        }

        // The loading page shows how much of the character has arrived.
        static void ReportLoad(float value)
        {
            if (UIManager.Instance) UIManager.Instance.SetLoadingContent(value);
        }

        void Begin(BattleUI ui)
        {
            battle = ui;
            ui.Bind(TogglePause, ReturnToLobby);
            level.gameObject.SetActive(true);
            level.Build(ui.Hud, layout, Complete, ui.SetPaused, character);
            level.Begin();
            AudioManager.Instance.PlayGameplay();
        }

        public void TogglePause()
        {
            if (enabled && !completing && level.isActiveAndEnabled) level.TogglePause();
        }

        void Complete()
        {
            if (!enabled || completing) return;
            completing = true;
            StartCoroutine(Celebrate());
        }

        IEnumerator Celebrate()
        {
            GameInput.SetGameplayEnabled(false);
            if (battle) battle.ShowCompleted(layout.Definition.title);
            yield return new WaitForSecondsRealtime(CelebrationSeconds);
            ReturnToLobby();
        }

        // The level stays visible while the screen fades; unloading the scene ends its session.
        void ReturnToLobby()
        {
            if (!enabled) return;
            if (UIManager.Instance.LoadScene(lobby, "返回大厅")) enabled = false;
        }
    }
}
