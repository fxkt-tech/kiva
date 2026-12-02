using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Kiva.Lobby
{
    public sealed class LobbyBackdrop : MonoBehaviour
    {
        [SerializeField] RawImage valley, bridge, deck;
        [SerializeField] RectTransform portraitSlot;
        [SerializeField] Dropdown music;
        MechDefinition shown;
        ModuleModelView portrait;
        Vector2 offset, velocity, lastPointer, lastSize;
        int closedMusicChildren;
        bool pointerActive;

        void Awake() => closedMusicChildren = music.transform.childCount;

        internal void Show(MechDefinition mech)
        {
            if (mech && shown != mech)
            {
                if (portrait)
                {
                    portrait.gameObject.SetActive(false);
                    Destroy(portrait.gameObject);
                }
                shown = mech;
                var holder = new GameObject("出战角色", typeof(RectTransform), typeof(RawImage));
                var rect = (RectTransform)holder.transform;
                rect.SetParent(portraitSlot, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var image = holder.GetComponent<RawImage>();
                image.raycastTarget = false;
                image.color = Color.clear;
                portrait = holder.AddComponent<ModuleModelView>();
                _ = portrait.ShowAsync(mech, null, lobby: true);
            }
            gameObject.SetActive(true);
        }

        void OnEnable()
        {
            lastSize = Vector2.zero;
            offset = velocity = Vector2.zero;
            lastPointer = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            pointerActive = false;
        }

        void Update()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            float scale = Mathf.Min(size.x / 1920f, size.y / 1080f);
            if (lastSize != size)
            {
                lastSize = size;
                var art = new Vector2(valley.texture.width, valley.texture.height);
                var margin = new Vector2(40, 16) * scale;
                var cover = art * Mathf.Max((size.x + margin.x) / art.x, (size.y + margin.y) / art.y);
                valley.rectTransform.sizeDelta = bridge.rectTransform.sizeDelta = deck.rectTransform.sizeDelta = cover;
                portraitSlot.sizeDelta = size;
            }
            // uGUI parents its live playlist beside the inactive dropdown template.
            if (music.transform.childCount == closedMusicChildren)
            {
                var target = PointerTarget();
                offset = Vector2.SmoothDamp(offset, target, ref velocity, .105f, Mathf.Infinity, Time.unscaledDeltaTime);
            }
            valley.rectTransform.anchoredPosition = Vector2.Scale(offset, new Vector2(2, 1)) * scale;
            bridge.rectTransform.anchoredPosition = Vector2.Scale(offset, new Vector2(8, 3)) * scale;
            deck.rectTransform.anchoredPosition = Vector2.Scale(offset, new Vector2(18, 6)) * scale;
        }

        Vector2 PointerTarget()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Application.isFocused) return Vector2.zero;
            var p = mouse.position.ReadValue();
            if (p != lastPointer || mouse.leftButton.wasPressedThisFrame) pointerActive = true;
            lastPointer = p;
            var pad = Gamepad.current;
            if (Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                (pad != null && (pad.dpad.IsPressed() || pad.leftStick.ReadValue().sqrMagnitude > .09f ||
                                 pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame)))
                pointerActive = false;
            if (!pointerActive || p.x < 0 || p.y < 0 || p.x >= Screen.width || p.y >= Screen.height)
                return Vector2.zero;
            return new Vector2(2 * p.x / Screen.width - 1, 2 * p.y / Screen.height - 1);
        }
    }
}
