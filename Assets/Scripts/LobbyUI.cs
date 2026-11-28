using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyUI : SceneUI
{
    [SerializeField] Button mode;
    [SerializeField] GameObject modeRail;
    [SerializeField] CanvasGroup home;
    [SerializeField] LobbyLevelSelection selectionPrefab;
    [SerializeField] Button gear;
    [SerializeField] SettingsPanel settingsPrefab;
    LobbyLevelSelection selection;
    SettingsPanel settings;
    bool choosing;
    Action<int> play;

    public void Bind(Action<int> onPlay)
    {
        play = onPlay;
        mode.onClick.AddListener(OpenLevels);
        gear.onClick.AddListener(OpenSettings);
        NightUi.Focus(mode);
    }

    void OpenLevels()
    {
        if (!home.interactable) return;
        if (!selection)
        {
            selection = Instantiate(selectionPrefab, transform, false);
            selection.Bind(Back, PlayLevel);
        }
        ShowHome(false);
        choosing = true;
        selection.Show(true, (RectTransform)mode.transform);
    }

    public override void Back()
    {
        if (settings && settings.isActiveAndEnabled)
        {
            settings.Back();
            return;
        }
        if (!choosing) return;
        choosing = false;
        selection.Show(false, (RectTransform)mode.transform, () =>
        {
            ShowHome(true);
            NightUi.Focus(mode);
        });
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

    void ShowHome(bool visible)
    {
        home.interactable = home.blocksRaycasts = visible;
        modeRail.SetActive(visible);
    }

    void PlayLevel(int sceneIndex)
    {
        if (isActiveAndEnabled && choosing) play(sceneIndex);
    }
}
