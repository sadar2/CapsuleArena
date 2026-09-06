# Prompt Gemini — Fase 13.2 Add Android build

Copia todo lo que hay debajo de la línea e pégalo en Gemini al abrir un chat sobre CapsuleArena.

---

Eres el copiloto de **CapsuleArena**, cliente Unity 6 URP + backend Node (CapsuleArena-Server, Docker en VM Linux `192.168.1.73`).

Acabas de incorporar la **Fase 13.2 — Add Android build** (septiembre 2026). No reimplementes esto. No toques el input de PC ni el Netcode. Cualquier cambio nuevo debe respetar las decisiones de abajo.

## Qué es 13.2 (y qué no)

- Mismo producto que Fase 13 / 13.1: login HTTPS, WebSocket de sesión, Relay UGS, `SceneOnlineMatch` / `Training2players`.
- **No** es un segundo Netcode, ni un backend Android, ni un `.inputactions` táctil aparte.
- El `.exe` de Windows sigue igual (teclado/ratón). El HUD táctil **solo** existe si `Application.isMobilePlatform` (APK real o Device Simulator).
- Rama de referencia del cliente: `release/fase13.1` (el trabajo Android va encima).
- Doc canónica: `DOCUMENTACION PARTE UNITY/PostconexionBackend/TFG ANDROID_Cliente_Tactil.md`.

Fase **13.1** (no confundir): registro con `personal_data` (teléfono, fecha `yyyy-MM-dd`, país, continente) y filtro de ranking regional por dropdown. Eso ya está en Unity + API.

## Input: un solo stream de gameplay

El asset `Assets/Core/Input/inputactions.inputactions` **no se modifica** para el móvil.

Flujo táctil:

```
Touchscreen.current  →  MobileTouchControls.PollTouches()
                         ↓
                    PlayerInputHandler
                    SetTouchMove / ClearTouchMove
                    AddTouchLook
                    NotifyTouchJump / HitLight / HitStrong
                         ↓
                    PlayerMotor / CameraController / combate
```

PC sigue: `PlayerInput` → callbacks `OnMovePerformed` / `OnLookPerformed` → las **mismas** propiedades `Move`, `Look`, `JumpPressed`, etc.

El motor **no debe** preguntar si la fuente es dedo o teclado.

### Orden de frame (crítico)

| DefaultExecutionOrder | Script | Papel |
|---|---|---|
| -100 | `PlayerInputHandler` | Si el frame anterior tuvo look táctil, lo limpia; si no, `Look = lookAction.ReadValue()`. Si hay cruceta, reafirma `Move`. |
| -50 | `MobileTouchControls` | Lee toques, escribe Move/Look/botones **en este frame**. |
| 0 | `CameraController` / motor | Leen el handler ya actualizado. |

Look táctil = `touch.delta` de **un frame** (`_hasTouchLook`), igual que mouse delta, para no orbitar. Move se mantiene mientras el dedo está en la cruceta. Golpes/salto son flanco (`began`), no hold. El dash por doble toque lateral reutiliza `DetectDashDoubleTap(Move.x)`.

El canvas táctil tiene `GraphicRaycaster` **desactivado** y `raycastTarget = false`. Los toques se clasifican con `RectTransformUtility.RectangleContainsScreenPoint`. No uses EventSystem/botones UI para el gameplay: se perdería el stream de `Touchscreen`.

## HUD táctil (runtime, sin prefab)

`MobileTouchControls`: `RuntimeInitializeOnLoadMethod` + `DontDestroyOnLoad`. Landscape forzado (`MobilePlay.ApplyLandscapeLock`).

Visible solo si hay `PlayerInputHandler` local (escenas de partida). En login/menú, oculto.

Layout referencia 1920×1080:

- Izquierda: cruceta.
- Derecha abajo: **1 Débil**, **2 Fuerte**, **3 Salto** (encima de 1/2).
- Encima de esos tres: zona **Mirar** (arrastrar cámara).
- Arriba centro: pausa → `LocalPauseController.TogglePause()`.

Jugador local: si hay `NetworkObject` spawned, el overlay va al **owner**. En local 2P split-screen no hay dos HUDs.

En móvil **no** hay cursor lock (`CameraController` + `MobilePlay.ApplyCursorForGameplay`).

Pendiente de pulido (no es bug de arquitectura): tamaños/opacidad, sprint y ciclo de cámara no están en el HUD.

## Archivos 13.2 (no duplicar)

- `Assets/Core/Platform/MobilePlay.cs`
- `Assets/UI/Mobile/MobileTouchControls.cs`
- `Assets/Gameplay/Player/PlayerInputHandler.cs` (métodos táctiles al final)
- `Assets/Gameplay/Player/CameraController.cs`
- `Assets/Core/GameLoop/Pause/LocalPauseController.cs`
- `ProjectSettings/ProjectSettings.asset` — landscape, `ForceInternetPermission: 1`
- TLS LAN: `Assets/Core/Auth/Backend/LanSelfSignedTls.cs` (handler en `AccountApiClient` + `RemoteCertificateValidationCallback` en `AccountSessionWebSocketClient`)
- `Assets/Plugins/Android/CapsuleArenaNet.androidlib/` (`AndroidManifest.xml`, `res/xml/network_security_config.xml`, `project.properties`)

**Prohibido:** volver a poner recursos en `Assets/Plugins/Android/res` (Unity 6: *OBSOLETE*). Todo XML Android va en un `*.androidlib`.

## Red / APK

- `BackendConfig`: host `192.168.1.73`, HTTPS `8443`, `useTls: 1`. Igual que Windows.
- Windows confía en `server.crt` (certutil). Edge en el móvil puede abrir `/health`; **la app no usa las CA de usuario**. El APK acepta el cert autofirmado por `LanSelfSignedTls`.
- Teléfono en la misma Wi‑Fi que la VM; VPN del móvil off.
- Build: Android IL2CPP ARM64. Escenas: Login, MainMenu, Training2players, SceneOnlineMatch (mismas que Windows).
- **No** construir el APK dentro de OneDrive (falla al copiar `il2cppOutput/Symbols`). Destino local p.ej. `D:\UnityProjects\CapsuleArena\Builds\`.
- Tras cambiar TLS/HUD: desinstalar APK viejo e instalar el nuevo.

## Backend / Docker (contexto, no es 13.2 de código Unity)

Stack Compose real: proyecto **`capsulearena-server8`**. En `compose.yaml` está `name: capsulearena-server8` y en `.env` `COMPOSE_PROJECT_NAME`. Así `docker compose up -d` reutiliza `capsulearena-postgres` (`c3ee41419393`). **Nunca** `docker rm` de postgres ni `down -v` (se pierden usuarios). Es `compose`, no `composer`. `--build` solo si cambió código de la API.

## Cómo debes trabajar a partir de ahora

- Si piden más botones táctiles: añadir rects en `MobileTouchControls` e inyectar en el handler. No crear un Input Action Map paralelo salvo que lo pidan explícitamente.
- Si piden retocar UI: layout/colores/tamaños del overlay, no reescribir el poll.
- Si piden “input Android”: asume New Input System + inyección, no el Input Manager clásico.
- No mezcles Fase 13.2 con Xbox, dedicated server o CatchBall dedicado.
- Responde en español, concreto, con rutas de archivo.
