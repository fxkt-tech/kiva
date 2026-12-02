using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kiva.Core
{
    // Owns the one EventSystem, the screen stack that receives cancel, and scene changes.
    [RequireComponent(typeof(EventSystem), typeof(InputSystemUIInputModule))]
    public sealed class UIManager : MonoBehaviour
    {
        // The screen wait also covers assets the scene asks to load first (a character, say).
        const float FadeSeconds = .28f, MaxScreenWait = 20f;
        static readonly Color FadeColor = new Color32(11, 13, 26, 255);

        public static UIManager Instance { get; private set; }
        readonly ScreenStack stack = new ScreenStack();
        EventSystem events;
        InputAction cancel, rightBack;
        IScreen rightClickOrigin;
        Scene owner;
        SceneUI root;
        int request;
        bool loading;
        CanvasGroup fade;
        LoadingScreen progress;

        public bool Transitioning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => Instance = null;

        // Called by GameAssets once the startup content is loaded.
        internal static void Spawn()
        {
            if (!Instance) Instantiate(GameAssets.Get<GameObject>("UI/UIManager"));
        }

        void Awake()
        {
            if (Instance && Instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            events = GetComponent<EventSystem>();
            cancel = GetComponent<InputSystemUIInputModule>().cancel.action;
            cancel.performed += Back;
            rightBack = new InputAction("MenuBack", InputActionType.Button, "<Mouse>/rightButton", interactions: "press(behavior=1)");
            rightBack.started += BeginRightClick;
            rightBack.performed += EndRightClick;
            rightBack.Enable();
            SceneManager.sceneUnloaded += Release;
            fade = CreateFade();
            // A child of the fade layer, so one CanvasGroup fades the shade and the page together.
            progress = LoadingScreen.Create(fade.transform);
        }

        CanvasGroup CreateFade()
        {
            var layer = new GameObject("Scene Fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup));
            layer.transform.SetParent(transform, false);
            var canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            // The same scale the lobby and pause screens use, so the loading page keeps its size.
            var scaler = layer.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image));
            shade.transform.SetParent(layer.transform, false);
            var rect = (RectTransform)shade.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            shade.GetComponent<Image>().color = FadeColor;
            var group = layer.GetComponent<CanvasGroup>();
            group.alpha = 0;
            group.interactable = group.blocksRaycasts = false;
            return group;
        }

        // Replace the scene's screens with the prefab at address UI/<T>. Prepare, when given,
        // loads what the screen needs first; a scene change keeps the screen faded until both are done.
        public void Show<T>(MonoBehaviour entry, Action<T> bind, Action<string> failed = null,
            Func<Awaitable> prepare = null) where T : SceneUI
        {
            ClearScreens();
            owner = entry.gameObject.scene;
            loading = true;
            _ = LoadAsync(++request, entry, owner, bind, failed, prepare);
        }

        async Awaitable LoadAsync<T>(int id, MonoBehaviour entry, Scene scene, Action<T> bind, Action<string> failed,
            Func<Awaitable> prepare) where T : SceneUI
        {
            string address = "UI/" + typeof(T).Name;
            string message = null;
            try
            {
                if (prepare != null) await prepare();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                message = $"{typeof(T).Name} 的资源加载失败：{e.Message}";
            }
            if (id != request) return;
            loading = false;
            if (!entry || !entry.isActiveAndEnabled || owner != scene || !scene.isLoaded) return;
            var prefab = GameAssets.Get<GameObject>(address);
            if (message == null && (!prefab || !prefab.TryGetComponent<T>(out _)))
                message = $"Addressables 地址 {address} 缺少 {typeof(T).Name} 组件，界面无法打开。";
            if (message != null)
            {
                Debug.LogError(message);
                failed?.Invoke(message);
                return;
            }
            var template = prefab.GetComponent<T>();

            var view = Instantiate(template, new InstantiateParameters { scene = scene });
            root = view;
            stack.Push(view);
            bind(view);
        }

        // Overlays call Push when they open and Remove when they close.
        public void Push(IScreen screen) => stack.Push(screen);
        public void Remove(IScreen screen) => stack.Remove(screen);
        public bool IsTop(IScreen screen) => stack.Top == screen;

        void Back(InputAction.CallbackContext context) => Cancel();

        void BeginRightClick(InputAction.CallbackContext context)
        {
            var screen = stack.Top;
            rightClickOrigin = screen != root && !Transitioning ? screen : null;
        }

        void EndRightClick(InputAction.CallbackContext context)
        {
            // Resume on release, after the gameplay action bound to the same button has ended.
            if (rightClickOrigin != null && rightClickOrigin == stack.Top) Cancel();
            rightClickOrigin = null;
        }

        // What the cancel button does: close the topmost open screen. False when nothing took it.
        public bool Cancel() => !Transitioning && stack.Back();

        public void Release(Scene scene)
        {
            if (owner == scene) ClearScreens();
        }

        void ClearScreens()
        {
            rightClickOrigin = null;
            request++;
            loading = false;
            if (events.currentSelectedGameObject) events.SetSelectedGameObject(null);
            stack.Clear();
            if (root)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            root = null;
            owner = default;
        }

        public bool LoadScene(SceneReference scene, string title = null)
        {
            int index = scene != null ? scene.BuildIndex : -1;
            if (index < 0)
            {
                Debug.LogError($"无法切换到 {scene}：场景不在构建列表里。");
                return false;
            }
            return LoadScene(index, title);
        }

        // Fade out, swap scenes, wait for the new scene's screen, then fade back in.
        public bool LoadScene(int buildIndex, string title = null)
        {
            if (Transitioning) return false;
            StartCoroutine(Transition(buildIndex, title));
            return true;
        }

        // Screens report their prepare step here so the loading page can show its real progress.
        public void SetLoadingContent(float value)
        {
            if (Transitioning && progress) progress.SetContent(value);
        }

        IEnumerator Transition(int buildIndex, string title)
        {
            Transitioning = true;
            bool navigation = events.sendNavigationEvents;
            events.sendNavigationEvents = false;
            if (events.currentSelectedGameObject) events.SetSelectedGameObject(null);
            fade.blocksRaycasts = true;
            progress.Open(title);
            yield return Fade(1);

            ClearScreens();
            var operation = SceneManager.LoadSceneAsync(buildIndex);
            while (operation != null && !operation.isDone)
            {
                progress.SetScene(operation.progress);
                yield return null;
            }
            progress.SetScene(1f);
            // Start runs on the first frame of the new scene and usually asks for its screen.
            yield return null;
            float giveUp = Time.unscaledTime + MaxScreenWait;
            while (loading && Time.unscaledTime < giveUp) yield return null;

            progress.Finish();
            while (progress.Holding) yield return null;

            events.sendNavigationEvents = navigation;
            yield return Fade(0);
            progress.Close();
            fade.blocksRaycasts = false;
            Transitioning = false;
        }

        IEnumerator Fade(float target)
        {
            while (!Mathf.Approximately(fade.alpha, target))
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, target, Time.unscaledDeltaTime / FadeSeconds);
                yield return null;
            }
            fade.alpha = target;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            cancel.performed -= Back;
            rightBack.Dispose();
            SceneManager.sceneUnloaded -= Release;
            Instance = null;
        }
    }
}
