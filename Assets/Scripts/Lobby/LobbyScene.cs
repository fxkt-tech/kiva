using UnityEngine;
using UnityEngine.SceneManagement;
using Kiva.Core;

namespace Kiva.Lobby
{
    public sealed class LobbyScene : MonoBehaviour
    {
        void Start()
        {
            GameSettings.Current.Apply();
            AudioManager.Instance.PlayLobby();
            GameSettings.Current.ApplyDisplay();
            UIManager.Instance.Show<LobbyUI>(this, ui => ui.Bind(Play));
        }

        void Play(int sceneIndex)
        {
            if (!enabled) return;
            enabled = false;
            UIManager.Instance.Release(gameObject.scene);
            SceneManager.LoadSceneAsync(sceneIndex);
        }
    }
}
