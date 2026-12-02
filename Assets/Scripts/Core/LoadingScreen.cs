using UnityEngine;
using UnityEngine.UI;
using Kiva.UI;

namespace Kiva.Core
{
    // The page drawn over the scene fade while a scene loads: key art across the screen, a paper
    // band along the bottom carrying the destination and the stage, and the progress rail sitting
    // on the seam between them.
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
        const float BandHeight = 120f, Margin = 48f, RailHeight = 4f;
        static readonly Color BandTint = new Color32(246, 246, 242, 255);
        static readonly Color RailTint = new Color32(214, 211, 204, 255);
        static readonly Color StageInk = new Color32(122, 124, 120, 255);
        static readonly string[] Arts = { "Loading/KeyArt1", "Loading/KeyArt2", "Loading/KeyArt3" };

        CanvasGroup group;
        RawImage picture;
        RectTransform fill;
        Text title, stage, percent;
        float scene, content, shown, held;
        int whole;
        bool finished;

        // True until the page has both finished its work and shown the player the whole sweep.
        // A scene that loads in three frames still sees the bar travel before it is cut away.
        public bool Holding => !finished || shown < 1f || held < MinShowSeconds;

        public static LoadingScreen Create(Transform parent)
        {
            var root = new GameObject("Loading Screen", typeof(RectTransform), typeof(CanvasGroup))
                .GetComponent<RectTransform>();
            root.SetParent(parent, false);
            Stretch(root);

            var screen = root.gameObject.AddComponent<LoadingScreen>();
            screen.group = root.GetComponent<CanvasGroup>();
            screen.group.alpha = 0f;
            screen.group.interactable = screen.group.blocksRaycasts = false;

            screen.picture = Fill(root);
            var band = Band(root);
            var rail = Rail(band);
            screen.fill = RailFill(rail);
            screen.title = NightUi.Label(band, "载入中", Margin, 30, 820f, 44f, 34, NightUi.Ink,
                NightUi.Display, TextAnchor.MiddleLeft);
            screen.title.gameObject.name = "Title";
            screen.stage = NightUi.Label(band, "正在载入关卡", Margin, 76f, 820f, 24f, 15, StageInk,
                NightUi.Body, TextAnchor.MiddleLeft);
            screen.stage.gameObject.name = "Stage";
            screen.percent = Percent(root);

            screen.gameObject.SetActive(false);
            screen.enabled = false;
            return screen;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // The key art covers the whole screen, so it never crops the subject or stretches.
        static RawImage Fill(Transform parent)
        {
            var image = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent, false);
            Stretch((RectTransform)image.transform);
            image.raycastTarget = false;
            return image;
        }

        // A paper strip along the bottom; the rail takes its top edge, so the seam is the progress.
        static RectTransform Band(Transform parent)
        {
            var shape = new GameObject("Band", typeof(RectTransform), typeof(Image));
            shape.transform.SetParent(parent, false);
            var rect = (RectTransform)shape.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, BandHeight);
            var image = shape.GetComponent<Image>();
            image.color = BandTint;
            image.raycastTarget = false;
            return rect;
        }

        static RectTransform Rail(Transform parent)
        {
            var shape = new GameObject("Rail", typeof(RectTransform), typeof(Image));
            shape.transform.SetParent(parent, false);
            var rect = (RectTransform)shape.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.offsetMin = new Vector2(0f, -RailHeight);
            rect.offsetMax = Vector2.zero;
            var image = shape.GetComponent<Image>();
            image.color = RailTint;
            image.raycastTarget = false;
            return rect;
        }

        static RectTransform RailFill(Transform rail)
        {
            var shape = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            shape.transform.SetParent(rail, false);
            var rect = (RectTransform)shape.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = shape.GetComponent<Image>();
            image.color = NightUi.Yellow;
            image.raycastTarget = false;
            return rect;
        }

        // The number sits on the art just above the band, where the eye already is.
        static Text Percent(Transform parent)
        {
            var label = new GameObject("Percent", typeof(RectTransform), typeof(Text), typeof(Shadow));
            label.transform.SetParent(parent, false);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(Margin, BandHeight + 20f);
            rect.sizeDelta = new Vector2(320f, 72f);
            var text = label.GetComponent<Text>();
            text.font = NightUi.Display;
            text.fontSize = 64;
            text.color = Color.white;
            text.alignment = TextAnchor.LowerLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = label.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .55f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        // A random piece each time, so a run that changes scenes often does not repeat itself.
        // Only a Texture2D may reach a RawImage; any other shape trips the canvas renderer.
        static Texture2D Pick()
        {
            int start = Random.Range(0, Arts.Length);
            for (int i = 0; i < Arts.Length; i++)
            {
                string address = Arts[(start + i) % Arts.Length];
                if (GameAssets.Get<Object>(address) is Texture2D picture) return picture;
            }
            Debug.LogWarning($"加载页取不到大图，请检查 Addressables 地址：{string.Join("、", Arts)}");
            return null;
        }

        public void Open(string label)
        {
            title.text = string.IsNullOrEmpty(label) ? "载入中" : label;
            scene = content = shown = held = 0f;
            whole = -1;
            finished = false;
            Caption("正在载入关卡");
            Show(0f);
            var picked = Pick();
            picture.texture = picked;
            picture.enabled = picked;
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
            Show(shown);
            held += Time.unscaledDeltaTime;
        }

        void Show(float value)
        {
            fill.anchorMax = new Vector2(value, 1f);
            int count = Mathf.RoundToInt(value * 100f);
            if (count == whole) return;
            whole = count;
            percent.text = count + "%";
        }

        void Caption(string text)
        {
            if (stage.text != text) stage.text = text;
        }
    }
}
