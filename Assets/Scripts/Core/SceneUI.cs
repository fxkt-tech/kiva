using UnityEngine;

namespace Kiva.Core
{
    // A screen that the cancel button can close. UIManager sends Back to the topmost open one.
    public abstract class SceneUI : MonoBehaviour, IScreen
    {
        public virtual bool IsOpen => this && isActiveAndEnabled;
        public abstract void Back();
    }
}
