using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CapsuleArena.UI
{
    /// <summary>
    /// Fade de pantalla entre paneles / escenas de menú (DontDestroyOnLoad).
    /// - Cambio de panel: negro 0.2s → swap → transparente 0.4s
    /// - Login → MainMenu: fade out 0.2s, carga escena, fade in 0.4s
    /// </summary>
    public sealed class PanelTransitionController : MonoBehaviour
    {
        public static PanelTransitionController Instance { get; private set; }

        [SerializeField] private float fadeOutSeconds = 0.2f;
        [SerializeField] private float fadeInSeconds = 0.4f;
        [SerializeField] private int sortingOrder = 9000;

        private CanvasGroup _group;
        private bool _busy;
        private Coroutine _routine;
        private bool _pendingSceneFadeIn;

        public bool IsBusy => _busy;

        public static PanelTransitionController EnsureInstance()
        {
            if (Instance != null)
            {
                Instance.EnsureOverlay();
                return Instance;
            }

            // Solo reutilizar un GO dedicado. UIController es raíz y no debe DDOL.
            var all = FindObjectsByType<PanelTransitionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                if (c == null || !IsDedicatedRoot(c))
                    continue;

                Instance = c;
                DontDestroyOnLoad(c.gameObject);
                c.EnsureOverlay();
                return c;
            }

            var go = new GameObject("PanelTransitionController");
            DontDestroyOnLoad(go);
            return go.AddComponent<PanelTransitionController>();
        }

        private void Awake()
        {
            // Si ya hay un DDOL activo, este (p.ej. en UIController) sobra.
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            // UIController es un GO raíz: si hacemos DDOL de este objeto,
            // PanelPreMatch (en el Canvas) se destruye al cambiar de escena
            // y Open() falla con panelRoot null.
            if (!IsDedicatedRoot(this))
            {
                var go = new GameObject("PanelTransitionController");
                DontDestroyOnLoad(go);
                var migrated = go.AddComponent<PanelTransitionController>();
                migrated.fadeOutSeconds = fadeOutSeconds;
                migrated.fadeInSeconds = fadeInSeconds;
                migrated.sortingOrder = sortingOrder;
                Instance = migrated;
                migrated.EnsureOverlay();
                Destroy(this);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureOverlay();
            if (!_pendingSceneFadeIn)
                SetAlpha(0f);
        }

        private static bool IsDedicatedRoot(PanelTransitionController c)
        {
            return c != null
                   && c.transform.parent == null
                   && c.gameObject.name == "PanelTransitionController";
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Transition(Action midChange)
        {
            if (_busy)
                return;

            EnsureOverlay();
            _routine = StartCoroutine(RunTransition(midChange));
        }

        /// <summary>
        /// Fade a negro y luego ejecuta la acción (p.ej. LoadScene). Deja la pantalla negra.
        /// </summary>
        public void FadeOutThen(Action onBlack)
        {
            EnsureOverlay();
            if (_busy)
            {
                SetAlpha(1f);
                _pendingSceneFadeIn = true;
                onBlack?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunFadeOutThen(onBlack));
        }

        public void FadeInFromBlack(Action preparePanel = null)
        {
            EnsureOverlay();
            if (_busy)
                return;

            _routine = StartCoroutine(RunFadeInOnly(preparePanel));
        }

        /// <summary>
        /// Al entrar en MainMenu: fade-in desde negro (0.4s).
        /// </summary>
        public void ConsumePendingSceneFadeIn()
        {
            EnsureOverlay();
            _pendingSceneFadeIn = false;
            FadeInFromBlack();
        }

        private IEnumerator RunTransition(Action midChange)
        {
            _busy = true;
            SetBlocksRaycasts(true);

            yield return FadeTo(1f, Mathf.Max(0.01f, fadeOutSeconds));

            try
            {
                midChange?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            yield return null;
            yield return FadeTo(0f, Mathf.Max(0.01f, fadeInSeconds));

            SetBlocksRaycasts(false);
            _busy = false;
            _routine = null;
        }

        private IEnumerator RunFadeOutThen(Action onBlack)
        {
            _busy = true;
            SetBlocksRaycasts(true);
            yield return FadeTo(1f, Mathf.Max(0.01f, fadeOutSeconds));

            _pendingSceneFadeIn = true;

            try
            {
                onBlack?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            _busy = false;
            _routine = null;
        }

        private IEnumerator RunFadeInOnly(Action preparePanel)
        {
            _busy = true;
            SetBlocksRaycasts(true);
            SetAlpha(1f);
            _pendingSceneFadeIn = false;

            try
            {
                preparePanel?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            yield return null;
            yield return FadeTo(0f, Mathf.Max(0.01f, fadeInSeconds));

            SetBlocksRaycasts(false);
            _busy = false;
            _routine = null;
        }

        private IEnumerator FadeTo(float targetAlpha, float duration)
        {
            float start = _group != null ? _group.alpha : 0f;
            if (duration <= 0.001f)
            {
                SetAlpha(targetAlpha);
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                u = u * u * (3f - 2f * u);
                SetAlpha(Mathf.Lerp(start, targetAlpha, u));
                yield return null;
            }

            SetAlpha(targetAlpha);
        }

        private void EnsureOverlay()
        {
            if (_group != null)
                return;

            var root = new GameObject("PanelFadeOverlay");
            DontDestroyOnLoad(root);

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            root.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            root.AddComponent<GraphicRaycaster>();

            var imageGo = new GameObject("Black");
            imageGo.transform.SetParent(root.transform, false);

            var rt = imageGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var image = imageGo.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = true;

            _group = imageGo.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        private void SetAlpha(float alpha)
        {
            if (_group == null)
                return;
            _group.alpha = Mathf.Clamp01(alpha);
        }

        private void SetBlocksRaycasts(bool block)
        {
            if (_group == null)
                return;
            _group.blocksRaycasts = block;
            _group.interactable = block;
        }
    }
}
