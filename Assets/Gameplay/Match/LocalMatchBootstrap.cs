using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Responsable del spawn, inicializaciÃ³n y asignaciÃ³n de esquemas de control para los dos jugadores
    /// en partidas locales 1vs1 (pantalla dividida).
    /// Instancia los avatares de ambos contendientes, configura la propiedad de equipo (<see cref="PlayerTeam"/>),
    /// resuelve el mapeo de mandos / teclado y ratÃ³n (<see cref="PlayerInputBinder"/>) segÃºn la configuraciÃ³n
    /// seleccionada en <see cref="MatchConfigStore"/>, enlaza las cÃ¡maras al <see cref="SplitScreenConfigurator"/>
    /// y registra los puntos de reapariciÃ³n en <see cref="PlayerRespawnManager"/>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject raÃ­z del tema o gestor de partido local ("LocalMatchBootstrap").
    /// Se deshabilita automÃ¡ticamente si detecta una sesiÃ³n multijugador online activa.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="playerPrefabA"/> / <see cref="playerPrefabB"/>: Prefabs del Jugador A y Jugador B.
    /// - <see cref="teamASpawn"/> / <see cref="teamBSpawn"/>: Transforms de los puntos de saque inicial 1v1.
    /// - <see cref="splitScreen"/>: Componente de divisiÃ³n horizontal de la pantalla.
    /// </summary>
    public class LocalMatchBootstrap : MonoBehaviour
    {
        [Header("Player Prefabs")]
        [Tooltip("Prefab del avatar del Jugador A (Equipo A).")]
        [SerializeField] private GameObject playerPrefabA;
        [Tooltip("Prefab del avatar del Jugador B (Equipo B).")]
        [SerializeField] private GameObject playerPrefabB;

        [Header("Player Spawns 1v1")]
        [Tooltip("Punto de apariciÃ³n para el Jugador A.")]
        [SerializeField] private Transform teamASpawn;
        [Tooltip("Punto de apariciÃ³n para el Jugador B.")]
        [SerializeField] private Transform teamBSpawn;

        [Header("Split Screen")]
        [Tooltip("Componente encargado de particionar la pantalla entre ambas cÃ¡maras.")]
        [SerializeField] private SplitScreenConfigurator splitScreen;

        private bool _spawned;

        /// <summary>
        /// Comprueba si la sesiÃ³n es local; si no hay multijugador Netcode activo, inicia la generaciÃ³n de jugadores.
        /// </summary>
        private void Start()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[LocalMatchBootstrap] Skip: sesiÃ³n Netcode activa (online).");
                enabled = false;
                return;
            }

            SpawnForLocalMatch();
        }

        /// <summary>
        /// Ejecuta el proceso de generaciÃ³n e inicializaciÃ³n de la pareja de jugadores para el partido local.
        /// Resuelve los puntos de apariciÃ³n, activa la pantalla dividida y actualiza el <see cref="PlayerRespawnManager"/>.
        /// </summary>
        public void SpawnForLocalMatch()
        {
            if (_spawned)
                return;

            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                return;

            if (playerPrefabA == null || playerPrefabB == null)
            {
                Debug.LogError("[LocalMatchBootstrap] Faltan playerPrefabA/B.", this);
                return;
            }

            if (teamASpawn == null)
            {
                Debug.LogWarning("[LocalMatchBootstrap] teamASpawn es null. Creando fallback.");
                teamASpawn = new GameObject("Fallback_TeamA_Spawn").transform;
                teamASpawn.position = new Vector3(-8f, 1f, 0f);
            }
            if (teamBSpawn == null)
            {
                Debug.LogWarning("[LocalMatchBootstrap] teamBSpawn es null. Creando fallback.");
                teamBSpawn = new GameObject("Fallback_TeamB_Spawn").transform;
                teamBSpawn.position = new Vector3(8f, 1f, 0f);
                teamBSpawn.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            var spawnA = PlayerRespawnManager.Resolve1v1SpawnPoint(teamASpawn);
            var spawnB = PlayerRespawnManager.Resolve1v1SpawnPoint(teamBSpawn);

            if (splitScreen == null)
                splitScreen = GetComponent<SplitScreenConfigurator>();
            if (splitScreen == null)
                splitScreen = GetComponentInChildren<SplitScreenConfigurator>(true);

            if (splitScreen == null)
            {
                Debug.LogError("[LocalMatchBootstrap] No hay SplitScreenConfigurator.", this);
                return;
            }

            splitScreen.enabled = true;
            Debug.Log(
                $"[LocalMatchBootstrap] Spawn 1v1 A={spawnA.name}@{spawnA.position} B={spawnB.name}@{spawnB.position}",
                this);
            SpawnPair(playerPrefabA, playerPrefabB, spawnA, spawnB, splitScreen);
            _spawned = true;

            var respawn = GetComponentInParent<PlayerRespawnManager>();
            if (respawn == null)
                respawn = Object.FindFirstObjectByType<PlayerRespawnManager>();
            if (respawn != null)
            {
                respawn.RegisterLocal1v1Spawns(spawnA, spawnB);
                respawn.RefreshPlayers();
            }
        }

        /// <summary>
        /// Inyecta dinÃ¡micamente referencias de prefabs, puntos de spawn y divisor de pantalla en tiempo de ejecuciÃ³n.
        /// </summary>
        public void ConfigureForLocalSpawn(
            GameObject prefabA,
            GameObject prefabB,
            Transform spawnA,
            Transform spawnB,
            SplitScreenConfigurator split)
        {
            playerPrefabA = prefabA;
            playerPrefabB = prefabB;
            teamASpawn = spawnA;
            teamBSpawn = spawnB;
            splitScreen = split;
        }

        /// <summary>
        /// Procedimiento central de instanciaciÃ³n y cableado de ambos jugadores:
        /// 1. Instancia inactivos los prefabs con sus orientaciones hacia el campo contrario.
        /// 2. Asigna equipos (<see cref="Team.TeamA"/> y <see cref="Team.TeamB"/>).
        /// 3. Normaliza las jerarquÃ­as de fÃ­sicas locales (<see cref="ConfigureLocalPhysicsRoot"/>).
        /// 4. Asigna los esquemas de entrada mediante <see cref="PlayerInputBinder"/>.
        /// 5. Activa los avatares y configura el split screen con sus respectivas cÃ¡maras.
        /// </summary>
        public static void SpawnPair(
            GameObject prefabA,
            GameObject prefabB,
            Transform spawnA,
            Transform spawnB,
            SplitScreenConfigurator splitScreen)
        {
            var playerA = SpawnInactive(
                prefabA,
                spawnA.position,
                PlayerRespawnManager.ResolveSpawnFacing(spawnA));
            ConfigurePlayer(playerA, Team.TeamA, 0);
            ConfigureLocalPhysicsRoot(playerA);

            var playerB = SpawnInactive(
                prefabB,
                spawnB.position,
                PlayerRespawnManager.ResolveSpawnFacing(spawnB));
            ConfigurePlayer(playerB, Team.TeamB, 1);
            ConfigureLocalPhysicsRoot(playerB);

            var binderA = playerA.GetComponentInChildren<PlayerInputBinder>(true);
            var binderB = playerB.GetComponentInChildren<PlayerInputBinder>(true);

            if (binderA == null)
                Debug.LogError("[LocalMatchBootstrap] PlayerInputBinder no encontrado en Player A.", playerA);
            if (binderB == null)
                Debug.LogError("[LocalMatchBootstrap] PlayerInputBinder no encontrado en Player B.", playerB);

            PreparePlayerInput(playerA);
            PreparePlayerInput(playerB);

            ApplyInputFromConfig(binderA, binderB, rebind: false);

            playerA.SetActive(true);
            if (binderA != null)
                binderA.SetOwner(ResolveOwnerForPlayer(0), rebindNow: true);

            playerB.SetActive(true);
            if (binderB != null)
                binderB.SetOwner(ResolveOwnerForPlayer(1), rebindNow: true);

            var respawn = Object.FindFirstObjectByType<PlayerRespawnManager>();
            if (respawn != null)
            {
                respawn.PlayRespawnFx(spawnA.position);
                respawn.PlayRespawnFx(spawnB.position);
            }

            var camA = playerA.GetComponentInChildren<Camera>(true);
            var camB = playerB.GetComponentInChildren<Camera>(true);

            if (camA == null || camB == null)
            {
                Debug.LogError("[LocalMatchBootstrap] Faltan cÃ¡maras en los prefabs de jugador.");
                return;
            }

            camA.gameObject.SetActive(true);
            camB.gameObject.SetActive(true);

            splitScreen.SetCameras(camA, camB);
            splitScreen.Apply();
        }

        /// <summary>
        /// Instancia un prefab en estado inactivo para realizar configuraciones previas a su inicio.
        /// </summary>
        private static GameObject SpawnInactive(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(prefab, position, rotation);
            go.SetActive(false);
            return go;
        }

        /// <summary>
        /// Desactiva instancias predeterminadas de <see cref="PlayerInput"/> para ceder el control al <see cref="PlayerInputBinder"/>.
        /// </summary>
        private static void PreparePlayerInput(GameObject player)
        {
            var inputs = player.GetComponentsInChildren<PlayerInput>(true);
            for (int i = 0; i < inputs.Length; i++)
            {
                if (inputs[i] != null)
                    inputs[i].enabled = false;
            }
        }

        /// <summary>
        /// Resuelve el propietario de entrada correspondiente a cada jugador segÃºn la configuraciÃ³n
        /// guardada en <see cref="MatchConfigStore"/>.
        /// </summary>
        private static PlayerInputBinder.InputOwner ResolveOwnerForPlayer(int playerIndex)
        {
            PlayerInputType p1 = PlayerInputType.KeyboardMouse;
            PlayerInputType p2 = PlayerInputType.Gamepad;

            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
            {
                p1 = MatchConfigStore.Current.player1Input;
                p2 = MatchConfigStore.Current.player2Input;
            }

            if (playerIndex == 0)
            {
                if (p1 == PlayerInputType.Gamepad && p2 == PlayerInputType.Gamepad)
                    return PlayerInputBinder.InputOwner.Gamepad1;
                if (p1 == PlayerInputType.Gamepad)
                    return PlayerInputBinder.InputOwner.Gamepad1;
                if (p2 == PlayerInputType.Gamepad)
                    return ToOwner(p1, 0);
                return ToOwner(p1, 0);
            }

            if (p1 == PlayerInputType.Gamepad && p2 == PlayerInputType.Gamepad)
                return PlayerInputBinder.InputOwner.Gamepad2;
            if (p1 == PlayerInputType.Gamepad)
                return ToOwner(p2, 0);
            if (p2 == PlayerInputType.Gamepad)
                return PlayerInputBinder.InputOwner.Gamepad1;
            return ToOwner(p2, 0);
        }

        /// <summary>
        /// Asigna los esquemas de perifÃ©ricos a los binders de ambos jugadores.
        /// </summary>
        private static void ApplyInputFromConfig(
            PlayerInputBinder binderA,
            PlayerInputBinder binderB,
            bool rebind)
        {
            PlayerInputType p1 = PlayerInputType.KeyboardMouse;
            PlayerInputType p2 = PlayerInputType.Gamepad;

            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
            {
                p1 = MatchConfigStore.Current.player1Input;
                p2 = MatchConfigStore.Current.player2Input;
            }

            if (p1 == PlayerInputType.Gamepad && p2 == PlayerInputType.Gamepad)
            {
                binderA?.SetOwner(PlayerInputBinder.InputOwner.Gamepad1, rebind);
                binderB?.SetOwner(PlayerInputBinder.InputOwner.Gamepad2, rebind);
            }
            else if (p1 == PlayerInputType.Gamepad)
            {
                binderA?.SetOwner(PlayerInputBinder.InputOwner.Gamepad1, rebind);
                binderB?.SetOwner(ToOwner(p2, 0), rebind);
            }
            else if (p2 == PlayerInputType.Gamepad)
            {
                binderB?.SetOwner(PlayerInputBinder.InputOwner.Gamepad1, rebind);
                binderA?.SetOwner(ToOwner(p1, 0), rebind);
            }
            else
            {
                binderA?.SetOwner(ToOwner(p1, 0), rebind);
                binderB?.SetOwner(ToOwner(p2, 0), rebind);
            }
        }

        /// <summary>
        /// Convierte el tipo de perifÃ©rico a su enum de propiedad de entrada.
        /// </summary>
        private static PlayerInputBinder.InputOwner ToOwner(PlayerInputType type, int gamepadIndex)
        {
            if (type == PlayerInputType.KeyboardMouse)
                return PlayerInputBinder.InputOwner.KeyboardMouse;

            return gamepadIndex > 0
                ? PlayerInputBinder.InputOwner.Gamepad2
                : PlayerInputBinder.InputOwner.Gamepad1;
        }

        /// <summary>
        /// Previene conflictos de doble Rigidbody en el avatar local, asegurando que si el cuerpo
        /// interno posee Rigidbody propio, el del nodo raÃ­z actÃºe de forma cinemÃ¡tica sin colisiones.
        /// </summary>
        private static void ConfigureLocalPhysicsRoot(GameObject player)
        {
            Transform root = player.transform;
            Transform body = root.Find("PlayerBody");
            if (body == null)
                return;

            Rigidbody rootRb = root.GetComponent<Rigidbody>();
            Rigidbody bodyRb = body.GetComponent<Rigidbody>();
            
            // Only neutralize if they are different AND root is not the active motor body
            var motor = player.GetComponentInChildren<PlayerMotor>(true);
            Rigidbody activeRb = motor != null ? motor.GetComponent<Rigidbody>() : null;
            
            if (rootRb != null && bodyRb != null && rootRb != bodyRb)
            {
                if (activeRb != null && activeRb == bodyRb)
                {
                    rootRb.isKinematic = true;
                    rootRb.detectCollisions = false;
                    rootRb.useGravity = false;
                }
                else if (activeRb != null && activeRb == rootRb)
                {
                    bodyRb.isKinematic = true;
                    bodyRb.detectCollisions = false;
                    bodyRb.useGravity = false;
                }
            }
        }

        /// <summary>
        /// Inicializa el componente <see cref="PlayerTeam"/> del jugador con su equipo y slot asignado.
        /// </summary>
        private static void ConfigurePlayer(GameObject player, Team team, int slot)
        {
            var playerTeam = player.GetComponentInChildren<PlayerTeam>(true);
            if (playerTeam != null)
                playerTeam.Initialize(team, slot);
            else
                Debug.LogError("[LocalMatchBootstrap] PlayerTeam no encontrado", player);
        }
    }
}