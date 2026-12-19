using UnityEngine;

namespace Gameplay.Match.Arenas
{
    /// <summary>
    /// PROPÓSITO:
    /// Clase estática utilitaria responsable de reemplazar dinámicamente en tiempo de ejecución
    /// el GameObject raíz del tema de estadio en la escena por el prefab correspondiente registrado en
    /// <see cref="ArenaCatalog"/>, según el <c>arenaId</c> autoritativo de red o de la configuración local.
    /// Garantiza que una única escena de juego ("SceneOnlineMatch") pueda transformarse limpiamente
    /// en cualquiera de los escenarios (Castillo Chino, Ruinas, etc.) sin reinstanciaciones innecesarias
    /// si el tema ya coincide.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// No se añade como componente MonoBehaviour. Es una clase estática de infraestructura invocada por:
    /// - <see cref="LocalArenaBootstrap"/> al iniciar partidas locales.
    /// - <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline"/> al sincronizar la escena online.
    ///
    /// DEPENDENCIAS:
    /// - <see cref="ArenaCatalog"/> para cargar y resolver el prefab de cada escenario.
    /// - <see cref="MatchConfigStore"/> y <see cref="CapsuleArena.Core.Networking.Runtime.PreMatch.OnlinePreMatchService"/>
    ///   para resolver el identificador seleccionado.
    /// </summary>
    public static class ArenaThemeRuntime
    {
        /// <summary>
        /// Referencia al GameObject raíz del tema visual actualmente activo e instanciado en la escena.
        /// </summary>
        public static GameObject ActiveThemeRoot { get; private set; }

        /// <summary>
        /// Identificador de arena (<c>arenaId</c>) aplicado actualmente en la escena.
        /// </summary>
        public static string AppliedArenaId { get; private set; }

        /// <summary>
        /// Resuelve el identificador de arena que corresponde cargar, consultando secuencialmente
        /// la configuración guardada en <see cref="MatchConfigStore"/>, el servicio de pre-match online
        /// o retornando el valor por defecto <see cref="ArenaCatalog.DefaultArenaId"/>.
        /// </summary>
        /// <returns>Cadena con el <c>arenaId</c> seleccionado.</returns>
        public static string ResolveArenaId()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null &&
                !string.IsNullOrWhiteSpace(MatchConfigStore.Current.arenaId))
            {
                return MatchConfigStore.Current.arenaId;
            }

            var pre = CapsuleArena.Core.Networking.Runtime.PreMatch.OnlinePreMatchService.Instance;
            if (pre != null && !string.IsNullOrWhiteSpace(pre.SelectedArenaId))
                return pre.SelectedArenaId;

            return ArenaCatalog.DefaultArenaId;
        }

        /// <summary>
        /// Aplica el tema resuelto localmente mediante <see cref="ResolveArenaId"/>.
        /// En partidas multijugador online se prefiere llamar directamente a <see cref="ApplyTheme(string)"/>
        /// pasando el id autoritativo transmitido por el Host.
        /// </summary>
        /// <returns>GameObject raíz del tema activo tras la aplicación.</returns>
        public static GameObject ApplySelectedTheme()
        {
            return ApplyTheme(ResolveArenaId());
        }

        /// <summary>
        /// Aplica el tema para un <paramref name="arenaId"/> concreto:
        /// 1. Localiza el tema actual en la escena (<see cref="FindSceneThemeRoot"/>).
        /// 2. Si el prefab actual ya coincide con el solicitado, evita reinstanciar y lo reutiliza.
        /// 3. Si difiere, instancia el nuevo prefab preservando la posición, rotación y jerarquía original,
        ///    y destruye el tema anterior de forma segura.
        /// </summary>
        /// <param name="arenaId">Identificador de la arena a instanciar.</param>
        /// <returns>GameObject raíz del nuevo tema instanciado, o el existente si ya coincidía o hubo error.</returns>
        public static GameObject ApplyTheme(string arenaId)
        {
            if (string.IsNullOrWhiteSpace(arenaId))
                arenaId = ArenaCatalog.DefaultArenaId;

            var catalog = ArenaCatalog.Load();
            var entry = catalog != null ? catalog.GetOrDefault(arenaId) : null;

            GameObject existing = FindSceneThemeRoot();
            if (existing == null)
            {
                Debug.LogError("[ArenaThemeRuntime] No hay ArenaTheme en la escena.");
                ActiveThemeRoot = null;
                AppliedArenaId = null;
                return null;
            }

            if (entry == null || entry.themePrefab == null)
            {
                Debug.LogWarning(
                    $"[ArenaThemeRuntime] Sin prefab para arenaId='{arenaId}'. Se deja el de escena ({existing.name}).");
                SuppressForeignArenaScripts(existing);
                ActiveThemeRoot = existing;
                AppliedArenaId = arenaId;
                return existing;
            }

            string existingName = existing.name.Replace("(Clone)", "").Trim();
            string wantedName = entry.themePrefab.name;
            if (string.Equals(existingName, wantedName, System.StringComparison.OrdinalIgnoreCase) &&
                string.Equals(AppliedArenaId, arenaId, System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.Log($"[ArenaThemeRuntime] Tema ya en escena: {existingName} (arenaId={arenaId})");
                SuppressForeignArenaScripts(existing);
                ActiveThemeRoot = existing;
                AppliedArenaId = arenaId;
                return existing;
            }

            // Si el nombre ya coincide pero AppliedArenaId no (primera carga del default),
            // no reinstanciar.
            if (string.Equals(existingName, wantedName, System.StringComparison.OrdinalIgnoreCase))
            {
                SuppressForeignArenaScripts(existing);
                ActiveThemeRoot = existing;
                AppliedArenaId = arenaId;
                Debug.Log($"[ArenaThemeRuntime] Tema ya correcto: {existingName} (arenaId={arenaId})");
                return existing;
            }

            Vector3 pos = existing.transform.position;
            Quaternion rot = existing.transform.rotation;
            Transform parent = existing.transform.parent;

            // Instanciar primero; si falla, no destruir el de escena.
            GameObject spawned;
            try
            {
                spawned = Object.Instantiate(entry.themePrefab, pos, rot, parent);
            }
            catch (System.Exception ex)
            {
                Debug.LogError(
                    $"[ArenaThemeRuntime] Falló Instantiate arenaId='{arenaId}' prefab='{wantedName}': {ex.Message}");
                SuppressForeignArenaScripts(existing);
                ActiveThemeRoot = existing;
                AppliedArenaId = null;
                return existing;
            }

            if (spawned == null)
            {
                Debug.LogError($"[ArenaThemeRuntime] Instantiate devolvió null arenaId='{arenaId}'.");
                SuppressForeignArenaScripts(existing);
                ActiveThemeRoot = existing;
                AppliedArenaId = null;
                return existing;
            }

            spawned.name = entry.themePrefab.name;
            SuppressForeignArenaScripts(spawned);
            Object.Destroy(existing);

            ActiveThemeRoot = spawned;
            AppliedArenaId = arenaId;

            Debug.Log($"[ArenaThemeRuntime] Tema aplicado arenaId={arenaId} prefab={spawned.name}");
            return spawned;
        }

        /// <summary>
        /// Desactiva scripts ajenos procedentes de paquetes de assets 3D (por ejemplo interactores de puertas)
        /// que utilizan APIs de entrada legadas o interfieren con la simulación del partido.
        /// </summary>
        private static void SuppressForeignArenaScripts(GameObject root)
        {
            if (root == null)
                return;

            var doors = root.GetComponentsInChildren<Door>(true);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] != null)
                    doors[i].enabled = false;
            }
        }

        /// <summary>
        /// Limpia el puntero en caché del tema activo. Usado al cambiar de escena o reiniciar el bootstrap.
        /// </summary>
        public static void ClearCachedRoot()
        {
            ActiveThemeRoot = null;
            AppliedArenaId = null;
        }

        /// <summary>
        /// Busca en la jerarquía de la escena activa el GameObject que representa el tema de la arena.
        /// Localiza componentes <see cref="ArenaConfigurator"/> o Transforms cuyo nombre inicie con "ArenaTheme_".
        /// </summary>
        private static GameObject FindSceneThemeRoot()
        {
            if (ActiveThemeRoot != null)
                return ActiveThemeRoot;

            var configurators = Object.FindObjectsByType<ArenaConfigurator>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < configurators.Length; i++)
            {
                if (configurators[i] != null)
                    return configurators[i].gameObject;
            }

            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                if (t.name.StartsWith("ArenaTheme_", System.StringComparison.Ordinal))
                    return t.gameObject;
            }

            return null;
        }

        /// <summary>
        /// Función auxiliar para buscar recursivamente un Transform hijo a partir de una ruta relativa.
        /// </summary>
        /// <param name="root">Transform raíz de búsqueda.</param>
        /// <param name="path">Ruta relativa dentro de la jerarquía (ej. "Spawns/PlayerSpawns_1v1/TeamA_Spawn").</param>
        /// <returns>Transform encontrado o null si la ruta es inválida.</returns>
        public static Transform FindSpawn(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path))
                return null;
            return root.Find(path);
        }
    }
}