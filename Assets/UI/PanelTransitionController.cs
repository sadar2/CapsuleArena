using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CapsuleArena.UI
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador global de transiciones visuales mediante fundidos a negro (Fade In / Fade Out)
    /// entre paneles del menÃº principal y durante la carga de escenas (DontDestroyOnLoad).
    /// Evita parpadeos o saltos bruscos en pantalla al cambiar de estado:
    /// - ConmutaciÃ³n de paneles: Fade Out a negro (0.2s) â†’ intercambio de objetos â†’ Fade In a transparente (0.4s).
    /// - TransiciÃ³n entre escenas (Login â†’ MainMenu): Fade Out a negro, carga la escena con pantalla oscura,
    ///   y realiza Fade In al completar la preparaciÃ³n.
    /// - Bloquea raycasts de interfaz (blocksRaycasts = true) durante el fundido para prevenir dobles clics accidentales.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Singleton persistente alojado en el GameObject dedicado "PanelTransitionController" (DontDestroyOnLoad).
    /// Construye su propio Canvas de pantalla completa con orden de prioridad sortingOrder = 9000.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - fadeOutSeconds: DuraciÃ³n del fundido a negro (0.2s por defecto).
    /// - fadeInSeconds: DuraciÃ³n de la reapertura desde negro (0.4s por defecto).
    /// - sortingOrder: Orden de renderizado del Canvas de overlay (9000).
    /// =================================================================================================
    /// </summary>
    public sealed class PanelTransitionController : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente.</summary>
        public static PanelTransitionController Instance { get; private set; }

        [Tooltip("DuraciÃ³n en segundos del fundido a negro.")]
        [SerializeField] private float fadeOutSeconds = 0.2f;

        [Tooltip("DuraciÃ³n en segundos del fundido desde negro a transparente.")]
        [SerializeField] private float fadeInSeconds = 0.4f;

        [Tooltip("Capa de ordenaciÃ³n del Canvas para situarse por encima de toda la UI.")]
        [SerializeField] private int sortingOrder = 9000;

        private CanvasGroup _group;
        private bool _busy;
        private Coroutine _routine;
        private bool _pendingSceneFadeIn;

        /// <summary>Indica si se estÃ¡ ejecutando una transiciÃ³n de fundido actualmente.</summary>
        public bool IsBusy => _busy;

        /// <summary>
        /// Garantiza la existencia del singleton en la escena, asegurando un GameObject dedicado con DontDestroyOnLoad.
        /// </summary>
        public static PanelTransitionController EnsureInstance()
        {
            if (Instance != null)
            {
                Instance.EnsureOverlay();
                return Instance;
            }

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
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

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

        /// <summary>
        /// Ejecuta una transiciÃ³n completa: fundido a negro, ejecuciÃ³n de la acciÃ³n intermedia, y fundido a transparente.
        /// </summary>
        /// <param name="midChange">AcciÃ³n ejecutada mientras la pantalla estÃ¡ completamente negra.</param>
        public void Transition(Action midChange)
        {
            if (_busy)
                return;

            EnsureOverlay();
            _routine = StartCoroutine(RunTransition(midChange));
        }

        /// <summary>
        /// Realiza fundido a negro y ejecuta una acciÃ³n (como LoadScene), manteniendo la pantalla negra.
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

        /// <summary>
        /// Restaura la visibilidad con fundido desde negro a transparente.
        /// </summary>
        public void FadeInFromBlack(Action preparePanel = null)
        {
            EnsureOverlay();
            if (_busy)
                return;

            _routine = StartCoroutine(RunFadeInOnly(preparePanel));
        }

        /// <summary>
        /// Consume una transiciÃ³n pendiente de escena y realiza fundido desde negro.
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