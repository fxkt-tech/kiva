using System;
using UnityEngine;

namespace Kiva.Core
{
    // Everything a pause touches outside the level: time, audio, cursor and gameplay input.
    // A level calls BeginSession when play starts and EndSession when it stops.
    public static class PauseService
    {
        static float resumeScale = 1;

        public static bool Paused { get; private set; }
        public static bool InSession { get; private set; }
        public static event Action<bool> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            resumeScale = 1;
            Paused = InSession = false;
            Changed = null;
        }

        public static void BeginSession()
        {
            InSession = true;
            SetPaused(false);
        }

        // Returns whether the paused state changed. Applying the current state again still
        // re-asserts the cursor, audio and input, so a level can call it after loading.
        public static bool SetPaused(bool value)
        {
            bool changed = value != Paused;
            if (value && !Paused)
            {
                // Remember the speed the editor tools may have set, not just 1.
                resumeScale = Time.timeScale;
                Time.timeScale = 0;
            }
            if (!value && Paused) Time.timeScale = resumeScale;
            Paused = value;
            AudioListener.pause = value;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
            GameInput.SetGameplayEnabled(!value);
            if (changed) Changed?.Invoke(value);
            return changed;
        }

        public static void EndSession()
        {
            AudioListener.pause = false;
            if (Paused)
            {
                Time.timeScale = resumeScale;
                Paused = false;
            }
            InSession = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameInput.SetGameplayEnabled(false);
        }
    }
}
