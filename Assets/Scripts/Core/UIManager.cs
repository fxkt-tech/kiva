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
        const float FadeSeconds = .28f, MaxScreenWait = 1.5f;
        static readonly Color FadeColor = new Color32(11, 13, 26, 255);

        public static UIManager Instance { get; private set; }
        readonly ScreenStack stack = new ScreenStack();
        EventSystem events;
        InputAction cancel, rightBack;
        IScreen rightClickOrigin;
        Scene owner;
        SceneUI root;
        Coroutine loading;
        CanvasGroup fade;

        public bool Transitioning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!Instance) Instantiate(Resources.Load<GameObject>("UI/UIManager"));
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
        }

        CanvasGroup CreateFade()
        {
            var layer = new GameObject("Scene Fade", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            layer.transform.SetParent(transform, false);
            var canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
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

        // Replace the scene's screens with the prefab at Resources/UI/<T>.
        public void Show<T>(MonoBehaviour entry, Action<T> bind, Action<string> failed = null) where T : SceneUI
        {
            ClearScreens();
            owner = entry.gameObject.scene;
            loading = StartCoroutine(Load(entry, owner, bind, failed));
        }

        IEnumerator Load<T>(MonoBehaviour entry, Scene scene, Action<T> bind, Action<string> failed) where T : SceneUI
        {
            string path = "UI/" + typeof(T).Name;
            var request = Resources.LoadAsync<GameObject>(path);
            yield return request;
            loading = null;
            if (!entry || !entry.isActiveAndEnabled || owner != scene || !scene.isLoaded) yield break;
            var prefab = request.asset as GameObject;
            if (!prefab || !prefab.TryGetComponent<T>(out var template))
            {
                string message = $"Resources/{path} 缺少 {typeof(T).Name} 组件，界面无法打开。";
                Debug.LogError(message);
                failed?.Invoke(message);
                yield break;
            }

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
            if (loading != null) StopCoroutine(loading);
            loading = null;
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

        public bool LoadScene(SceneReference scene)
        {
            int index = scene != null ? scene.BuildIndex : -1;
            if (index < 0)
            {
                Debug.LogError($"无法切换到 {scene}：场景不在构建列表里。");
                return false;
            }
            return LoadScene(index);
        }

        // Fade out, swap scenes, wait for the new scene's screen, then fade back in.
        public bool LoadScene(int buildIndex)
        {
            if (Transitioning) return false;
            StartCoroutine(Transition(buildIndex));
            return true;
        }

        IEnumerator Transition(int buildIndex)
        {
            Transitioning = true;
            bool navigation = events.sendNavigationEvents;
            events.sendNavigationEvents = false;
            if (events.currentSelectedGameObject) events.SetSelectedGameObject(null);
            fade.blocksRaycasts = true;
            yield return Fade(1);

            ClearScreens();
            var operation = SceneManager.LoadSceneAsync(buildIndex);
            while (operation != null && !operation.isDone) yield return null;
            // Start runs on the first frame of the new scene and usually asks for its screen.
            yield return null;
            float giveUp = Time.unscaledTime + MaxScreenWait;
            while (loading != null && Time.unscaledTime < giveUp) yield return null;

            events.sendNavigationEvents = navigation;
            yield return Fade(0);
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
