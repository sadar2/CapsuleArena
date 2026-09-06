# CapsuleArena — Directrices de Agente (Antigravity)

## 1. Reglas Innegociables
- Idioma de trabajo: Español.
- No modificar código sin antes inspeccionar los scripts implicados y explicar qué se va a tocar y sus riesgos.
- No hacer commits, pushes ni acciones destructivas en Git (no `reset --hard`, no `clean`).
- El Inspector de Unity manda sobre los defaults de código si un prefab fue modificado.
- Fase de desarrollo: CERRADA/FREEZE. No añadir mecánicas nuevas, refactors cosméticos ni sistemas ajenos (no dedicated servers, no migraciones innecesarias).

## 2. Arquitectura de Dos Canales
- **Canal 1 (Backend Propio - Docker Linux Mint):** 
  - Node.js, Prisma, PostgreSQL, Nginx TLS (puerto 8443, WSS /ws).
  - Solo gestiona auth, perfiles, salas, reportes y rankings. NO simula físicas ni gameplay.
  - Header crítico: `X-Session-Token` tiene prioridad sobre Bearer.
- **Canal 2 (Gameplay en Tiempo Real):** 
  - Netcode for GameObjects + Unity Transport (DTLS).
  - Simulación HOST-AUTHORITATIVE (el Host ejecuta físicas, timers, goles y hazards).
  - Transporte: Unity Relay mediante codificación en sala `relay:<JOIN_CODE>` con puerto placeholder 7777 (NO requiere migración Prisma). Fallback a LAN disponible.

## 3. Estado de Fases (Prohibido Reabrir)
- **Fases 8 a 10:** Backend, TLS, temas de arena cerrados.
- **Fase 11:** Gameplay congelado como beta (Hold para catch, rally dinámico, dash sin i-frames prolongados). Doc canónica: `TFG FASE 11_Gameplay_Beta.docx/html`.
- **Fase 12:** Limitada exclusivamente al HUD básico de partido implementado. Ideas como daño en cabeza, KO, pickups o CatchBall dedicado quedan aplazadas/descartadas.
- **Fase 13:** Unity Relay integrado y funcionando.
- **Fase 13.1:** Registro ampliado (datos personales y región/continente) y soporte de ranking regional vs global.
- **Fase 13.2 (Android Build):** 
  - Input: Un solo stream de gameplay en `PlayerInputHandler` alimentado por inyección desde `MobileTouchControls.cs`. NO modificar `inputactions.inputactions` ni el input de PC.
  - Orden de ejecución crítico: `PlayerInputHandler` (-100) -> `MobileTouchControls` (-50) -> `CameraController`/Motor (0).
  - HUD táctil creado por código runtime, activo solo si `Application.isMobilePlatform`.
  - Plugins Android: Recursos solo en `Assets/Plugins/Android/CapsuleArenaNet.androidlib/`.
- **Fase 13.3 (Cliente Android, HUD Táctil y Estabilización):**
  - Prefab de HUD: `MobileControlsHUD.prefab` integrado con `LeftJoyStick`, `QuickHitButton`, `StrongHitButton`, `JumpButton`, `CameraButton` y `PauseButton`.
  - Liveness check continuo de punteros en `MobileTouchControls` para evitar orfandad del joystick al rotar cámara.
  - Soporte de "Hold para catch" táctil en `PlayerInputHandler` para posesión y lanzamiento de balón.
  - Ocultación automática del HUD en fin de partida (`PanelReportEndGame` y overlay de Game Over).
  - Doc canónica: `DOCUMENTACION PARTE UNITY/PostconexionBackend/TFG FASE 13_3_Android_Cliente_Tactil.docx/html/md`.

## 4. Rutas Críticas
- Network & Relay: `Assets/Core/Networking/Runtime/Relay/UnityRelaySession.cs`, `OnlineLobbyService2.cs`, `NetworkSessionManager.cs`.
- Input & Móvil: `Assets/Gameplay/Player/PlayerInputHandler.cs`, `Assets/UI/Mobile/MobileTouchControls.cs`, `Assets/Core/Platform/MobilePlay.cs`.
- Backend Auth: `Assets/Core/Auth/Backend/AccountApiClient.cs`, `LanSelfSignedTls.cs`.
- Configuración: `Assets/Resources/BackendConfig.asset`.
