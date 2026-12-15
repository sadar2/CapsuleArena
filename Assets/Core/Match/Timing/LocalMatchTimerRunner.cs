using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Componente anfitriÃ³n y runner del servicio <see cref="MatchTimerService"/> para partidas locales:
    /// 1. Localiza el componente <see cref="LocalMatchClock"/> en el mismo GameObject o jerarquÃ­a.
    /// 2. Resuelve la duraciÃ³n del partido desde <see cref="MatchConfigStore.Current"/> (o <see cref="MatchConfigReceiver"/>).
    /// 3. Instancia el servicio de dominio <see cref="MatchTimerService"/> con la duraciÃ³n resuelta.
    /// 4. Lo expone mediante la propiedad <see cref="Service"/> para que otros sistemas (<see cref="Adapters.LocalMatchTimerGameStateAdapter"/>,
    ///    <see cref="Results.Runtime.MatchEndCoordinator"/>, etc.) se enganchen limpiamente.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" de la escena local ("Training2players").
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="localClock"/>: Referencia al reloj fÃ­sico MonoBehaviour.
    /// </summary>
    public sealed class LocalMatchTimerRunner : MonoBehaviour
    {
        /// <summary>Instancia del servicio de tiempo de partido inicializada.</summary>
        public MatchTimerService Service { get; private set; }

        [Header("References")]
        [Tooltip("Reloj local de partido IMatchClock.")]
        [SerializeField] private LocalMatchClock localClock;

        [Header("Debug")]
        [Tooltip("Si es true, busca automÃ¡ticamente el componente LocalMatchClock en este GameObject al arrancar.")]
        [SerializeField] private bool autoFindClockOnStart = true;

        /// <summary>
        /// Resuelve referencias, configura el reloj para usar tiempo no escalado e inicializa el servicio.
        /// </summary>
        private void Start()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[LocalMatchTimerRunner] Skip: sesión Netcode activa.", this);
                enabled = false;
                return;
            }

            Debug.Log("[LocalMatchTimerRunner] Start() called", this);

            if (localClock == null && autoFindClockOnStart)
                localClock = GetComponent<LocalMatchClock>();

            if (localClock == null)
            {
                Debug.LogError("[LocalMatchTimerRunner] LocalMatchClock reference missing.", this);
                enabled = false;
                return;
            }

            if (localClock != null)
                localClock.UseUnscaledTime = true;

            MatchConfig cfg = null;

            // MatchConfigStore es la fuente de verdad del launch; Receiver puede quedar stale (DDOL).
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
            {
                Debug.Log("[LocalMatchTimerRunner] Using MatchConfigStore.Current", this);
                cfg = MatchConfigStore.Current;
                if (MatchConfigReceiver.Instance != null)
                    MatchConfigReceiver.Instance.RefreshFromStore();
            }
            else if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
            {
                Debug.Log("[LocalMatchTimerRunner] Using MatchConfigReceiver.Instance.Config", this);
                cfg = MatchConfigReceiver.Instance.Config;
            }
            else
            {
                var receiver = FindFirstObjectByType<MatchConfigReceiver>();
                if (receiver != null && receiver.Config != null)
                {
                    Debug.Log("[LocalMatchTimerRunner] Using FindFirstObjectByType<MatchConfigReceiver>().Config", this);
                    cfg = receiver.Config;
                }
            }

            if (cfg == null)
            {
                Debug.LogWarning("[LocalMatchTimerRunner] No MatchConfig found. Using defaults.", this);
                cfg = new MatchConfig
                {
                    sessionType = SessionType.Local,
                    localMode = LocalMode.OneVsOne,
                    arenaScene = "Training2Players",
                    matchDurationMinutes = 2,
                    player1Input = PlayerInputType.KeyboardMouse,
                    player2Input = PlayerInputType.Gamepad
                };
            }

            int minutes = Mathf.Clamp(cfg.matchDurationMinutes, 2, 15);
            float durationSeconds = minutes * 60f;

            Service = new MatchTimerService();
            Service.Initialize(localClock, durationSeconds);

            Debug.Log($"[LocalMatchTimerRunner] Service initialized. Duration={minutes}min ({durationSeconds}s)", this);
        }

        /// <summary>
        /// Libera el servicio de tiempo al destruirse.
        /// </summary>
        private void OnDestroy()
        {
            Service?.Dispose();
        }
    }
}