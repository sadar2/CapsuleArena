using UnityEngine;

namespace Gameplay.Match.Arenas
{
    /// <summary>
    /// Sustituye el ArenaTheme_* de la escena por el prefab del catálogo
    /// según MatchConfig.arenaId / PreMatch stage / arenaId autoritativo de red.
    /// </summary>
    public static class ArenaThemeRuntime
    {
        public static GameObject ActiveThemeRoot { get; private set; }
        public static string AppliedArenaId { get; private set; }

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
        /// Aplica el tema resuelto localmente. Preferir <see cref="ApplyTheme"/> con id de red.
        /// </summary>
        public static GameObject ApplySelectedTheme()
        {
            return ApplyTheme(ResolveArenaId());
        }

        /// <summary>
        /// Aplica el tema para un arenaId concreto (autoritativo en online).
        /// </summary>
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
                ActiveThemeRoot = existing;
                AppliedArenaId = arenaId;
                return existing;
            }

            // Si el nombre ya coincide pero AppliedArenaId no (primera carga del default),
            // no reinstanciar.
            if (string.Equals(existingName, wantedName, System.StringComparison.OrdinalIgnoreCase))
            {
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
                ActiveThemeRoot = existing;
                AppliedArenaId = null;
                return existing;
            }

            if (spawned == null)
            {
                Debug.LogError($"[ArenaThemeRuntime] Instantiate devolvió null arenaId='{arenaId}'.");
                ActiveThemeRoot = existing;
                AppliedArenaId = null;
                return existing;
            }

            spawned.name = entry.themePrefab.name;
            Object.Destroy(existing);

            ActiveThemeRoot = spawned;
            AppliedArenaId = arenaId;

            Debug.Log($"[ArenaThemeRuntime] Tema aplicado arenaId={arenaId} prefab={spawned.name}");
            return spawned;
        }

        public static void ClearCachedRoot()
        {
            ActiveThemeRoot = null;
            AppliedArenaId = null;
        }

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

        public static Transform FindSpawn(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path))
                return null;
            return root.Find(path);
        }
    }
}
