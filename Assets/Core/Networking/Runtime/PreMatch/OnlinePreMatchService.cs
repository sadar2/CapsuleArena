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
    /// PROPÃ“SITO:
    /// Servicio de sala previa a la partida (Pre-Match / Staging) para CapsuleArena.
    /// Opera como fase intermedia entre la sala de emparejamiento llena y la carga de la escena de juego.
    /// Responsabilidades principales:
    /// 1. Sincroniza la lista de jugadores (Roster con nombres y cÃ¡psulas seleccionadas) entre Host y Clientes.
    /// 2. Coordina la selecciÃ³n de duraciÃ³n del partido (2 a 15 minutos) y escenario/arena elegida por el Host.
    /// 3. Retransmite los mensajes de texto del chat de sala en tiempo real.
    /// 4. EfectÃºa un snapshot autoritativo de los modelos cosmÃ©ticos antes de iniciar el cambio de escena.
    ///
    /// COMUNICACIÃ“N LIGERA (SIN PREFABS DE RED ADICIONALES):
    /// Emplea el sistema <see cref="CustomMessagingManager"/> de Netcode mediante mensajes con nombre binarios
    /// (FastBufferWriter / FastBufferReader), evitando tener que registrar prefabs NetworkObject extras.
    ///
    /// PROTOCOLO DE MENSAJES CUSTOM:
    /// - CA_PM_ENTER: El host notifica a los clientes que la sala pre-partida estÃ¡ activa.
    /// - CA_PM_PROFILE: Los clientes informan al host su nombre y modelo de cÃ¡psula.
    /// - CA_PM_ROSTER: El host difunde a todos los clientes la lista completa y actualizada de jugadores.
    /// - CA_PM_CHAT: Mensajes de texto retransmitidos por el host a toda la sala.
    /// - CA_PM_SETTINGS: Sincroniza la duraciÃ³n y el escenario seleccionados por el anfitriÃ³n.
    /// - CA_PM_START: El host avisa de la inminente transiciÃ³n hacia la escena de juego autoritativa.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Instanciado dinÃ¡micamente como Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>)
    /// mediante <see cref="EnsureInstance"/> o adjunto al GameObject gestor de red.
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
        private const string MsgHello = "CA_PM_HELLO";
        private const string MsgSettings = "CA_PM_SETTINGS";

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
        /// Copia congelada del modelId por clientId tomada al iniciar la partida.
        /// </summary>
        private readonly Dictionary<ulong, string> _matchModelIds = new();

        /// <summary>Indica si la sala previa se encuentra activa.</summary>
        public bool IsActive => isActive;

        /// <summary>Lista de solo lectura con los slots de jugadores actuales.</summary>
        public IReadOnlyList<PreMatchPlayerSlot> Roster => roster;

        /// <summary>DuraciÃ³n configurada del partido en minutos.</summary>
        public int MatchDurationMinutes => matchDurationMinutes;

        /// <summary>Ãndice del escenario seleccionado (0 = ChineseCastle, 1 = JapaneseHood, 2 = OldRuins).</summary>
        public int StageIndex => stageIndex;

        /// <summary>Identificador canÃ³nico de la arena seleccionada.</summary>
        public string SelectedArenaId => ResolveArenaId(stageIndex);

        /// <summary>Evento emitido al acceder a la sala de espera pre-partida.</summary>
        public event Action OnPreMatchStarted;

        /// <summary>Evento emitido cuando se modifica el roster de jugadores.</summary>
        public event Action<IReadOnlyList<PreMatchPlayerSlot>> OnRosterChanged;

        /// <summary>Evento emitido al recibir un mensaje de chat (remitente, texto).</summary>
        public event Action<string, string> OnChatMessage;

        /// <summary>Evento emitido al cambiar la duraciÃ³n o escenario de la partida.</summary>
        public event Action OnSettingsChanged;

        /// <summary>Evento emitido inmediatamente antes de ejecutar el cambio de escena.</summary>
        public event Action OnMatchStarting;

        /// <summary>
        /// Asegura la existencia del servicio persistente en la jerarquÃ­a de Unity.
        /// </summary>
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
        // API PÃšBLICA
        // =====================================================================

        /// <summary>
        /// Registra los manejadores de mensajerÃ­a con nombre en el CustomMessagingManager.
        /// Debe invocarse tras el arranque de Host o Cliente.
        /// </summary>
        public void PrepareForNetworkSession()
        {
            UnhookMessaging();
            HookMessaging();
        }

        /// <summary>
        /// Desvincula los manejadores de mensajes y restablece los estados locales al finalizar la sesiÃ³n.
        /// </summary>
        public void NotifyNetworkSessionEnded()
        {
            UnhookMessaging();
            EndPreMatchLocal();
        }

        /// <summary>
        /// Notifica que el cliente local se ha conectado y solicita el estado de la pre-partida al Host.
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

            SubmitLocalProfileToServer();
        }

        /// <summary>
        /// Inicia la fase previa como Host cuando la sala del lobby alcanza el cupo mÃ¡ximo.
        /// </summary>
        /// <param name="matchSceneName">Nombre de la escena de juego a cargar tras finalizar la espera.</param>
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

            SubmitLocalProfileToServer();
            RebuildRosterFromServerConnections();
            BroadcastRoster();
            BroadcastSettings();

            if (_inviteRoutine != null)
                StopCoroutine(_inviteRoutine);
            _inviteRoutine = StartCoroutine(InviteAllClientsRoutine());
        }

        /// <summary>
        /// Invita a un cliente especÃ­fico a la sala de espera en caso de conexiÃ³n rezagada.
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

        /// <summary>
        /// Configura la duraciÃ³n del partido en minutos (solo ejecutable por el Host).
        /// </summary>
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

        /// <summary>
        /// Selecciona el escenario activo (solo ejecutable por el Host).
        /// </summary>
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
        /// Inicializa el estado de pre-partida en un cliente al recibir el aviso del anfitriÃ³n.
        /// </summary>
        public void BeginPreMatchAsClient(string matchSceneName)
        {
            _pendingMatchSceneName = matchSceneName;
            HookMessaging();

            if (!isActive)
                EnterLocalPreMatch();

            SubmitLocalProfileToServer();
        }

        /// <summary>
        /// EnvÃ­a una lÃ­nea de chat de texto para su retransmisiÃ³n por la sala.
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
                PublishChatLocal(name, clean);
                BroadcastNamedMessage(MsgChat, writer =>
                {
                    WriteString(writer, name);
                    WriteString(writer, clean);
                }, sendToHost: false);
            }
            else
            {
                SendNamedMessageToServer(MsgChat, writer =>
                {
                    WriteString(writer, name);
                    WriteString(writer, clean);
                });
            }
        }

        /// <summary>
        /// Solicita el inicio formal del partido (exclusivo para el Host).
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
                Debug.LogError("[OnlinePreMatchService] matchSceneName vacÃ­o.");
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

        /// <summary>
        /// Corrutina de sincronizaciÃ³n previa a la carga de la escena.
        /// Asegura que todos los perfiles de cosmÃ©ticos y parÃ¡metros de arena se distribuyan antes de cambiar de escena.
        /// </summary>
        private System.Collections.IEnumerator StartMatchRoutine()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                _startMatchRoutine = null;
                yield break;
            }

            BroadcastNamedMessage(MsgRequestProfile, _ => { }, sendToHost: false);
            SubmitLocalProfileToServer();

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

            BroadcastNamedMessage(MsgStart, writer =>
            {
                WriteString(writer, _pendingMatchSceneName);
                writer.WriteValueSafe(matchDurationMinutes);
                writer.WriteValueSafe(stageIndex);
            }, sendToHost: false);

            OnMatchStarting?.Invoke();
            CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.PreservePanelAcrossMatch();
            isActive = false;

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

        /// <summary>
        /// Graba la configuraciÃ³n del partido en <see cref="MatchConfigStore"/> para su lectura por la escena de juego.
        /// </summary>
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
        /// Recupera el modelo cosmÃ©tico asignado a un cliente determinado a partir de la foto fija (snapshot) de inicio.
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
        /// Restablece el estado local de pre-partida y limpia el roster de jugadores.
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

        private void UpsertPlayer(ulong clientId, string displayName, string modelId, int slotIndex)
        {
            var existing = FindByClientId(clientId);
            if (existing != null)
            {
                existing.displayName = displayName;
                existing.modelId = modelId;
                existing.activeSlotIndex = slotIndex;
                existing.occupied = true;
                return;
            }

            for (int i = 0; i < roster.Count; i++)
            {
                if (!roster[i].occupied)
                {
                    roster[i].clientId = clientId;
                    roster[i].displayName = displayName;
                    roster[i].modelId = modelId;
                    roster[i].activeSlotIndex = slotIndex;
                    roster[i].occupied = true;
                    return;
                }
            }
        }

        private void RebuildRosterFromServerConnections()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            var activeIds = new HashSet<ulong>(nm.ConnectedClientsIds);
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].occupied && !activeIds.Contains(roster[i].clientId))
                    roster[i] = PreMatchPlayerSlot.Empty();
            }
        }

        private System.Collections.IEnumerator InviteAllClientsRoutine()
        {
            var wait = new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 4; i++)
            {
                if (!isActive) yield break;
                BroadcastEnter();
                BroadcastSettings();
                yield return wait;
            }
            _inviteRoutine = null;
        }

        private void BroadcastEnter()
        {
            BroadcastNamedMessage(MsgEnter, writer =>
            {
                WriteString(writer, _pendingMatchSceneName);
            }, sendToHost: false);
        }

        private void SendEnterToClient(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            WriteString(writer, _pendingMatchSceneName);
            nm.CustomMessagingManager.SendNamedMessage(MsgEnter, clientId, writer);
        }

        private void BroadcastRoster()
        {
            BroadcastNamedMessage(MsgRoster, writer =>
            {
                writer.WriteValueSafe(CountOccupied());
                for (int i = 0; i < roster.Count; i++)
                {
                    var s = roster[i];
                    if (!s.occupied) continue;
                    writer.WriteValueSafe(s.clientId);
                    WriteString(writer, s.displayName);
                    WriteString(writer, s.modelId);
                    writer.WriteValueSafe(s.activeSlotIndex);
                }
            }, sendToHost: true);
        }

        private void BroadcastSettings()
        {
            BroadcastNamedMessage(MsgSettings, writer =>
            {
                writer.WriteValueSafe(matchDurationMinutes);
                writer.WriteValueSafe(stageIndex);
            }, sendToHost: true);
        }

        private void ApplyRosterFromReader(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int count);
            var fresh = CreateEmptyRoster();

            for (int i = 0; i < count && i < MaxPlayers; i++)
            {
                reader.ReadValueSafe(out ulong cid);
                string dname = ReadString(reader);
                string mid = ReadString(reader);
                reader.ReadValueSafe(out int slot);

                fresh[i].clientId = cid;
                fresh[i].displayName = dname;
                fresh[i].modelId = mid;
                fresh[i].activeSlotIndex = slot;
                fresh[i].occupied = true;
            }

            roster = fresh;
            OnRosterChanged?.Invoke(roster);
        }

        private void ApplySettings(int duration, int stage)
        {
            matchDurationMinutes = Mathf.Clamp(duration, MinDurationMinutes, MaxDurationMinutes);
            stageIndex = Mathf.Clamp(stage, 0, MaxStageIndex);
            OnSettingsChanged?.Invoke();
        }

        private static string ResolveArenaId(int stage)
        {
            int idx = Mathf.Clamp(stage, 0, StageArenaIds.Length - 1);
            return StageArenaIds[idx];
        }

        private void PublishChatLocal(string displayName, string message)
        {
            OnChatMessage?.Invoke(displayName, message);
        }

        // =====================================================================
        // Handlers de CustomMessaging
        // =====================================================================

        private void HookMessaging()
        {
            if (_messagingHooked) return;
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;

            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgEnter, HandleEnterMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgHello, HandleHelloMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgProfile, HandleProfileMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgRoster, HandleRosterMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgChat, HandleChatMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgSettings, HandleSettingsMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgStart, HandleStartMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgRequestProfile, HandleRequestProfileMessage);

            _messagingHooked = true;
            Debug.Log("[OnlinePreMatchService] CustomMessaging hooks registrados");
        }

        private void UnhookMessaging()
        {
            if (!_messagingHooked) return;
            _messagingHooked = false;

            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;

            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgEnter);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgHello);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgProfile);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgRoster);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgChat);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgSettings);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgStart);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgRequestProfile);
        }

        private void HandleSettingsMessage(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int duration);
            reader.ReadValueSafe(out int stage);
            ApplySettings(duration, stage);
        }

        private void HandleEnterMessage(ulong senderId, FastBufferReader reader)
        {
            string sceneName = ReadString(reader);
            Debug.Log($"[OnlinePreMatchService] MsgEnter recibido scene={sceneName}");
            BeginPreMatchAsClient(sceneName);
        }

        private void HandleHelloMessage(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            string dname = ReadString(reader);
            string mid = ReadString(reader);
            reader.ReadValueSafe(out int slot);

            Debug.Log($"[OnlinePreMatchService] MsgHello from sender={senderId} name='{dname}' modelId='{mid}' slot={slot}");
            UpsertPlayer(senderId, dname, mid, slot);
            SendEnterToClient(senderId);
            BroadcastRoster();
            BroadcastSettings();
        }

        private void HandleProfileMessage(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            string dname = ReadString(reader);
            string mid = ReadString(reader);
            reader.ReadValueSafe(out int slot);

            UpsertPlayer(senderId, dname, mid, slot);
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
        }

        private void HandleRequestProfileMessage(ulong senderId, FastBufferReader reader)
        {
            Debug.Log("[OnlinePreMatchService] MsgRequestProfile -> SubmitLocalProfileToServer");
            SubmitLocalProfileToServer();
        }

        // =====================================================================
        // Helpers de envÃ­o / serializaciÃ³n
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

                if (clientId == NetworkManager.ServerClientId)
                    continue;

                nm.CustomMessagingManager.SendNamedMessage(messageName, clientId, writer);
            }

            if (sendToHost && messageName == MsgRoster)
            {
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