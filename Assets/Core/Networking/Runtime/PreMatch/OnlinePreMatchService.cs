using System;
using System.Collections.Generic;
using System.Text;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime.PreMatch
{
    /// <summary>
    /// Servicio de sala PRE-PARTIDA (Fase C).
    ///
    /// QUÉ HACE:
    /// - Cuando el lobby online está lleno, el host entra en PreMatch en lugar de
    ///   cargar SceneOnlineMatch al instante.
    /// - Sincroniza la lista de jugadores (displayName + modelId) entre host y clientes.
    /// - Relaya el chat de texto.
    /// - El HOST lanza la partida cuando pulsa Start (LoadScene Netcode).
    ///
    /// CÓMO SE COMUNICA (sin prefab NetworkObject extra):
    /// Usa CustomMessagingManager de Netcode (mensajes con nombre).
    /// Así no hace falta registrar un prefab nuevo en NetworkManager.
    ///
    /// MENSAJES:
    /// - CA_PM_ENTER   : host → clientes: entra en pre-partida
    /// - CA_PM_PROFILE : cliente → host: envía displayName + modelId
    /// - CA_PM_ROSTER  : host → todos: lista actualizada de jugadores
    /// - CA_PM_CHAT    : cliente → host → todos: línea de chat
    /// - CA_PM_START   : host → clientes: aviso de que carga la partida
    ///
    /// CICLO:
    /// OnlineLobbyService2 (sala llena) → BeginPreMatchAsHost()
    ///   → UI abre PanelPreMatch (evento OnPreMatchStarted)
    ///   → jugadores envían perfil → host reenvía roster
    ///   → chat opcional
    ///   → host RequestStartMatch(sceneName) → Netcode LoadScene
    /// </summary>
    public sealed class OnlinePreMatchService : MonoBehaviour
    {
        public static OnlinePreMatchService Instance { get; private set; }

        // ---- Nombres de mensajes CustomMessaging ----
        private const string MsgEnter = "CA_PM_ENTER";
        private const string MsgProfile = "CA_PM_PROFILE";
        private const string MsgRoster = "CA_PM_ROSTER";
        private const string MsgChat = "CA_PM_CHAT";
        private const string MsgStart = "CA_PM_START";
        private const string MsgRequestProfile = "CA_PM_REQ_PROFILE";
        private const string MsgHello = "CA_PM_HELLO"; // cliente → host: "ya estoy listo, mándame Enter"
        private const string MsgSettings = "CA_PM_SETTINGS"; // host → todos: duration + stage

        private const int MaxPlayers = 4;
        private const int MaxChatLen = 120;
        private const int MinDurationMinutes = 2;
        private const int MaxDurationMinutes = 15;
        private const int MaxStageIndex = 2;

        private static readonly string[] StageArenaIds =
        {
            "chinese_castle",
            "japanese_hood",
            "old_ruins"
        };

        [Header("Runtime")]
        [SerializeField] private bool isActive;
        [SerializeField] private List<PreMatchPlayerSlot> roster = new();
        [SerializeField] private int matchDurationMinutes = MinDurationMinutes;
        [SerializeField] private int stageIndex;

        private bool _messagingHooked;
        private string _pendingMatchSceneName;
        private Coroutine _inviteRoutine;
        private Coroutine _startMatchRoutine;

        /// <summary>
        /// Copia del modelId por clientId al pulsar Start (sobrevive al cierre del panel).
        /// </summary>
        private readonly Dictionary<ulong, string> _matchModelIds = new();

        /// <summary>True mientras la sala pre-partida está abierta.</summary>
        public bool IsActive => isActive;

        /// <summary>Copia de solo lectura del roster actual.</summary>
        public IReadOnlyList<PreMatchPlayerSlot> Roster => roster;

        /// <summary>Duración elegida en PreMatch (2..15 min).</summary>
        public int MatchDurationMinutes => matchDurationMinutes;

        /// <summary>Índice de escenario (0=ChineseCastle, 1=JapanesseHood, 2=OldRuins).</summary>
        public int StageIndex => stageIndex;

        /// <summary>arenaId estable del escenario seleccionado.</summary>
        public string SelectedArenaId => ResolveArenaId(stageIndex);

        /// <summary>Se dispara al entrar en pre-partida (host y clientes).</summary>
        public event Action OnPreMatchStarted;

        /// <summary>Se dispara al actualizar la lista de jugadores.</summary>
        public event Action<IReadOnlyList<PreMatchPlayerSlot>> OnRosterChanged;

        /// <summary>Se dispara al recibir una línea de chat (displayName, message).</summary>
        public event Action<string, string> OnChatMessage;

        /// <summary>Se dispara al cambiar duración o escenario (host y clientes).</summary>
        public event Action OnSettingsChanged;

        /// <summary>Se dispara justo antes de cargar la escena de partida.</summary>
        public event Action OnMatchStarting;

        public static OnlinePreMatchService EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("OnlinePreMatchService");
            return go.AddComponent<OnlinePreMatchService>();
        }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            roster = CreateEmptyRoster();
        }

        private void OnDestroy()
        {
            UnhookMessaging();
            if (Instance == this)
                Instance = null;
        }

        // =====================================================================
        // API PÚBLICA
        // =====================================================================

        /// <summary>
        /// Registra los handlers de CustomMessaging.
        /// Llamar DESPUÉS de StartHost/StartClient (CustomMessagingManager listo).
        /// Re-registra siempre: tras Shutdown el NetworkManager es nuevo y los handlers
        /// del manager anterior ya no reciben MsgEnter / MsgRoster (2ª partida sin PreMatch UI).
        /// </summary>
        public void PrepareForNetworkSession()
        {
            UnhookMessaging();
            HookMessaging();
        }

        /// <summary>
        /// Llamar al cerrar sesión Netcode (Shutdown) para no dejar handlers colgados.
        /// </summary>
        public void NotifyNetworkSessionEnded()
        {
            UnhookMessaging();
            EndPreMatchLocal();
        }

        /// <summary>
        /// Cliente local acaba de conectar: registra handlers y pide Enter al host.
        /// Cubre la race en la que el host envió Enter antes de que el cliente escuchara.
        /// </summary>
        public void NotifyLocalClientConnected()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.IsServer) return;

            HookMessaging();

            Debug.Log("[OnlinePreMatchService] Client hello -> requesting Enter from host");
            SendNamedMessageToServer(MsgHello, writer =>
            {
                WriteString(writer, GetLocalDisplayName());
                WriteString(writer, GetLocalModelId());
                writer.WriteValueSafe(GetLocalActiveSlot());
            });

            // También enviamos perfil por si el host ya está en PreMatch
            SubmitLocalProfileToServer();
        }

        /// <summary>
        /// Llamado por OnlineLobbyService2 (SOLO HOST) cuando la sala está llena.
        /// Abre pre-partida localmente y avisa a todos los clientes.
        /// </summary>
        public void BeginPreMatchAsHost(string matchSceneName)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                Debug.LogWarning("[OnlinePreMatchService] BeginPreMatchAsHost requiere ser host/server.");
                return;
            }

            _pendingMatchSceneName = matchSceneName;
            matchDurationMinutes = MinDurationMinutes;
            stageIndex = 0;
            HookMessaging();
            EnterLocalPreMatch();

            // Perfil del host + roster inicial
            SubmitLocalProfileToServer();
            RebuildRosterFromServerConnections();
            BroadcastRoster();
            BroadcastSettings();

            // Reenvía Enter varias veces: el cliente puede aún no haber registrado handlers
            // en el mismo frame en que se conecta.
            if (_inviteRoutine != null)
                StopCoroutine(_inviteRoutine);
            _inviteRoutine = StartCoroutine(InviteAllClientsRoutine());
        }

        /// <summary>
        /// Host: invita a UN cliente concreto a PreMatch (si se conectó tarde
        /// o se perdió el primer MsgEnter).
        /// </summary>
        public void InviteClientToPreMatch(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (!isActive) return;
            if (clientId == NetworkManager.ServerClientId) return;

            Debug.Log($"[OnlinePreMatchService] InviteClientToPreMatch id={clientId}");
            SendEnterToClient(clientId);
            BroadcastRoster();
            BroadcastSettings();
        }

        /// <summary>SOLO HOST: cambia la duración (2..15) y sincroniza a guests.</summary>
        public void SetMatchDurationMinutes(int minutes)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || !isActive)
                return;

            int clamped = Mathf.Clamp(minutes, MinDurationMinutes, MaxDurationMinutes);
            if (clamped == matchDurationMinutes)
                return;

            matchDurationMinutes = clamped;
            OnSettingsChanged?.Invoke();
            BroadcastSettings();
        }

        /// <summary>SOLO HOST: cambia el escenario (0..2) y sincroniza a guests.</summary>
        public void SetStageIndex(int index)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || !isActive)
                return;

            int clamped = Mathf.Clamp(index, 0, MaxStageIndex);
            if (clamped == stageIndex)
                return;

            stageIndex = clamped;
            OnSettingsChanged?.Invoke();
            BroadcastSettings();
        }

        /// <summary>
        /// Clientes: se llama al recibir MsgEnter (también puede usarlo la UI).
        /// </summary>
        public void BeginPreMatchAsClient(string matchSceneName)
        {
            // Idempotente: si ya estamos en prematch, solo reenviamos perfil
            _pendingMatchSceneName = matchSceneName;
            HookMessaging();

            if (!isActive)
                EnterLocalPreMatch();

            SubmitLocalProfileToServer();
        }

        /// <summary>
        /// Envía una línea de chat. El host la reenvía a todos.
        /// </summary>
        public void SendChat(string message)
        {
            if (!isActive) return;

            string clean = SanitizeChat(message);
            if (string.IsNullOrEmpty(clean)) return;

            string name = GetLocalDisplayName();
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (nm.IsServer)
            {
                // Host escribe directo y reenvía
                PublishChatLocal(name, clean);
                BroadcastNamedMessage(MsgChat, writer =>
                {
                    WriteString(writer, name);
                    WriteString(writer, clean);
                }, sendToHost: false);
            }
            else
            {
                // Cliente → servidor
                SendNamedMessageToServer(MsgChat, writer =>
                {
                    WriteString(writer, name);
                    WriteString(writer, clean);
                });
            }
        }

        /// <summary>
        /// SOLO HOST: lanza la partida (Netcode LoadScene).
        /// </summary>
        public void RequestStartMatch()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                Debug.LogWarning("[OnlinePreMatchService] Solo el host puede iniciar la partida.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_pendingMatchSceneName))
            {
                Debug.LogError("[OnlinePreMatchService] matchSceneName vacío.");
                return;
            }

            if (_startMatchRoutine != null)
            {
                Debug.LogWarning("[OnlinePreMatchService] StartMatch ya en curso.");
                return;
            }

            Debug.Log(
                $"[OnlinePreMatchService] Host starting match -> {_pendingMatchSceneName} " +
                $"duration={matchDurationMinutes}min stage={stageIndex} arenaId={SelectedArenaId}");

            _startMatchRoutine = StartCoroutine(StartMatchRoutine());
        }

        private System.Collections.IEnumerator StartMatchRoutine()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                _startMatchRoutine = null;
                yield break;
            }

            // Pide perfiles frescos (cápsula/color) antes del snapshot.
            BroadcastNamedMessage(MsgRequestProfile, _ => { }, sendToHost: false);
            SubmitLocalProfileToServer();

            // Un frame + margen corto para que lleguen CA_PM_PROFILE y se procese CA_PM_START
            // en clientes ANTES de LoadScene (evita tema chino en guest + modelIds viejos).
            yield return null;
            yield return new WaitForSecondsRealtime(0.15f);

            if (nm == null || !nm.IsServer)
            {
                _startMatchRoutine = null;
                yield break;
            }

            SubmitLocalProfileToServer();
            SnapshotRosterForMatch();
            CommitMatchConfigForOnline();

            // Avisa a clientes (UI + MatchConfig arenaId/duration/stage) ANTES de cargar escena.
            BroadcastNamedMessage(MsgStart, writer =>
            {
                WriteString(writer, _pendingMatchSceneName);
                writer.WriteValueSafe(matchDurationMinutes);
                writer.WriteValueSafe(stageIndex);
            }, sendToHost: false);

            OnMatchStarting?.Invoke();
            CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.PreservePanelAcrossMatch();
            isActive = false;

            // Deja que CustomMessaging entregue MsgStart antes del cambio de escena.
            yield return null;
            yield return new WaitForSecondsRealtime(0.1f);

            if (nm == null || !nm.IsServer || string.IsNullOrWhiteSpace(_pendingMatchSceneName))
            {
                _startMatchRoutine = null;
                yield break;
            }

            Debug.Log(
                $"[OnlinePreMatchService] LoadScene after sync arenaId={SelectedArenaId} " +
                $"scene={_pendingMatchSceneName}");
            nm.SceneManager.LoadScene(_pendingMatchSceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
            _startMatchRoutine = null;
        }

        private void CommitMatchConfigForOnline()
        {
            var cfg = new MatchConfig
            {
                sessionType = SessionType.Online,
                onlineMode = OnlineMode.OneVsOne,
                arenaScene = _pendingMatchSceneName ?? "SceneOnlineMatch",
                arenaId = SelectedArenaId,
                matchDurationMinutes = matchDurationMinutes
            };

            var lobby = OnlineLobbyService2.Instance;
            if (lobby != null && lobby.CurrentRoom != null &&
                lobby.CurrentRoom.mode == OnlineQueueMode.TwoVsTwo)
            {
                cfg.onlineMode = OnlineMode.TwoVsTwo;
            }

            MatchConfigStore.Set(cfg);
            Debug.Log(
                $"[OnlinePreMatchService] MatchConfigStore set duration={cfg.matchDurationMinutes} " +
                $"arenaId={cfg.arenaId} scene={cfg.arenaScene}");
        }

        /// <summary>
        /// Fase D: modelId elegido en PreMatch para un clientId (snapshot al Start).
        /// </summary>
        public bool TryGetModelIdForMatch(ulong clientId, out string modelId)
        {
            if (_matchModelIds.TryGetValue(clientId, out modelId)
                && !string.IsNullOrWhiteSpace(modelId))
                return true;

            for (int i = 0; i < roster.Count; i++)
            {
                var slot = roster[i];
                if (slot == null || !slot.occupied || slot.clientId != clientId)
                    continue;

                modelId = string.IsNullOrWhiteSpace(slot.modelId)
                    ? UserProfile.DefaultModelId
                    : slot.modelId;
                return true;
            }

            modelId = UserProfile.DefaultModelId;
            return false;
        }

        private void SnapshotRosterForMatch()
        {
            _matchModelIds.Clear();
            for (int i = 0; i < roster.Count; i++)
            {
                var slot = roster[i];
                if (slot == null || !slot.occupied)
                    continue;

                string id = string.IsNullOrWhiteSpace(slot.modelId)
                    ? UserProfile.DefaultModelId
                    : slot.modelId;
                _matchModelIds[slot.clientId] = id;
                Debug.Log($"[OnlinePreMatchService] Snapshot clientId={slot.clientId} name='{slot.displayName}' modelId={id}");
            }

            Debug.Log($"[OnlinePreMatchService] Snapshot modelIds for match: {_matchModelIds.Count} players");
        }

        /// <summary>
        /// Cierra el estado local de pre-partida (leave / error).
        /// </summary>
        public void EndPreMatchLocal()
        {
            isActive = false;
            roster = CreateEmptyRoster();
            matchDurationMinutes = MinDurationMinutes;
            stageIndex = 0;
            OnRosterChanged?.Invoke(roster);
            OnSettingsChanged?.Invoke();
        }

        // =====================================================================
        // INTERNO: entrar / perfiles / roster
        // =====================================================================

        private void EnterLocalPreMatch()
        {
            isActive = true;
            roster = CreateEmptyRoster();
            Debug.Log("[OnlinePreMatchService] Enter PreMatch");
            OnPreMatchStarted?.Invoke();
            OnRosterChanged?.Invoke(roster);
        }

        private void SubmitLocalProfileToServer()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            string displayName = GetLocalDisplayName();
            string modelId = GetLocalModelId();
            int slot = GetLocalActiveSlot();

            if (nm.IsServer)
            {
                UpsertPlayer(nm.LocalClientId, displayName, modelId, slot);
                BroadcastRoster();
            }
            else
            {
                SendNamedMessageToServer(MsgProfile, writer =>
                {
                    WriteString(writer, displayName);
                    WriteString(writer, modelId);
                    writer.WriteValueSafe(slot);
                });
            }
        }

        private void RequestProfilesFromAllClients()
        {
            // Al recibir MsgEnter, cada cliente ya envía su perfil.
        }

        private System.Collections.IEnumerator InviteAllClientsRoutine()
        {
            // Varios intentos con pequeño delay para cubrir la race del handler
            for (int attempt = 0; attempt < 5; attempt++)
            {
                yield return new WaitForSecondsRealtime(0.15f);

                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || !isActive)
                    yield break;

                foreach (ulong clientId in nm.ConnectedClientsIds)
                {
                    if (clientId == NetworkManager.ServerClientId)
                        continue;

                    SendEnterToClient(clientId);
                }

                BroadcastRoster();
                BroadcastSettings();
                Debug.Log($"[OnlinePreMatchService] InviteAllClients attempt={attempt + 1}");
            }

            _inviteRoutine = null;
        }

        private void BroadcastSettings()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null)
                return;

            BroadcastNamedMessage(MsgSettings, writer =>
            {
                writer.WriteValueSafe(matchDurationMinutes);
                writer.WriteValueSafe(stageIndex);
            }, sendToHost: false);

            Debug.Log(
                $"[OnlinePreMatchService] Settings broadcast duration={matchDurationMinutes} stage={stageIndex}");
        }

        private void ApplySettings(int duration, int stage)
        {
            matchDurationMinutes = Mathf.Clamp(duration, MinDurationMinutes, MaxDurationMinutes);
            stageIndex = Mathf.Clamp(stage, 0, MaxStageIndex);
            OnSettingsChanged?.Invoke();
            Debug.Log(
                $"[OnlinePreMatchService] Settings applied duration={matchDurationMinutes} stage={stageIndex}");
        }

        private static string ResolveArenaId(int index)
        {
            if (index < 0 || index >= StageArenaIds.Length)
                return StageArenaIds[0];
            return StageArenaIds[index];
        }

        private void SendEnterToClient(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            WriteString(writer, _pendingMatchSceneName ?? "");
            nm.CustomMessagingManager.SendNamedMessage(MsgEnter, clientId, writer);
        }

        private void RebuildRosterFromServerConnections()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            // Marca ocupados los clientIds conectados; nombres se rellenan con perfiles
            var connected = new List<ulong>(nm.ConnectedClientsIds);
            connected.Sort();

            var newRoster = CreateEmptyRoster();
            for (int i = 0; i < connected.Count && i < MaxPlayers; i++)
            {
                ulong id = connected[i];
                // Conserva datos si ya los teníamos
                var existing = FindByClientId(id);
                if (existing != null && existing.occupied)
                {
                    newRoster[i] = existing;
                }
                else
                {
                    newRoster[i] = new PreMatchPlayerSlot
                    {
                        clientId = id,
                        displayName = id == nm.LocalClientId ? GetLocalDisplayName() : $"Player {id}",
                        modelId = id == nm.LocalClientId ? GetLocalModelId() : UserProfile.DefaultModelId,
                        activeSlotIndex = id == nm.LocalClientId ? GetLocalActiveSlot() : 0,
                        occupied = true
                    };
                }
            }

            roster = newRoster;
        }

        private void UpsertPlayer(ulong clientId, string displayName, string modelId, int activeSlot)
        {
            RebuildRosterFromServerConnections();

            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].occupied && roster[i].clientId == clientId)
                {
                    roster[i].displayName = displayName;
                    roster[i].modelId = string.IsNullOrWhiteSpace(modelId)
                        ? UserProfile.DefaultModelId
                        : modelId;
                    roster[i].activeSlotIndex = activeSlot;
                    break;
                }
            }

            OnRosterChanged?.Invoke(roster);
        }

        private void BroadcastRoster()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
                return;

            BroadcastNamedMessage(MsgRoster, writer =>
            {
                writer.WriteValueSafe(roster.Count);
                for (int i = 0; i < roster.Count; i++)
                {
                    var p = roster[i];
                    writer.WriteValueSafe(p.occupied);
                    writer.WriteValueSafe(p.clientId);
                    WriteString(writer, p.displayName ?? "");
                    WriteString(writer, p.modelId ?? "");
                    writer.WriteValueSafe(p.activeSlotIndex);
                }
            }, sendToHost: true);
        }

        private void ApplyRosterFromReader(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int count);
            var list = CreateEmptyRoster();

            for (int i = 0; i < count && i < MaxPlayers; i++)
            {
                reader.ReadValueSafe(out bool occupied);
                reader.ReadValueSafe(out ulong clientId);
                string displayName = ReadString(reader);
                string modelId = ReadString(reader);
                reader.ReadValueSafe(out int activeSlot);

                list[i] = new PreMatchPlayerSlot
                {
                    occupied = occupied,
                    clientId = clientId,
                    displayName = displayName,
                    modelId = modelId,
                    activeSlotIndex = activeSlot
                };
            }

            roster = list;
            OnRosterChanged?.Invoke(roster);
            Debug.Log($"[OnlinePreMatchService] Roster updated. occupied={CountOccupied()}");
        }

        private void PublishChatLocal(string displayName, string message)
        {
            OnChatMessage?.Invoke(displayName, message);
        }

        // =====================================================================
        // CustomMessaging hooks
        // =====================================================================

        private void HookMessaging()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (_messagingHooked) return;

            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgEnter, HandleEnterMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgProfile, HandleProfileMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgRoster, HandleRosterMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgChat, HandleChatMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgStart, HandleStartMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgHello, HandleHelloMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgSettings, HandleSettingsMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgRequestProfile, HandleRequestProfileMessage);
            _messagingHooked = true;
            Debug.Log("[OnlinePreMatchService] CustomMessaging hooks OK");
        }

        private void UnhookMessaging()
        {
            if (!_messagingHooked)
                return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.CustomMessagingManager != null)
            {
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgEnter);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgProfile);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgRoster);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgChat);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgStart);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgHello);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgSettings);
                nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgRequestProfile);
            }

            _messagingHooked = false;
        }

        private void HandleEnterMessage(ulong senderId, FastBufferReader reader)
        {
            // Solo clientes remotos deberían recibir esto del host
            string sceneName = ReadString(reader);
            Debug.Log($"[OnlinePreMatchService] MsgEnter from {senderId} scene={sceneName}");
            BeginPreMatchAsClient(sceneName);
        }

        private void HandleHelloMessage(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            string displayName = ReadString(reader);
            string modelId = ReadString(reader);
            reader.ReadValueSafe(out int activeSlot);

            Debug.Log($"[OnlinePreMatchService] MsgHello from {senderId} name='{displayName}'");

            UpsertPlayer(senderId, displayName, modelId, activeSlot);

            // Si ya estamos en PreMatch, reinvitar. Si no, el LobbyService lo abrirá al detectar sala llena.
            if (isActive)
            {
                InviteClientToPreMatch(senderId);
                BroadcastRoster();
                BroadcastSettings();
            }
        }

        private void HandleSettingsMessage(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int duration);
            reader.ReadValueSafe(out int stage);
            ApplySettings(duration, stage);
        }

        private void HandleProfileMessage(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            string displayName = ReadString(reader);
            string modelId = ReadString(reader);
            reader.ReadValueSafe(out int activeSlot);

            Debug.Log($"[OnlinePreMatchService] Profile from {senderId}: '{displayName}' model={modelId}");
            UpsertPlayer(senderId, displayName, modelId, activeSlot);
            BroadcastRoster();
        }

        private void HandleRosterMessage(ulong senderId, FastBufferReader reader)
        {
            ApplyRosterFromReader(reader);
        }

        private void HandleChatMessage(ulong senderId, FastBufferReader reader)
        {
            string displayName = ReadString(reader);
            string message = ReadString(reader);
            message = SanitizeChat(message);
            if (string.IsNullOrEmpty(message)) return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsServer)
            {
                // Host reenvía a todos (incluido él vía sendToHost)
                PublishChatLocal(displayName, message);
                BroadcastNamedMessage(MsgChat, writer =>
                {
                    WriteString(writer, displayName);
                    WriteString(writer, message);
                }, sendToHost: false);
            }
            else
            {
                PublishChatLocal(displayName, message);
            }
        }

        private void HandleStartMessage(ulong senderId, FastBufferReader reader)
        {
            string sceneName = ReadString(reader);
            _pendingMatchSceneName = sceneName;

            reader.ReadValueSafe(out int duration);
            reader.ReadValueSafe(out int stage);
            ApplySettings(duration, stage);
            CommitMatchConfigForOnline();

            Debug.Log($"[OnlinePreMatchService] MsgStart scene={sceneName} arenaId={SelectedArenaId}");
            isActive = false;
            OnMatchStarting?.Invoke();
            CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.PreservePanelAcrossMatch();
            // La carga de escena la hace el host con Netcode SceneManager (sincroniza sola).
        }

        private void HandleRequestProfileMessage(ulong senderId, FastBufferReader reader)
        {
            // Host pide reenviar cápsula activa antes del snapshot de start.
            Debug.Log("[OnlinePreMatchService] MsgRequestProfile -> SubmitLocalProfileToServer");
            SubmitLocalProfileToServer();
        }

        // =====================================================================
        // Helpers de envío / serialización
        // =====================================================================

        private void SendNamedMessageToServer(string messageName, Action<FastBufferWriter> write)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;

            using var writer = new FastBufferWriter(512, Allocator.Temp);
            write(writer);
            nm.CustomMessagingManager.SendNamedMessage(messageName, NetworkManager.ServerClientId, writer);
        }

        private void BroadcastNamedMessage(string messageName, Action<FastBufferWriter> write, bool sendToHost)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;

            using var writer = new FastBufferWriter(1024, Allocator.Temp);
            write(writer);

            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                if (!sendToHost && clientId == NetworkManager.ServerClientId)
                    continue;

                // El host aplica localmente fuera de este bucle cuando hace falta
                if (clientId == NetworkManager.ServerClientId)
                    continue;

                nm.CustomMessagingManager.SendNamedMessage(messageName, clientId, writer);
            }

            // Si sendToHost, el caller ya habrá aplicado el efecto local (roster/chat/start).
            // Para roster lo aplicamos también en el host aquí:
            if (sendToHost && messageName == MsgRoster)
            {
                // Releer no es necesario: el host ya tiene roster en memoria.
                OnRosterChanged?.Invoke(roster);
            }
        }

        private static void WriteString(FastBufferWriter writer, string value)
        {
            value ??= "";
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            writer.WriteValueSafe(bytes.Length);
            if (bytes.Length > 0)
                writer.WriteBytesSafe(bytes);
        }

        private static string ReadString(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int len);
            if (len <= 0) return "";
            byte[] bytes = new byte[len];
            reader.ReadBytesSafe(ref bytes, len);
            return Encoding.UTF8.GetString(bytes);
        }

        private static string SanitizeChat(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return "";
            string t = message.Trim();
            if (t.Length > MaxChatLen)
                t = t.Substring(0, MaxChatLen);
            return t;
        }

        private static string GetLocalDisplayName()
        {
            var data = UserDataManager.EnsureInstance();
            if (!data.IsLoaded)
                data.LoadOrCreateForCurrentUser();

            if (!string.IsNullOrWhiteSpace(data.DisplayName))
                return data.DisplayName;

            if (AuthSession.Instance != null && !string.IsNullOrWhiteSpace(AuthSession.Instance.DisplayName))
                return AuthSession.Instance.DisplayName;

            return "Player";
        }

        private static string GetLocalModelId()
        {
            var data = UserDataManager.EnsureInstance();
            if (!data.IsLoaded)
                data.LoadOrCreateForCurrentUser();
            return data.ActiveModelId;
        }

        private static int GetLocalActiveSlot()
        {
            var data = UserDataManager.EnsureInstance();
            if (!data.IsLoaded)
                data.LoadOrCreateForCurrentUser();
            return data.ActiveSlotIndex;
        }

        private PreMatchPlayerSlot FindByClientId(ulong clientId)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].occupied && roster[i].clientId == clientId)
                    return roster[i];
            }
            return null;
        }

        private int CountOccupied()
        {
            int n = 0;
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].occupied) n++;
            return n;
        }

        private static List<PreMatchPlayerSlot> CreateEmptyRoster()
        {
            var list = new List<PreMatchPlayerSlot>(MaxPlayers);
            for (int i = 0; i < MaxPlayers; i++)
                list.Add(PreMatchPlayerSlot.Empty());
            return list;
        }
    }
}
