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
        LobbyLevelSelection selection;
        SettingsPanel settings;
        bool choosing;
        Action<LevelDefinition> play;

        public void Bind(Action<LevelDefinition> onPlay)
        {
            play = onPlay;
            NightUi.BindClick(mode, OpenLevels);
            NightUi.BindClick(gear, OpenSettings);
            NightUi.BindClick(modules, OpenModules);
            NightUi.BindClick(mechs, OpenMech);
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
            ShowHome(true);
            NightUi.Focus(mode);
        }

        void OpenLevels()
        {
            if (!home.interactable) return;
            if (!selection)
            {
                selection = Instantiate(selectionPrefab, transform, false);
                selection.Bind(CloseLevels, PlayLevel);
            }
            ShowHome(false);
            choosing = true;
            selection.Show(true);
        }

        void CloseLevels()
        {
            if (!choosing) return;
            choosing = false;
            selection.Show(false, () =>
            {
                ShowHome(true);
                NightUi.Focus(mode);
            });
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
            if (!settings) settings = Instantiate(settingsPrefab, transform, false);
            ShowHome(false);
            settings.Open(() =>
            {
                settings.Close();
                ShowHome(true);
                NightUi.Focus(gear);
            });
        }

        void OpenModules()
        {
            if (!home.interactable) return;
            var profiles = GameAssets.GetAll<MechDefinition>("Mechs").Prepend(currentMech).Where(m => m).Distinct().ToArray();
            ShowHome(false);
            LobbyModulePage.OpenList(transform, moduleCatalog, profiles, lobbyGlyphs, () =>
            {
                ShowHome(true);
                NightUi.Focus(modules);
            });
        }

        void OpenMech()
        {
            if (!home.interactable || !currentMech) return;
            ShowHome(false);
            var mech = MechDefinition.Playable ?? currentMech;
            var choices = GameAssets.GetAll<MechDefinition>("Mechs").Prepend(currentMech)
                .Where(item => item && (item == mech || item.HasCharacterModel)).Distinct().ToArray();
            LobbyMechPage.Open(transform, mech, lobbyGlyphs, () =>
            {
                ShowHome(true);
                NightUi.Focus(mechs);
            }, choices, selected =>
            {
                GameSettings.Current.activeMech = selected == currentMech ? null : selected.name;
                GameSettings.Current.Save();
            });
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
            if (isActiveAndEnabled && choosing) play(level);
        }
    }
}
