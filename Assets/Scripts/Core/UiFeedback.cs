using System;
using UnityEngine;

namespace Kiva.Core
{
    // UI code reports what happened; AudioManager decides what it sounds like.
    public static class UiFeedback
    {
        public static event Action Clicked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clicked = null;

        public static void Click() => Clicked?.Invoke();
    }
}
