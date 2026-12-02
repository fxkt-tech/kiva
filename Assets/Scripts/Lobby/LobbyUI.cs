using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Kiva.Core;
using Kiva.UI;
using Kiva.Workshop;

namespace Kiva.Lobby
{
    // The lobby's root screen. Level selection and settings open above it on UIManager's stack,
    // so cancel reaches them first.
    public sealed class LobbyUI : SceneUI
    {
        [SerializeField] Button mode;
        [SerializeField] GameObject modeRail;
        [SerializeField] CanvasGroup home;
        [SerializeField] LobbyBackdrop backdrop;
        [SerializeField] LobbyLevelSelection selectionPrefab;
        [SerializeField] Button gear;
        [SerializeField] Dropdown music;
        [SerializeField] SettingsPanel settingsPrefab;
        [SerializeField] Button modules;
        [SerializeField] Button mechs;
        [SerializeField] MechDefinition currentMech;
        [SerializeField] Texture2D lobbyGlyphs;
        [SerializeField] ModuleDefinition[] moduleCatalog;
        Button origin;
        Action<LevelDefinition> play;
        // Which page sits above the home screen. Input to this screen is gated by home.interactable;
        // the level list additionally refuses a pick once this is no longer Levels.
        View view = View.Home;

        enum View { Home, Levels, Settings, Modules, Mech }

        public void Bind(Action<LevelDefinition> onPlay)
        {
            play = onPlay;
            NightUi.BindClick(mode, OpenLevels);
            NightUi.BindClick(gear, OpenSettings);
            NightUi.BindClick(modules, OpenModules);
            NightUi.BindClick(mechs, OpenMech);
            BindMusic();
            ShowHome(true);
            NightUi.Focus(mode);
        }

        // The dropdown picks among the lobby tracks the audio manager offers.
        void BindMusic()
        {
            var audio = AudioManager.Instance;
            music.ClearOptions();
            for (int i = 0; i < audio.TrackCount; i++)
                music.options.Add(new Dropdown.OptionData(audio.Title(i)));
            music.SetValueWithoutNotify(audio.SelectedTrack);
            music.RefreshShownValue();
            music.interactable = audio.TrackCount > 0;
            music.onValueChanged.AddListener(index =>
            {
                UiFeedback.Click();
                audio.SelectLobbyTrack(index);
            });
        }

        // Leaves the home screen for a page, remembering the button that opened it.
        void Enter(View page, Button from)
        {
            view = page;
            origin = from;
            ShowHome(false);
        }

        // Called once the page has finished closing: home comes back with focus on its button.
        void Leave()
        {
            view = View.Home;
            ShowHome(true);
            NightUi.Focus(origin);
        }

        void OpenLevels()
        {
            if (!home.interactable) return;
            Enter(View.Levels, mode);
            var page = Instantiate(selectionPrefab, transform, false);
            page.Open(Leave, PlayLevel);
        }

        public override void Back()
        {
            // The music dropdown is a uGUI popup outside the screen stack.
            if (music.GetComponentInChildren<Toggle>()) music.Hide();
            else OpenSettings();
        }

        void OpenSettings()
        {
            if (!home.interactable) return;
            Enter(View.Settings, gear);
            Instantiate(settingsPrefab, transform, false).Open(Leave);
        }

        void OpenModules()
        {
            if (!home.interactable) return;
            var profiles = GameAssets.GetAll<MechDefinition>("Mechs").Prepend(currentMech).Where(m => m).Distinct().ToArray();
            Enter(View.Modules, modules);
            LobbyModulePage.OpenList(transform, moduleCatalog, profiles, lobbyGlyphs, Leave);
        }

        void OpenMech()
        {
            if (!home.interactable || !currentMech) return;
            var mech = MechDefinition.Playable ?? currentMech;
            var choices = GameAssets.GetAll<MechDefinition>("Mechs").Prepend(currentMech)
                .Where(item => item && (item == mech || item.HasCharacterModel)).Distinct().ToArray();
            Enter(View.Mech, mechs);
            LobbyMechPage.Open(transform, mech, lobbyGlyphs, Leave, choices, SelectMech);
        }

        // Stored as a name so the choice survives without an asset reference in the settings file.
        void SelectMech(MechDefinition selected)
        {
            var settings = GameSettings.Current;
            settings.activeMech = selected == currentMech ? null : selected.name;
            settings.Save();
        }

        void ShowHome(bool visible)
        {
            home.interactable = home.blocksRaycasts = visible;
            modeRail.SetActive(visible);
            if (visible) backdrop.Show(MechDefinition.Playable ?? currentMech);
            else backdrop.gameObject.SetActive(false);
        }

        void PlayLevel(LevelDefinition level)
        {
            if (isActiveAndEnabled && view == View.Levels) play(level);
        }
    }
}
