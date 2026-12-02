using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;

namespace Kiva.Core
{
    // The page drawn over the scene fade while a scene loads: where the player is going, a rail
    // that fills with the work actually done, and a line naming the stage that work belongs to.
    //
    // It lives under the fade layer so one CanvasGroup fades the shade and the page together, and
    // it is built in code because it must exist before any scene does.
    public sealed class LoadingScreen : MonoBehaviour
    {
        // The rail never sweeps faster than a full bar in BarSeconds. Unity reports a scene load
        // in a few coarse steps, and easing toward them reads as motion instead of as jumps.
        const float BarSeconds = .45f, MinShowSeconds = .45f;
        // How much of the rail each part of the transition owns. Preparing the new screen's
        // content is usually the longer half, so it takes the larger share once the scene lands.
        const float LeaveShare = .05f, SceneShare = .60f, ContentShare = .30f;
        const float BoxWidth = 560f, BoxHeight = 114f;
        static readonly Color RailTint = new Color32(39, 40, 40, 255);
        static readonly Color StageInk = new Color32(150, 154, 168, 255);

        CanvasGroup group;
        RectTransform fill;
        Text title, stage;
        float scene, content, shown, held;
        bool finished;

        // True until the page has both finished its work and shown the player the whole sweep.
        // A scene that loads in three frames still sees the bar travel before it is cut away.
        public bool Holding => !finished || shown < 1f || held < MinShowSeconds;

        public static LoadingScreen Create(Transform parent)
        {
            var root = new GameObject("Loading Screen", typeof(RectTransform), typeof(CanvasGroup))
                .GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            // Centred on the screen; NightUi.Place then lays the children out from its top-left.
            var box = NightUi.Place(root, "Page", 0, 0, BoxWidth, BoxHeight);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, .5f);
            box.anchoredPosition = Vector2.zero;

            var screen = root.gameObject.AddComponent<LoadingScreen>();
            screen.group = root.GetComponent<CanvasGroup>();
            screen.group.alpha = 0f;
            screen.group.interactable = screen.group.blocksRaycasts = false;

            screen.title = NightUi.Label(box, "载入中", 0, 0, BoxWidth, 52, 38, NightUi.Paper,
                NightUi.Display, TextAnchor.MiddleCenter);
            screen.title.gameObject.name = "Title";

            var rail = NightUi.Panel(box, "Rail", 0, 74, BoxWidth, 2, RailTint);
            screen.fill = NightUi.Panel(rail.transform, "Fill", 0, 0, 0, 2, NightUi.Yellow).rectTransform;
            screen.fill.anchorMin = new Vector2(0, 0);
            screen.fill.anchorMax = new Vector2(0, 1);
            screen.fill.offsetMin = screen.fill.offsetMax = Vector2.zero;

            screen.stage = NightUi.Label(box, "正在载入关卡", 0, 90, BoxWidth, 24, 14, StageInk,
                NightUi.Body, TextAnchor.MiddleCenter);
            screen.stage.gameObject.name = "Stage";

            screen.gameObject.SetActive(false);
            screen.enabled = false;
            return screen;
        }

        public void Open(string label)
        {
            title.text = string.IsNullOrEmpty(label) ? "载入中" : label;
            scene = content = shown = held = 0f;
            finished = false;
            Caption("正在载入关卡");
            fill.anchorMax = new Vector2(0f, 1f);
            group.alpha = 1f;
            gameObject.SetActive(true);
            enabled = true;
        }

        // LoadSceneAsync.progress stops at .9 until the scene activates, so that is the full scene.
        public void SetScene(float value)
        {
            scene = Mathf.Max(scene, Mathf.Clamp01(value / .9f));
        }

        // A prepare step reports how much of what it set out to load has arrived; never backwards.
        public void SetContent(float value)
        {
            content = Mathf.Max(content, Mathf.Clamp01(value));
            Caption("正在准备资源");
        }

        // Everything the transition was waiting for is done; the rail may now reach its end.
        public void Finish() => finished = true;

        public void Close()
        {
            group.alpha = 0f;
            gameObject.SetActive(false);
            enabled = false;
        }

        void Update()
        {
            if (finished) Caption("即将完成");
            float target = finished ? 1f : LeaveShare + SceneShare * scene + ContentShare * content;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / BarSeconds);
            fill.anchorMax = new Vector2(shown, 1f);
            held += Time.unscaledDeltaTime;
        }

        void Caption(string text)
        {
            if (stage.text != text) stage.text = text;
        }
    }
}
