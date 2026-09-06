# Cliente Android — input táctil y build APK

**Estado:** implementado tras Fase 13 (septiembre 2026), como fase de mejoras. No es un segundo Netcode ni un backend distinto.  
**Rama cliente:** `release/fase13.1`.  
**Mismo producto:** login HTTPS, Relay, `SceneOnlineMatch` / `Training2players`. El PC (teclado/ratón) no cambia.

Este documento describe **cómo entra el toque al gameplay** (Input System + HUD) y **cómo generar / usar el APK**.

---

## Objetivo

Jugar la Beta en un teléfono **en horizontal**, con:

| Zona | Control |
|------|---------|
| Izquierda | Cruceta de movimiento (y dash por doble toque a un lado) |
| Derecha, abajo | **1** golpe débil · **2** golpe fuerte · **3** salto |
| Encima de 1/2/3 | Zona **Mirar** (arrastrar = cámara) |
| Arriba, centro | Pausa |

En menús (login, main menu) el HUD táctil **no se muestra**. En PC el overlay **no existe**.

---

## Decisión de input (importante)

El asset `inputactions` **sigue siendo el de PC** (WASD, ratón, gamepad). No hay un mapa táctil dentro del `.inputactions`.

El toque **no** se enlaza como `InputAction` de tipo Touch. Se lee el dispositivo `Touchscreen` del New Input System y se **inyecta** en las mismas propiedades que ya consume el motor (`Move`, `Look`, `JumpPressed`, `HitLightPressed`, `HitStrongPressed`).

Así, `PlayerMotor`, cámara, golpes y dash **no saben** si la fuente es teclado o dedo. Un solo stream de gameplay.

```
Touchscreen.current  →  MobileTouchControls.PollTouches()
                              │
                              ▼
                     PlayerInputHandler
                     (SetTouchMove / AddTouchLook / NotifyTouch*)
                              │
                              ▼
                     PlayerMotor / CameraController / combate
```

PC: `PlayerInput` → callbacks `OnMovePerformed` / `OnLookPerformed` → las mismas propiedades.

---

## Stream por frame

Orden de scripts (`DefaultExecutionOrder`):

| Orden | Script | Qué hace |
|-------|--------|----------|
| **-100** | `PlayerInputHandler` | Si el frame anterior tuvo look táctil, lo descarta. Si no, `Look = lookAction.ReadValue()`. Si hay cruceta, reafirma `Move`. |
| **-50** | `MobileTouchControls` | Lee toques, clasifica por rectángulos, escribe Move/Look/botones **en este frame**. |
| **0** (default) | `CameraController`, motor | Leen `inputHandler.Look` / `Move` ya actualizados. |

Por eso el overlay va a **-50** y el handler a **-100**: la cámara del mismo frame ve el delta del dedo. Si el overlay corriera después de la cámara, el look iría un frame tarde o se perdería.

Look táctil es **delta de un frame** (`touch.delta`), igual que `Mouse/delta`. El handler pone `_hasTouchLook` y al siguiente `Update` lo limpia para que no quede órbita residual (el mismo problema que el ratón cuando `canceled` no llega).

Move táctil se mantiene mientras el dedo está en la cruceta (`SetTouchMove`). Al soltar: `ClearTouchMove` → `Move = 0`. El dash por doble toque lateral reutiliza `DetectDashDoubleTap(Move.x)`.

Golpes y salto son **flancos** (`began` / `wasPressedThisFrame`), no hold, alineados con `JumpPressed` / `HitLightPressed` que el handler resetea en `LateUpdate`.

---

## HUD táctil (runtime)

No hay prefab en escena. `MobileTouchControls` se crea con `RuntimeInitializeOnLoadMethod` + `DontDestroyOnLoad`.

**Cuándo se ve:** `MobilePlay.IsTouchPlay` (`Application.isMobilePlatform`) **y** hay un `PlayerInputHandler` local activo. En Device Simulator del Editor también, porque Unity marca el dispositivo simulado como móvil.

**Jugador local:** busca handlers; si hay `NetworkObject` spawned, usa el **owner**. En local 2P split-screen el overlay conduce al primero/owner, no a los dos.

**Layout** (referencia canvas 1920×1080, `ScaleWithScreenSize`):

- Cruceta: ancla esquina inferior izquierda, ~280×280.
- Look: ancla inferior derecha, encima de los tres botones (`anchoredPosition` ≈ `-248, 420`, 360×240).
- 1 / 2 abajo a la derecha; 3 (salto) encima de ellos.
- Pausa: ancla superior centro.

Las `Image` tienen `raycastTarget = false` y el `GraphicRaycaster` del canvas está **apagado**. Los toques no los come la UI de Unity: se clasifican a mano con `RectTransformUtility.RectangleContainsScreenPoint`. Así el stream `Touchscreen` no se pierde en el EventSystem.

En Editor, si no hay `Touchscreen`, el clic izquierdo del ratón se usa solo para **probar el HUD** (Device Simulator). Un `.exe` de Windows no enseña botones.

---

## Archivos

| Archivo | Papel |
|---------|--------|
| `Assets/Core/Platform/MobilePlay.cs` | `IsTouchPlay`, lock landscape, cursor (en móvil no se oculta ni se lockea). |
| `Assets/UI/Mobile/MobileTouchControls.cs` | HUD + poll de `Touchscreen` + inyección al handler. |
| `Assets/Gameplay/Player/PlayerInputHandler.cs` | `SetTouchMove`, `ClearTouchMove`, `AddTouchLook`, `NotifyTouchJump/HitLight/HitStrong`. |
| `Assets/Gameplay/Player/CameraController.cs` | Sin cursor lock si `IsTouchPlay`. |
| `Assets/Core/GameLoop/Pause/LocalPauseController.cs` | Cursor de pausa/juego vía `MobilePlay`. |
| `Assets/Core/Input/inputactions.inputactions` | Sin cambios de mapa táctil; PC igual. |

Orientación de proyecto: `ProjectSettings` → `defaultScreenOrientation: LandscapeLeft`, autorotate portrait off. En runtime `MobilePlay.ApplyLandscapeLock()` lo refuerza.

---

## Mapa táctil ↔ acciones PC

| Táctil | Equivale en PC | Propiedad |
|--------|----------------|-----------|
| Cruceta | WASD / stick | `Move` |
| Doble toque al mismo lado de la cruceta | Doble tap A/D | `DashLeftPressed` / `DashRightPressed` |
| Arrastrar en Mirar | Ratón (delta) | `Look` |
| 1 Débil | Clic izquierdo | `HitLightPressed` |
| 2 Fuerte | Clic derecho / HitStrong | `HitStrongPressed` |
| 3 Salto | Espacio | `JumpPressed` |
| II | Escape (pausa local) | `LocalPauseController.TogglePause()` |

No hay sprint ni cambio de cámara (1ª/3ª) en el HUD actual; se puede añadir más adelante sin tocar el motor, solo el overlay.

---

## Red en el móvil (para que el login funcione)

Windows confía en `server.crt` (certutil). **Las apps Android no usan** el almacén de certificados de usuario, aunque Edge abra `https://192.168.1.73:8443/health`.

| Pieza | Qué hace |
|-------|----------|
| `LanSelfSignedTls` + handler en `AccountApiClient` | UnityWebRequest acepta el TLS autofirmado de la VM. |
| `ClientWebSocket.Options.RemoteCertificateValidationCallback` | Igual para `wss://…/ws`. |
| `ForceInternetPermission: 1` | Permiso `INTERNET` en el APK. |
| `CapsuleArenaNet.androidlib` | `network_security_config` (CA de usuario + cleartext). **No** poner XML en `Assets/Plugins/Android/res` (Unity 6 lo rechaza). |

Misma URL que PC: `BackendConfig` → host `192.168.1.73`, HTTPS `8443`. Teléfono en la **misma Wi‑Fi**, VPN del móvil off.

---

## Build APK

Escenas (las mismas que Windows): `Scene_Login` → `Scene_MainMenu` → `Training2players` → `SceneOnlineMatch`.

1. Unity Hub: módulo **Android Build Support** (SDK, NDK, JDK) de esta versión del Editor.
2. File → Build Profiles → **Android** → Switch Platform.
3. IL2CPP + ARM64 (móvil real; el emulador x86 no vale).
4. **No** guardar el build dentro de OneDrive. Unity falla al copiar `il2cppOutput/Symbols` (`Access denied`). Destino local, por ejemplo `D:\UnityProjects\CapsuleArena\Builds\CapsuleArenaBeta.apk`.
5. Desinstalar el APK anterior en el teléfono e instalar el nuevo.

Probar el HUD en Editor: Game view → **Device Simulator**, teléfono en landscape.

---

## Límites conocidos (UI a retocar)

- Tamaño / opacidad de botones y zona Mirar (el usuario ya lo marcó como pulido).
- Local 2P: un solo overlay, un handler.
- No hay botón de sprint ni de ciclo de cámara.
- Certificado autofirmado: el APK lo acepta por código; no hace falta instalar `server.crt` en el móvil para el juego (sí ayuda a probar `/health` en Edge).
