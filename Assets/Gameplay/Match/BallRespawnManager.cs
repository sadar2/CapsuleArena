using UnityEngine;
using Unity.Netcode;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor responsable del posicionamiento, detecciÃ³n de lÃ­mites fuera de pista y respawn
    /// fÃ­sico de la pelota de juego tanto en partidas locales como multijugador online.
    /// Controla la selecciÃ³n de puntos de apariciÃ³n (spawns 1vs1 y 2vs2), anula velocidades inerciales
    /// acumuladas en el Rigidbody (<see cref="Rigidbody.linearVelocity"/>), reinicia el estado de peloteo
    /// mediante <see cref="BallController.ResetMatchState"/> y notifica al Host en red vÃ­a
    /// <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.ForcePublishBallState"/>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject gestor de partido o configurador de arena (ej. "MatchManager" o "BallRespawnManager")
    /// dentro de las escenas de juego "ArenaScene" / temas de estadio ("ArenaTheme_CastleChinesse", etc.).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="ballRb"/>: Referencia al Rigidbody del balÃ³n en escena.
    /// - <see cref="spawns1v1Root"/>: Transform contenedor con los puntos de saque para 1vs1.
    /// - <see cref="spawns2v2Root"/>: Transform contenedor con los puntos de saque para 2vs2.
    /// - Permite re-enlace dinÃ¡mico en tiempo de ejecuciÃ³n mediante <see cref="BindBall(Rigidbody)"/>.
    /// </summary>
    public class BallRespawnManager : MonoBehaviour
    {
        public static BallRespawnManager Instance { get; private set; }

        [Header("References")]
        [Tooltip("Rigidbody de la pelota a controlar y reposicionar.")]
        [SerializeField] private Rigidbody ballRb;

        [Header("Spawn Roots")]
        [Tooltip("Contenedor cuyos hijos representan los puntos de saque vÃ¡lidos en modo 1vs1.")]
        [SerializeField] private Transform spawns1v1Root;
        [Tooltip("Contenedor cuyos hijos representan los puntos de saque vÃ¡lidos en modo 2vs2.")]
        [SerializeField] private Transform spawns2v2Root;

        [Header("Settings")]
        [Tooltip("Evita elegir consecutivamente el mismo punto de apariciÃ³n si hay mÃ¡s de un spawn disponible.")]
        [SerializeField] private bool avoidImmediateRepeat = true;
        [Tooltip("LÃ­mite superior en el eje Y. Si la pelota supera esta altura, se considera fuera de lÃ­mites y se reubica.")]
        [SerializeField] private float maxHeight = 10f;
        [Tooltip("LÃ­mite inferior en el eje Y. Si la pelota cae por debajo de esta altura (abismo), se considera fuera y se reubica.")]
        [SerializeField] private float minHeight = -4f;
        [Tooltip("Intervalo mÃ­nimo de tiempo en segundos entre chequeos de fuera de lÃ­mites.")]
        [SerializeField] private float outOfBoundsCooldown = 0.6f;

        [Header("VFX")]
        [Tooltip("Prefab de Particle System nativo instanciado al aparecer o reaparecer la pelota (Stop Action = Destroy).")]
        [SerializeField] private GameObject respawnVfxPrefab;

        private Transform[] spawns;
        private int lastIndex = -1;
        private float _nextBoundsCheck;

        private bool _initialSpawnDone;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Obtiene la posición objetivo central de respawn/kickoff para efectos y partículas.
        /// </summary>
        public Vector3 GetKickoffPosition()
        {
            if (spawns != null && spawns.Length > 0 && spawns[0] != null)
                return spawns[0].position;

            if (spawns1v1Root != null && spawns1v1Root.childCount > 0)
                return spawns1v1Root.GetChild(0).position;

            if (spawns1v1Root != null)
                return spawns1v1Root.position;

            if (spawns2v2Root != null)
                return spawns2v2Root.position;

            return transform.position;
        }

        /// <summary>
        /// Inicializa los puntos de apariciÃ³n segÃºn el modo de partido activo en <see cref="MatchRuntime.Mode"/>
        /// y ejecuta el saque inicial en partidas locales si procede.
        /// </summary>
        private void Start()
        {
            CacheSpawnsForMode(MatchRuntime.Mode);
            TryInitialSpawnLocal();
        }

        /// <summary>
        /// Coloca la pelota en un spawn del tema al empezar partida local (la escena suele dejarla en otra posiciÃ³n).
        /// En partidas multijugador activas, el control inicial lo toma el Host de la sesiÃ³n.
        /// </summary>
        public void TryInitialSpawnLocal()
        {
            if (_initialSpawnDone)
                return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                return;

            if (ballRb == null || spawns == null || spawns.Length == 0)
                return;

            RespawnNow();
            _initialSpawnDone = true;
            Debug.Log($"[BallRespawnManager] Pelota colocada en spawn inicial: {ballRb.position}", this);
        }

        /// <summary>
        /// Cachea la lista de Transforms hijos correspondientes a la modalidad de juego especificada (1vs1 o 2vs2).
        /// </summary>
        /// <param name="mode">Modalidad de partido activa.</param>
        public void CacheSpawnsForMode(MatchMode mode)
        {
            Transform root = (mode == MatchMode.TwoVsTwo) ? spawns2v2Root : spawns1v1Root;

            if (root == null)
            {
                Debug.LogError($"[BallRespawnManager] Root de spawns no asignado para modo {mode}.", this);
                return;
            }

            int count = root.childCount;
            spawns = new Transform[count];

            for (int i = 0; i < count; i++)
                spawns[i] = root.GetChild(i);

            Debug.Log($"[BallRespawnManager] Spawns cacheados ({mode}): {count}", this);
        }

        /// <summary>
        /// Comprueba periÃ³dicamente en cada fotograma si el balÃ³n ha excedido los lÃ­mites verticales permitidos
        /// (<see cref="minHeight"/> y <see cref="maxHeight"/>) sin estar siendo transportado por un jugador,
        /// ejecutando el respawn inmediato en dicho caso (en online, solo ejecutado por la autoridad del Servidor/Host).
        /// </summary>
        private void Update()
        {
            if (ballRb == null)
                return;
            if (Time.time < _nextBoundsCheck)
                return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening && !nm.IsServer)
                return;

            var ball = ballRb.GetComponent<BallController>();
            if (ball != null && ball.IsCarried)
                return;

            float y = ballRb.position.y;
            if (y <= maxHeight && y >= minHeight)
                return;

            _nextBoundsCheck = Time.time + outOfBoundsCooldown;
            RespawnNow();
        }

        /// <summary>
        /// Asocia dinÃ¡micamente el Rigidbody del balÃ³n al gestor de respawn.
        /// </summary>
        /// <param name="rb">Rigidbody de la pelota instanciada o vinculada.</param>
        public void BindBall(Rigidbody rb)
        {
            if (rb != null)
                ballRb = rb;
        }

        /// <summary>
        /// Acceso al Rigidbody actualmente vinculado al gestor.
        /// </summary>
        public Rigidbody BoundBall => ballRb;

        /// <summary>
        /// Solicita el respawn inmediato del balÃ³n.
        /// En entornos online, descarta la orden en clientes pasivos; Ãºnicamente el Servidor/Host calcula la reapariciÃ³n.
        /// </summary>
        public void RespawnNow()
        {
            var nm = NetworkManager.Singleton;
            // En online solo el server mueve la pelota real; clientes la reciben por sync.
            if (nm != null && nm.IsListening && !nm.IsServer)
                return;

            DoRespawn();
        }

        /// <summary>
        /// Procedimiento interno que reposiciona el balÃ³n:
        /// 1. Selecciona un punto de apariciÃ³n aleatorio evitando repeticiÃ³n inmediata si estÃ¡ habilitado.
        /// 2. Reinicia los multiplicadores de velocidad y estados de rally con <see cref="BallController.ResetMatchState"/>.
        /// 3. Cancela velocidades lineal y angular en el Rigidbody.
        /// 4. Asigna la posiciÃ³n y rotaciÃ³n del spawn seleccionado.
        /// 5. Notifica a <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.ForcePublishBallState"/>
        ///    para forzar la replicaciÃ³n en red inmediata a los clientes conectados.
        /// </summary>
        private void DoRespawn()
        {
            if (ballRb == null || spawns == null || spawns.Length == 0) return;

            int index = Random.Range(0, spawns.Length);

            if (avoidImmediateRepeat && spawns.Length > 1 && index == lastIndex)
                index = (index + 1) % spawns.Length;

            lastIndex = index;

            var ball = ballRb.GetComponent<BallController>();
            if (ball != null)
                ball.ResetMatchState();

            if (!ballRb.isKinematic)
            {
                ballRb.linearVelocity = Vector3.zero;
                ballRb.angularVelocity = Vector3.zero;
            }

            Vector3 spawnPos = spawns[index].position;
            ballRb.position = spawnPos;
            ballRb.rotation = spawns[index].rotation;

            var nm = NetworkManager.Singleton;
            bool isOnline = nm != null && nm.IsListening;

            if (!isOnline)
            {
                PlayRespawnFx(spawnPos);
            }
            else if (CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance != null)
            {
                CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance.NotifyBallRespawnFx(spawnPos);
            }

            if (CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance != null)
                CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance.ForcePublishBallState();
        }

        /// <summary>
        /// Instancia el efecto visual de respawn de la pelota de forma independiente y reproduce Morphing.
        /// </summary>
        public void PlayRespawnFx(Vector3 position)
        {
            if (respawnVfxPrefab != null)
                Instantiate(respawnVfxPrefab, position, Quaternion.identity);

            CapsuleArena.Core.Audio.SfxService.EnsureInstance()?.PlayMorphing();
        }
    }
}