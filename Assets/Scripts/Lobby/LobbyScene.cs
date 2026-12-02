using UnityEngine;
using Kiva.Core;
using Kiva.Workshop;

namespace Kiva.Lobby
{
    public sealed class LobbyScene : MonoBehaviour
    {
        async Awaitable Start()
        {
            await GameAssets.WhenReadyAsync();
            if (!this) return;
            GameSettings.Current.Apply();
            AudioManager.Instance.PlayLobby();
            GameSettings.Current.ApplyDisplay();
            UIManager.Instance.Show<LobbyUI>(this, ui => ui.Bind(Play));
        }

        void Play(LevelDefinition level)
        {
            if (!enabled || !level) return;
            if (UIManager.Instance.LoadScene(level.Scene, level.Title)) enabled = false;
        }
    }
}
