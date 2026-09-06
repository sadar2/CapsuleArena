using System;
using System.IO;
using UnityEngine;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Profile.Models;

namespace CapsuleArena.Core.Profile
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor central del perfil de usuario (armario de cÃ¡psulas y nombre pÃºblico de jugador).
    ///
    /// RESPONSABILIDADES:
    /// - Cargar, crear y persistir el <see cref="UserProfile"/> localmente en formato JSON
    ///   (<c>Application.persistentDataPath/profiles/{userId}.json</c>).
    /// - Hidratar el perfil desde la base de datos backend (PostgreSQL) a travÃ©s de los datos
    ///   recibidos tras el login o en el endpoint GET /me (<see cref="ApplyFromServer"/>).
    /// - Transmitir y guardar el displayName y la cÃ¡psula activa seleccionada mediante PUT /me/profile (<see cref="SaveClosetToServer"/>).
    /// - Sincronizar el nombre pÃºblico con <see cref="AuthSession"/> para su consumo en chat, marcadores y red.
    /// - Exponer mÃ©todos limpios para la interfaz del vestidor (<c>ClosetPanelController</c>).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "UserDataManager" (generalmente bajo "AuthSystems" en la escena de Login o MainMenu).
    /// Posee comportamiento <see cref="Object.DontDestroyOnLoad"/> para persistir entre escenas.
    ///
    /// DEPENDENCIAS:
    /// - Singleton accesible vÃ­a <see cref="Instance"/> o con creaciÃ³n dinÃ¡mica vÃ­a <see cref="EnsureInstance"/>.
    /// - <see cref="AuthSession"/> para coordinar eventos de cambio de sesiÃ³n y credenciales.
    /// - <see cref="CapsuleModelCatalog"/> para asegurar los modelos en los slots.
    /// - <see cref="AccountApiClient"/> para llamadas HTTP a la API REST de cuenta.
    /// </summary>
    public sealed class UserDataManager : MonoBehaviour
    {
        /// <summary>Instancia singleton activa en el ciclo de vida del juego.</summary>
        public static UserDataManager Instance { get; private set; }

        private const string ProfilesFolderName = "profiles";

        /// <summary>
        /// Garantiza que exista un UserDataManager en tiempo de ejecuciÃ³n.
        /// Si no existe ninguna instancia en la escena, crea un GameObject DontDestroyOnLoad.
        /// </summary>
        public static UserDataManager EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("UserDataManager");
            var mgr = go.AddComponent<UserDataManager>();
            // Awake del componente acaba de asignar Instance + DontDestroyOnLoad
            return mgr;
        }

        [Header("Runtime (solo lectura en Inspector)")]
        [Tooltip("Perfil del usuario activo cargado en memoria.")]
        [SerializeField] private UserProfile currentProfile;
        [Tooltip("Indica si hay un perfil cargado vÃ¡lidamente.")]
        [SerializeField] private bool isLoaded;

        /// <summary>Perfil cargado del usuario actual (null si aÃºn no hay sesiÃ³n iniciada).</summary>
        public UserProfile CurrentProfile => currentProfile;

        /// <summary>True si hay un perfil vÃ¡lido en memoria.</summary>
        public bool IsLoaded => isLoaded && currentProfile != null;

        /// <summary>Atajo: nombre pÃºblico visible del perfil activo.</summary>
        public string DisplayName => currentProfile != null ? currentProfile.displayName : "";

        /// <summary>Atajo: Ã­ndice de la casilla activa del armario (0..3).</summary>
        public int ActiveSlotIndex =>
            currentProfile != null ? currentProfile.activeSlotIndex : UserProfile.DefaultActiveSlotIndex;

        /// <summary>Atajo: identificador lÃ³gico del modelo de cÃ¡psula equipado.</summary>
        public string ActiveModelId =>
            currentProfile != null ? currentProfile.GetActiveModelId() : UserProfile.DefaultModelId;

        /// <summary>
        /// Evento emitido cada vez que el perfil sufre alteraciones y se guarda exitosamente.
        /// </summary>
        public event Action<UserProfile> OnProfileChanged;

        private static string ProfilesDir
            => Path.Combine(Application.persistentDataPath, ProfilesFolderName);

        /// <summary>
        /// Configura el singleton inmortal entre escenas y busca cargar el perfil si ya existe autenticaciÃ³n previa.
        /// </summary>
        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Si AuthSession ya restaurÃ³ sesiÃ³n en Awake, cargamos perfil ya.
            // Si el login ocurre despuÃ©s, Login/Closet llamarÃ¡n LoadOrCreate explÃ­citamente.
            TryLoadAfterAuth();
        }

        /// <summary>
        /// Se suscribe a cambios de estado de autenticaciÃ³n en AuthSession.
        /// </summary>
        private void OnEnable()
        {
            if (AuthSession.Instance != null)
                AuthSession.Instance.OnAuthStateChanged += HandleAuthStateChanged;
        }

        /// <summary>
        /// Desvincula el evento al deshabilitarse.
        /// </summary>
        private void OnDisable()
        {
            if (AuthSession.Instance != null)
                AuthSession.Instance.OnAuthStateChanged -= HandleAuthStateChanged;
        }

        /// <summary>
        /// Carga el perfil al autenticarse o lo limpia de memoria al cerrar sesiÃ³n.
        /// </summary>
        private void HandleAuthStateChanged(AuthState state)
        {
            if (state == AuthState.Authenticated)
                LoadOrCreateForCurrentUser();
            else
                ClearRuntimeProfile();
        }

        /// <summary>
        /// Intenta cargar el perfil si ya existe una sesiÃ³n autenticada activa.
        /// </summary>
        public void TryLoadAfterAuth()
        {
            if (AuthSession.Instance != null && AuthSession.Instance.IsAuthenticated)
                LoadOrCreateForCurrentUser();
        }

        /// <summary>
        /// Carga el archivo JSON local del usuario actualmente autenticado en <see cref="AuthSession"/>.
        /// Si no existe archivo previo, genera uno nuevo con el nombre de usuario de la sesiÃ³n y lo guarda.
        /// </summary>
        public bool LoadOrCreateForCurrentUser()
        {
            if (AuthSession.Instance == null || !AuthSession.Instance.IsAuthenticated)
            {
                Debug.LogWarning("[UserDataManager] No hay AuthSession autenticada. No se puede cargar perfil.");
                ClearRuntimeProfile();
                return false;
            }

            string userId = AuthSession.Instance.UserId;
            string fallbackName = AuthSession.Instance.DisplayName;

            return LoadOrCreate(userId, fallbackName);
        }

        /// <summary>
        /// Carga o crea el perfil local correspondiente al <paramref name="userId"/> indicado.
        /// </summary>
        public bool LoadOrCreate(string userId, string fallbackDisplayName)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                Debug.LogError("[UserDataManager] userId vacÃ­o.");
                return false;
            }

            EnsureProfilesDir();

            string path = GetProfilePath(userId);

            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonUtility.FromJson<UserProfile>(json);

                    if (loaded == null)
                    {
                        Debug.LogWarning($"[UserDataManager] JSON invÃ¡lido en {path}. Se crea perfil nuevo.");
                        currentProfile = UserProfile.CreateNew(userId, fallbackDisplayName);
                        ApplyCatalogModelsIfNeeded(currentProfile, force: true);
                    }
                    else
                    {
                        currentProfile = loaded;
                        currentProfile.userId = userId; // por si el fichero venÃ­a incompleto
                        currentProfile.EnsureSlotsValid();
                        // Siempre alinea modelIds de slots con el catÃ¡logo (evita JSON viejos con todo default)
                        ApplyCatalogModelsIfNeeded(currentProfile, force: true);

                        if (string.IsNullOrWhiteSpace(currentProfile.displayName))
                            currentProfile.displayName = string.IsNullOrWhiteSpace(fallbackDisplayName)
                                ? "Player"
                                : fallbackDisplayName.Trim();
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[UserDataManager] Fallo al leer {path}: {ex.Message}. Se crea perfil nuevo.");
                    currentProfile = UserProfile.CreateNew(userId, fallbackDisplayName);
                    ApplyCatalogModelsIfNeeded(currentProfile, force: true);
                }
            }
            else
            {
                // Primera vez que este usuario entra -> perfil nuevo con 4 slots del catÃ¡logo
                currentProfile = UserProfile.CreateNew(userId, fallbackDisplayName);
                ApplyCatalogModelsIfNeeded(currentProfile, force: true);
                Debug.Log($"[UserDataManager] Perfil nuevo creado para userId={userId}");
            }

            isLoaded = true;

            // Sincroniza el displayName hacia AuthSession (fuente visible en el resto del juego)
            SyncDisplayNameToAuth();

            // Persistimos por si acabamos de crear / reparar datos
            Save();

            OnProfileChanged?.Invoke(currentProfile);
            Debug.Log($"[UserDataManager] Perfil listo. userId={currentProfile.userId} displayName='{currentProfile.displayName}' activeSlot={currentProfile.activeSlotIndex} ActiveModelId='{ActiveModelId}' slots=[{DescribeSlots(currentProfile)}] path={path}");
            return true;
        }

        /// <summary>
        /// Hidrata el perfil local con la informaciÃ³n autoritativa recibida del servidor backend (login o GET /me).
        /// </summary>
        public void ApplyFromServer(string userId, string displayName, CapsulesDto capsules)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LoadOrCreateForCurrentUser();
                return;
            }

            if (!HasValidCapsules(capsules))
            {
                AuthTrace.Warn("Perfil: la API no enviÃ³ cÃ¡psulas. Se usa JSON local / catÃ¡logo.");
                LoadOrCreate(userId, displayName);
                return;
            }

            currentProfile = UserProfile.CreateNew(userId, displayName);
            currentProfile.activeSlotIndex = capsules.activeSlotIndex;
            currentProfile.EnsureSlotsValid();

            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                var slot = FindSlot(capsules, i);
                string modelId = slot != null && !string.IsNullOrWhiteSpace(slot.modelId)
                    ? slot.modelId
                    : UserProfile.DefaultModelId;
                currentProfile.slots[i].slotIndex = i;
                currentProfile.slots[i].modelId = modelId;
            }

            currentProfile.EnsureSlotsValid();
            isLoaded = true;
            SyncDisplayNameToAuth();
            Save();
            OnProfileChanged?.Invoke(currentProfile);
            AuthTrace.Info(
                $"Perfil desde servidor. userId={currentProfile.userId} displayName='{currentProfile.displayName}' " +
                $"activeSlot={currentProfile.activeSlotIndex} slots=[{DescribeSlots(currentProfile)}]");
        }

        /// <summary>
        /// Valida y transmite la actualizaciÃ³n del nombre y cÃ¡psula activa al backend Postgres mediante PUT /me/profile.
        /// Si el backend responde 200 OK, actualiza el perfil en memoria y lo persiste localmente.
        /// </summary>
        public void SaveClosetToServer(string newDisplayName, int slotIndex, Action<bool, string> onDone)
        {
            if (!IsLoaded)
            {
                onDone?.Invoke(false, "Perfil no cargado.");
                return;
            }

            if (!ValidateDisplayNameFormat(newDisplayName, out string error))
            {
                onDone?.Invoke(false, error);
                return;
            }

            if (AuthSession.Instance == null || !AuthSession.Instance.IsAuthenticated)
            {
                onDone?.Invoke(false, "No hay sesiÃ³n.");
                return;
            }

            if (slotIndex < 0 || slotIndex >= UserProfile.SlotCount)
                slotIndex = UserProfile.DefaultActiveSlotIndex;

            var body = new UpdateProfileRequestDto
            {
                displayName = newDisplayName.Trim(),
                capsules = ToCapsulesDto(slotIndex)
            };

            AuthTrace.Info(
                $"Perfil PUT /me/profile displayName='{body.displayName}' activeSlot={slotIndex}");

            AccountApiClient.EnsureInstance().UpdateProfile(
                AuthSession.Instance.Token,
                body,
                result =>
                {
                    if (result == null || !result.ok)
                    {
                        string message = result != null ? result.userMessage : "No se pudo guardar el perfil.";
                        AuthTrace.Warn("Perfil PUT fallÃ³ -> " + (result != null ? result.errorCode : "null"));
                        onDone?.Invoke(false, message);
                        return;
                    }

                    ApplyFromServer(
                        result.data.user.id,
                        result.data.user.displayName,
                        result.data.capsules);
                    onDone?.Invoke(true, null);
                });
        }

        private CapsulesDto ToCapsulesDto(int activeSlotIndex)
        {
            currentProfile.EnsureSlotsValid();
            var dto = new CapsulesDto
            {
                activeSlotIndex = activeSlotIndex,
                slots = new CapsuleSlotDto[UserProfile.SlotCount]
            };

            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                dto.slots[i] = new CapsuleSlotDto
                {
                    slotIndex = i,
                    modelId = currentProfile.slots[i] != null &&
                              !string.IsNullOrWhiteSpace(currentProfile.slots[i].modelId)
                        ? currentProfile.slots[i].modelId
                        : UserProfile.DefaultModelId
                };
            }

            return dto;
        }

        private static bool HasValidCapsules(CapsulesDto capsules)
        {
            return capsules != null &&
                   capsules.slots != null &&
                   capsules.slots.Length == UserProfile.SlotCount;
        }

        private static CapsuleSlotDto FindSlot(CapsulesDto capsules, int slotIndex)
        {
            if (capsules?.slots == null)
                return null;

            for (int i = 0; i < capsules.slots.Length; i++)
            {
                var slot = capsules.slots[i];
                if (slot != null && slot.slotIndex == slotIndex)
                    return slot;
            }

            if (slotIndex >= 0 && slotIndex < capsules.slots.Length)
                return capsules.slots[slotIndex];

            return null;
        }

        /// <summary>
        /// Guarda el perfil actual en disco en formato JSON formateado.
        /// </summary>
        public bool Save()
        {
            if (currentProfile == null)
            {
                Debug.LogWarning("[UserDataManager] Save() sin perfil en memoria.");
                return false;
            }

            currentProfile.EnsureSlotsValid();
            EnsureProfilesDir();

            string path = GetProfilePath(currentProfile.userId);

            try
            {
                string json = JsonUtility.ToJson(currentProfile, prettyPrint: true);
                File.WriteAllText(path, json);
                Debug.Log($"[UserDataManager] Save OK -> {path}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UserDataManager] Save failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Cambia el nombre pÃºblico de la cuenta tras validar formato y unicidad local.
        /// </summary>
        public bool TrySetDisplayName(string newName, out string error)
        {
            error = null;

            if (!IsLoaded)
            {
                error = "Perfil no cargado.";
                return false;
            }

            if (!ValidateDisplayNameFormat(newName, out error))
                return false;

            string trimmed = newName.Trim();

            // Unicidad LOCAL (misma mÃ¡quina / carpeta profiles).
            // MÃ¡s adelante, con backend real, se validarÃ¡ en servidor.
            if (!IsDisplayNameAvailableLocally(trimmed, currentProfile.userId))
            {
                error = "Ese nombre ya estÃ¡ en uso.";
                return false;
            }

            currentProfile.displayName = trimmed;
            SyncDisplayNameToAuth();
            Save();
            OnProfileChanged?.Invoke(currentProfile);
            return true;
        }

        /// <summary>
        /// Modifica la casilla activa del armario (0..3) y persiste los cambios.
        /// </summary>
        public bool TrySetActiveSlot(int slotIndex, out string error)
        {
            error = null;

            if (!IsLoaded)
            {
                error = "Perfil no cargado.";
                return false;
            }

            if (slotIndex < 0 || slotIndex >= UserProfile.SlotCount)
            {
                // Regla de negocio: si no hay selecciÃ³n vÃ¡lida -> Standard (0)
                slotIndex = UserProfile.DefaultActiveSlotIndex;
            }

            currentProfile.activeSlotIndex = slotIndex;
            currentProfile.EnsureSlotsValid();
            ApplyCatalogModelsIfNeeded(currentProfile, force: true);
            Save();
            OnProfileChanged?.Invoke(currentProfile);
            Debug.Log($"[UserDataManager] ActiveSlot={slotIndex} ActiveModelId='{ActiveModelId}' " +
                      $"slots=[{DescribeSlots(currentProfile)}]");
            return true;
        }

        /// <summary>
        /// Valida la longitud y caracteres permitidos en el nombre de jugador.
        /// </summary>
        public static bool ValidateDisplayNameFormat(string name, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "El nombre no puede estar vacÃ­o.";
                return false;
            }

            string trimmed = name.Trim();

            // LÃ­mites razonables para UI/chat/marcadores
            const int minLen = 3;
            const int maxLen = 24;

            if (trimmed.Length < minLen || trimmed.Length > maxLen)
            {
                error = $"El nombre debe tener entre {minLen} y {maxLen} caracteres.";
                return false;
            }

            // Letras, nÃºmeros, espacios y _ -
            foreach (char c in trimmed)
            {
                if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-'))
                {
                    error = "Solo letras, nÃºmeros, espacios, _ y -.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Comprueba si el nombre estÃ¡ libre entre los archivos JSON locales de profiles/.
        /// </summary>
        public bool IsDisplayNameAvailableLocally(string displayName, string exceptUserId)
        {
            EnsureProfilesDir();

            string wanted = (displayName ?? "").Trim();
            if (wanted.Length == 0) return false;

            string[] files;
            try
            {
                files = Directory.GetFiles(ProfilesDir, "*.json", SearchOption.TopDirectoryOnly);
            }
            catch
            {
                return true; // si no podemos listar, no bloqueamos
            }

            foreach (string file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var other = JsonUtility.FromJson<UserProfile>(json);
                    if (other == null) continue;

                    if (!string.IsNullOrEmpty(exceptUserId) &&
                        string.Equals(other.userId, exceptUserId, StringComparison.Ordinal))
                        continue;

                    if (string.Equals((other.displayName ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                catch
                {
                    // Ignora ficheros corruptos
                }
            }

            return true;
        }

        /// <summary>
        /// Limpia el perfil en memoria al cerrar sesiÃ³n.
        /// </summary>
        public void ClearRuntimeProfile()
        {
            currentProfile = null;
            isLoaded = false;
        }

        private void SyncDisplayNameToAuth()
        {
            if (AuthSession.Instance == null || currentProfile == null)
                return;

            AuthSession.Instance.SetDisplayName(currentProfile.displayName);
        }

        /// <summary>
        /// Sincroniza modelIds de cada slot con el catÃ¡logo (0=default, 1=red, 2=blue, 3=green).
        /// </summary>
        private static void ApplyCatalogModelsIfNeeded(UserProfile profile, bool force = true)
        {
            if (profile == null) return;

            var catalog = CapsuleModelCatalog.LoadDefault();
            if (catalog == null)
            {
                Debug.LogWarning("[UserDataManager] CapsuleModelCatalog no encontrado en Resources.");
                return;
            }

            catalog.ApplyStarterModelsToProfile(profile, force: force);
        }

        private static string DescribeSlots(UserProfile profile)
        {
            if (profile?.slots == null) return "";
            var parts = new string[UserProfile.SlotCount];
            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                parts[i] = profile.slots[i] != null ? profile.slots[i].modelId : "?";
            }
            return string.Join(",", parts);
        }

        private static void EnsureProfilesDir()
        {
            if (!Directory.Exists(ProfilesDir))
                Directory.CreateDirectory(ProfilesDir);
        }

        private static string GetProfilePath(string userId)
        {
            // Sanitiza caracteres raros del userId para nombre de fichero
            string safe = userId ?? "unknown";
            foreach (char c in Path.GetInvalidFileNameChars())
                safe = safe.Replace(c, '_');

            return Path.Combine(ProfilesDir, safe + ".json");
        }
    }
}