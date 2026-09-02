# TFG FASE 13 — Online real (Unity Relay + internet)

**Estado:** implementada (agosto 2026). Cierra el alcance del TFG junto con `TFG CIERRE_Y_FUTURAS_MEJORAS.md`.  
**Memoria (Word):** `TFG FASE 13_Relay_Internet.docx` (mismo contenido, formato para el tribunal).  
La profundidad de producto no avanza más: pulido de release y afinado de gameplay sí; Android táctil = fase de mejoras si hay tiempo.  
**Rama cliente:** `release/fase11-BasicGamePlay`.  
**Backend (cambios menores):** repo `CapsuleArena-Server`. Ver `DOCUMENTACION PARTE BACKEND/TFG FASE 13_Relay_Auth_Salas.md`.

**Precondiciones:** Fase 8–9 (cuentas, HTTPS/WSS, directorio de salas) y online LAN de Fases 7/11 (Netcode host P2P, PreMatch, `SceneOnlineMatch`). Proyecto UGS enlazado.

| Campo UGS | Valor |
|-----------|--------|
| Proyecto | CapsuleArena |
| Organización | `sadar2` |
| `cloudProjectId` | `8ebb0e90-4d04-4723-8f74-f3f52cc17b99` |

**Paquetes Unity:** `com.unity.netcode.gameobjects` 2.9.2 (ya en Fases 7–11) + **`com.unity.services.multiplayer` 1.1.6** (nuevo en esta fase; arrastra Authentication, QoS y Relay).

---

## Objetivo

Que un segundo jugador **fuera de la LAN** entre al lobby y a la partida **sin reenviar UDP 7777–7826** y **sin depender de que el host tenga IP pública en el PC**. El tráfico de **Netcode** pasa por **Unity Relay**. Login, listado de salas, heartbeat, reportes y rankings **siguen en el backend propio**.

Esta fase **no** cambia el gameplay ni el PreMatch: misma escena `SceneOnlineMatch`, mismos RPCs, mismo host-authoritative.

---

## El problema que cierra

Hasta Fase 11 el online era **P2P UDP** sobre Unity Transport:

1. El host publica su IP LAN y un puerto libre (7777–7826) en `POST /rooms`.
2. El guest hace `StartClient` contra esa IP:puerto.
3. Eso **solo funciona en la misma red** (o con redirección UDP en el router **y** sin CGNAT).

Abrir **un solo puerto TCP 8443** hacia la VM Linux **nunca** bastó para la partida: el proceso Unity del host vive en el PC Windows, no en Docker. El backend es un **directorio de salas**, no un dedicated server de simulación.

Opciones descartadas en el TFG:

| Opción | Por qué no |
|--------|------------|
| Dedicated server Netcode en la VM | Fuera de alcance (simulación, ticks, despliegue, coste). |
| UDP hole punching propio | Frágil con CGNAT; no es el tema del TFG. |
| Redirigir UDP 7777 al PC host | Exige IP pública en el PC, puerto distinto por partida, y falla con CGNAT del ISP. |

**Decisión:** Unity Relay (UGS). El host y el guest se conectan a un servidor de retransmisión de Unity; el join code se publica en el campo `address` de la sala del backend.

---

## Dos canales (no confundir)

CapsuleArena online usa **dos redes distintas**. Relay **no** sustituye al backend.

```
                    ┌─────────────────────────────────────┐
  Login / salas /   │  Backend propio (Fases 8–9)         │
  rankings / WS     │  https://HOST:8443  (Nginx TLS)     │
                    │  wss://HOST:8443/ws                 │
                    │  VM Linux + Docker                  │
                    └─────────────────────────────────────┘
                                      ▲
                                      │  REST + WebSocket
                                      │  token CapsuleArena (64 hex)
                 Unity cliente (host y guest)
                                      │
                                      │  Netcode (Unity Transport)
                                      ▼
                    ┌─────────────────────────────────────┐
  Partida 1v1/2v2   │  Unity Relay (UGS)                  │
  PreMatch + match  │  DTLS, join code de 6 caracteres    │
                    │  address de sala = "relay:XXXXXX"   │
                    └─────────────────────────────────────┘
```

| Canal | Qué transporta | Cómo sale a internet |
|-------|----------------|----------------------|
| **API + WebSocket** | Login, `GET /rooms`, `POST /rooms`, join/leave, heartbeat, report, rankings, sesión WS | El cliente debe alcanzar `BackendConfig` (LAN `192.168.1.73:8443` o IP pública + NAT TCP 8443). Relay **no** interviene. |
| **Partida Netcode** | Aprobación de conexión, PreMatch, carga de escena, inputs, pelota, goles, timer | **Unity Relay**. Si Allocate/Join falla → **fallback LAN** (UDP 7777–7826), igual que Fase 11. |

Implicación para la memoria: un amigo **fuera de casa** necesita **las dos cosas**: alcanzar la API (8443 público o VPN) **y** Relay activo. Si solo hay Relay y la API sigue en `.73`, el remoto no puede ni listar salas.

---

## Qué es Unity Relay (concepto)

1. El **host** pide una *allocation* a UGS: `RelayService.CreateAllocationAsync(extraPeers)`.
2. `extraPeers = maxPlayers - 1` (1v1 → 1; 2v2 → 3). El host no cuenta como peer extra.
3. UGS devuelve endpoints del relay + un **join code** corto (`GetJoinCodeAsync`).
4. El host configura `UnityTransport.SetRelayServerData(..., "dtls")` y hace `StartHost` **sin** `SetConnectionData` LAN.
5. El **guest** lee el join code, `JoinAllocationAsync`, configura el mismo transport y `StartClient` **sin** pisar esos datos con una IP:puerto.

Prefijo de contrato con el backend: `relay:` + join code. Ejemplo: `relay:ABC12D`.

Dos identidades distintas (importante en el TFG):

| Identidad | Para qué | Cómo se obtiene |
|-----------|----------|-----------------|
| **Sesión CapsuleArena** | API, WS, salas, rankings | Login email/password → token 64 hex en `AuthSession` |
| **UGS Anonymous** | Solo Relay / servicios Unity | `UnityServices.InitializeAsync` + `AuthenticationService.SignInAnonymouslyAsync` |

La cuenta del juego **no** es la cuenta de Unity. El sign-in anónimo es un requisito de UGS, no un segundo login de usuario.

---

## Flujo completo

Tras el login (Fase 8–9) el jugador está en MainMenu. Crear / unirse a sala es el mismo UI que en LAN.

### Host (crear sala)

```
1. OnlineLobbyService2.CreateRoom(nombre, modo, password)
2. UnityRelaySession.CreateHostAllocation(maxPlayers)
      → Initialize UGS + SignInAnonymously (si hace falta)
      → CreateAllocationAsync + GetJoinCodeAsync
      → UnityTransport.SetRelayServerData (DTLS)
3a. OK  → address = "relay:<joinCode>"
           port   = 7777   (placeholder; Relay no usa UDP local)
           bindLan = false
3b. FALLO → fallback LAN:
           address = IP LAN (PortUtility.GetAdvertisedLanAddress)
           port    = UDP libre 7777–7826
           bindLan = true
4. Releer token CapsuleArena (por si UGS tocó headers HTTP)
5. POST /rooms  { name, maxPlayers, password, address, port }
6. NetworkSessionManager.StartHostWithPassword(..., bindLan)
      bindLan=false → NO llama SetConnectionData (conserva Relay)
      bindLan=true  → SetConnectionData("0.0.0.0", port)
7. Heartbeat cada 10 s, HookNetcode, PrepareForNetworkSession
8. Estado InLobby. Espera a que ConnectedClients.Count == maxPlayers
9. Lobby lleno → OnlinePreMatchService.BeginPreMatchAsHost
10. Host pulsa Play → LoadScene("SceneOnlineMatch")  (igual que Fase 10–11)
```

Si `StartHost` falla **después** de `POST /rooms`, se hace `DELETE` de la sala (rollback) para no dejar un fantasma en el listado.

### Guest (unirse)

```
1. GET /rooms → elige sala (address empieza por "relay:" o es IPv4)
2. POST /rooms/:id/join  (password de sala, no el join code)
3. Si address es relay:
      UnityRelaySession.JoinAllocation(joinCode)
      StartClientWithPassword(..., configureEndpoint: false)
      timeout de conexión 25 s
   Si no (LAN):
      StartClientWithPassword(address, port)  → SetConnectionData
      timeout 12 s
4. Si Join Relay o StartClient fallan → LeaveRoom + Fail
5. IsConnectedClient → NotifyLocalClientConnected → PreMatch
```

El guest **no** escribe el join code a mano. Lo obtiene del directorio de salas, igual que antes obtenía la IP LAN.

### Tras el lobby (sin cambios de diseño)

`HandleClientConnected` (host): cuando `ConnectedClients.Count == maxPlayers` entra PreMatch. Chat, roster, duración y escenario (`CA_PM_SETTINGS`) son los de Fase 10. La partida, goles, timer y reporte son los de Fase 11. Relay solo cambia **cómo se abre el socket Netcode**.

---

## Contrato de sala (`address` / `port`)

El backend **no entiende Relay**. Sigue guardando `host_address` (string) y `host_port` (int). El cliente codifica el modo de conexión en esos campos.

| Modo | `address` publicado | `port` en POST | Uso real del puerto |
|------|---------------------|----------------|---------------------|
| Relay | `relay:XXXXXX` | **7777** (placeholder) | Ninguno. Zod exige `port >= 1`; no se puede enviar 0. |
| LAN (fallback) | IPv4 LAN, p.ej. `192.168.1.73` | UDP real 7777–7826 | Unity Transport escucha en `0.0.0.0:port`. |

Al **leer** una sala Relay, `ToDescriptor` pone `port = 0` en memoria: el guest nunca llama `SetConnectionData`. El 7777 de la API es ruido necesario para pasar validación.

Longitud: join code UGS típico 6 caracteres → `relay:` + código cabe en `max(64)` de Zod.

---

## Archivos Unity

| Archivo | Papel en Fase 13 |
|---------|------------------|
| `Packages/manifest.json` | Dependencia `com.unity.services.multiplayer` 1.1.6 |
| `Assets/Core/Networking/Runtime/Relay/UnityRelaySession.cs` | **Nuevo.** Allocate/Join, prefijo `relay:`, DTLS, `SetRelayServerData` |
| `Assets/Core/Networking/Runtime/OnlineLobbyService2.cs` | Host: Relay primero, fallback LAN, `POST /rooms`, timeout 25 s. Guest: detecta prefijo y JoinAllocation. Relee token tras Allocate. |
| `Assets/Core/Networking/Session/NetworkSessionManager.cs` | `StartHostWithPassword(..., bindLan)` y `StartClientWithPassword(..., configureEndpoint)` para **no pisar** Relay con `SetConnectionData` |
| `Assets/Core/Auth/Backend/AccountApiClient.cs` | Cada JSON autenticado envía `Authorization: Bearer` **y** `X-Session-Token` (token CapsuleArena) |
| `Assets/Core/Auth/Backend/AccountApiModels.cs` | `VALIDATION_ERROR` genérico (no “email/password”); evita el mensaje de login al fallar `port`/`address` |
| `Assets/UI/PanelTransitionController.cs` | El fade **no** hace DDOL de `UIController` (objeto raíz). Evita `panelRoot null` al llenarse el lobby |
| `Assets/UI/Networking/OnlinePreMatchPanelController.cs` | `ResolvePanelPreMatch()` si se pierde la referencia (también inactivos) |

**No se tocan** (siguen igual que LAN): `OnlinePreMatchService`, `NetworkMatchBootstrapOnline`, reportes, rankings, `BackendConfig` (host/puerto TLS).

### `UnityRelaySession` (API)

- `AddressPrefix = "relay:"`
- `ConnectionType = "dtls"`
- `IsRelayAddress` / `FormatAddress` / `TryGetJoinCode`
- Corrutinas `CreateHostAllocation` / `JoinAllocation` (el lobby es coroutine, no async void)

### `NetworkSessionManager` (por qué dos flags)

Antes, `StartHost` siempre hacía `SetConnectionData("0.0.0.0", port)` y el cliente `SetConnectionData(ip, port)`. Eso **borra** `SetRelayServerData`. Los flags:

- `bindLan == false` → host: solo `StartHost()`.
- `configureEndpoint == false` → client: solo payload de password + `StartClient()`.

Connection Approval (password de sala en `ConnectionData`) **sigue activo** en Relay y en LAN.

---

## Dashboard UGS (una vez)

Proyecto **CapsuleArena** (`8ebb0e90-4d04-4723-8f74-f3f52cc17b99`):

1. **Authentication** → proveedor **Anonymous** activado.
2. **Multiplayer / Relay** activado en el entorno que usa el Editor/build (Production).
3. Abrir el proyecto una vez para que Package Manager resuelva `com.unity.services.multiplayer`.

Sin (1) o (2), el log avisa `Relay no disponible` y el host publica LAN. En internet eso equivale a “el remoto no entra a la partida”.

---

## Internet (prueba con un amigo)

1. VM Linux encendida. Docker **completo**: API + Postgres + **nginx** en **8443**.  
   `docker compose up -d --build api` **apaga nginx** si no se levanta el stack entero; Unity habla HTTPS 8443, no `:3000`.
2. Router: **TCP 8443** → `192.168.1.73:8443` (o la IP LAN de la VM).
3. Sin CGNAT: WAN del router = IP de `ifconfig.me`. Si hay CGNAT, el login remoto no entra; **Relay no lo arregla**.
4. `Resources/BackendConfig.asset`: `host` = IP pública del día (o dominio). En casa, hairpin NAT puede fallar con la pública: los de LAN pueden seguir con `.73`.
5. `server.crt` en el PC del tester (Trusted Root). Let’s Encrypt = fuera de alcance.
6. Mismo exe, internet, Relay activo. **No** hace falta abrir UDP de partida.

---

## Latencia (experiencia, no bug)

El camino típico en casa es **PC → región Relay de Unity → PC**, no LAN. Se nota más que el 1v1 local o el UDP en la misma Wi‑Fi. **Unity Pro no aumenta el ancho de banda de Relay.** El plan gratuito cubre 2–4 jugadores de esta Beta. Cable y región importan más que “pagar Unity”.

---

## Incidencias de integración (útiles para la memoria)

Hallazgos reales al implantar Relay. Quedan resueltos en código.

### 1. `POST /rooms` → `VALIDATION_ERROR` (port = 0)

Se intentó publicar `port: 0` porque Relay no usa UDP. Zod exige `port.min(1)`. La UI mapeaba todo `VALIDATION_ERROR` a un texto de **login**.  
**Fix:** placeholder `port = 7777`; mensaje genérico (“revisa el formulario…”).

### 2. `POST /rooms` → HTTP 401 tras Allocate

Login, `/me` y WebSocket seguían OK. Hipótesis: el sign-in anónimo de UGS puede interferir con el header `Authorization` de `UnityWebRequest`.  
**Fix cliente:** `X-Session-Token` con el token 64 hex en todas las peticiones autenticadas; releer `AuthSession.Token` después de Relay.  
**Fix servidor:** el middleware prefiere un token 64 hex en `X-Session-Token` sobre un JWT en `Authorization`. Ver doc backend Fase 13.

### 3. Login “no conecta” tras rebuild

`docker compose up -d --build api` reconstruye la API y puede dejar **nginx Exited**. Unity usa 8443.  
**Operación:** `docker compose up -d` (todo el stack) o rebuild **sin** limitar el servicio.

### 4. `[OnlinePreMatchPanelController] panelRoot null`

Al llenarse el lobby, Netcode dispara eventos de escena. `PanelTransitionController` vivía en `UIController` (GameObject **raíz**) y hacía `DontDestroyOnLoad` de **todo** ese objeto. `PanelPreMatch` se queda bajo el Canvas de MainMenu y la referencia se destruye.  
**Fix:** solo es DDOL un GO dedicado llamado `PanelTransitionController`. `Open()` vuelve a buscar `PanelPreMatch` si hace falta.

---

## Criterio de cierre

1. En LAN, con Relay OK: la sala se publica como `relay:…` y el segundo PC entra a PreMatch y a `SceneOnlineMatch`.
2. Si Relay está caído / Anonymous Auth off: sigue el online LAN de Fase 11 (UDP 7777–7826).
3. Desde fuera (API alcanzable en 8443): el guest entra **sin** UDP reenviado al PC host.
4. 1v1/2v2, goles, timer, HUD y reporte **no** se rompen (mismo código de partida).
5. Fallback y rollback de sala si `StartHost` / Join Relay fallan.

---

## Fuera de esta fase

- SMTP / correo real y Let’s Encrypt (siguen en cierre TFG).
- Dedicated server de simulación.
- Anti-cheat, Region pinning avanzado, QoS UI.
- I-frames, pickups, KO (Fase 12 aplazada).
- DynDNS / IP pública automática en `BackendConfig`.
- Cliente **Android / pantalla táctil** (fase de mejoras posterior, si hay tiempo; no es deuda de esta Beta).

---

## Lectura cruzada

- Backend (schema de salas + `X-Session-Token`): `DOCUMENTACION PARTE BACKEND/TFG FASE 13_Relay_Auth_Salas.md`
- Cierre de producto: `TFG CIERRE_Y_FUTURAS_MEJORAS.md`
- PreMatch / escena: `TFG FASE 10_Escenarios_PreMatch.md`
- Partida: `TFG FASE 11_Gameplay.md` (verdad de Beta en Word/HTML)
