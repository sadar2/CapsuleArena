# Memoria Técnica — Fase 13.3: Cliente Android, HUD Táctil y Estabilización de Gameplay

**Proyecto:** CapsuleArena  
**Fase de Desarrollo:** Fase 13.3 (Cliente Android, HUD Táctil y Resolución de Problemas)  
**Fecha:** Septiembre 2026  
**Rama Git:** `release/fase13.3` (derivada de `release/fase13.1`)  
**Tecnologías:** Unity 6 (URP), C#, Unity Netcode for GameObjects, Unity Relay (DTLS), Node.js, Prisma, PostgreSQL.

---

## 1. Resumen Ejecutivo y Objetivos

La Fase 13.3 consolida el soporte completo de cliente para dispositivos móviles **Android**, permitiendo ejecutar **CapsuleArena** con controles táctiles nativos, conservando al 100% la compatibilidad multiplataforma con la versión existente de PC (Windows).

### Objetivos Clave Alcanzados:
1. **Un Solo Stream de Gameplay:** Evitar la fragmentación del código de físicas y lógica de combate. Tanto PC como Android inyectan sus entradas en la misma clase central (`PlayerInputHandler.cs`).
2. **Integración del HUD Táctil (`MobileControlsHUD.prefab`):** Enlace dinámico en tiempo de ejecución de joysticks, botones de ataque (rápido y fuerte), salto, ciclo de cámara y menú de pausa.
3. **Mecánica "Hold para Catch" en Táctil:** Adaptación de la regla de agarre de pelota de la Fase 11 a controles táctiles mediante pulsación prolongada.
4. **Resolución de Conflictos de Entrada y Superposición:** Corrección del bloqueo de joystick tras rotar la cámara, ocultación del HUD durante el reporte de fin de partida (`PanelReportEndGame`), y blindaje de físicas ante eventos de terremoto.
5. **Optimización y Políticas de Plataforma:** Prevención del apagado de pantalla por inactividad (`SleepTimeout.NeverSleep`) y bloqueo estricto en orientación horizontal (*Landscape*).

---

## 2. Arquitectura de Dos Canales en Plataforma Móvil

CapsuleArena mantiene su arquitectura desacoplada de dos canales de comunicación:

```
┌────────────────────────────────────────────────────────┐
│                   CAPSULE ARENA                        │
│                 (Cliente Android)                      │
└───────────┬────────────────────────────────┬───────────┘
            │                                │
      Canal 1 (REST / WSS)             Canal 2 (DTLS Relay)
            │                                │
            ▼                                ▼
┌───────────────────────┐        ┌───────────────────────┐
│   Backend Node.js     │        │      Unity Relay      │
│  Prisma / PostgreSQL  │        │   Host-Authoritative  │
│  - Auth & Sesiones    │        │  - Sincronización     │
│  - Salas y Rankings   │        │  - Físicas de Balón   │
│  - Bypass TLS en LAN  │        │  - Detección de Goles │
└───────────────────────┘        └───────────────────────┘
```

1. **Canal 1 — Backend de Datos y Servicios:**
   - Gestiona autenticación, perfiles, emparejamiento y consulta de rankings regionales (introducidos en Fase 13.1).
   - El cliente móvil soporta certificados TLS autofirmados en entornos de desarrollo mediante `LanSelfSignedTls.cs`.
2. **Canal 2 — Simulación de Partida en Tiempo Real:**
   - La simulación física es **Host-Authoritative**: el anfitrión de la partida calcula las trayectorias de la pelota, colisiones, empujes y goles.
   - El cliente Android transmite únicamente intenciones de entrada (movimiento, golpes, salto) y renderiza el estado replicado por la red.

---

## 3. Flujo de Entrada Táctil (Input Stream Pipeline)

### Decisión de Diseño: Preservar el Asset `inputactions`
Se descartó añadir esquemas táctiles al archivo `inputactions.inputactions` para evitar duplicidad o descalibraciones en la versión de PC. El asset de Unity Input System permanece idéntico.

El flujo se gestiona mediante inyección directa:

```
Touchscreen.current / Mouse
            │
            ▼
MobileTouchControls.cs (DefaultExecutionOrder: -50)
   ├── PollTouches()
   ├── Seguimiento de dedos (_joystickFingerId, _lightFingerId, _strongFingerId)
   └── Clasificación geométrica por rectángulos/círculos
            │
            ▼
PlayerInputHandler.cs (DefaultExecutionOrder: -100)
   ├── SetTouchMove(move) & SetTouchSprint(sprint)
   ├── AddTouchLook(delta)
   ├── SetTouchHitLightHeld(held) & SetTouchHitStrongHeld(held)
   └── NotifyTouchJump() / NotifyTouchHit*() / NotifyTouchDash*()
            │
            ▼
Motor de Juego (DefaultExecutionOrder: 0)
   ├── PlayerMotor (Movimiento y Dash)
   ├── CameraController & CameraModeController (Rotación y Modos)
   ├── PlayerAttacks (Hitboxes y Ventanas de Golpe)
   └── PlayerBallCarry (Retención y Lanzamiento de Balón)
```

### Pipeline y Orden de Ejecución de Frames (`DefaultExecutionOrder`):
- **Orden -100 (`PlayerInputHandler`):** Limpia el delta de rotación del frame anterior y calcula estados base de teclado/ratón.
- **Orden -50 (`MobileTouchControls`):** Realiza el muestreo de los toques activos en la pantalla, clasifica los punteros según los botones del HUD e inyecta inmediatamente los valores al handler.
- **Orden 0 (`CameraController`, `PlayerMotor`, `PlayerBallCarry`):** Consumen los datos ya actualizados en ese mismo frame, garantizando cero latencia entre el contacto físico con la pantalla y la respuesta del juego.

---

## 4. Componentes y Mapeo del HUD Táctil (`MobileControlsHUD.prefab`)

El HUD se instancia dinámicamente mediante `MobileTouchControls.EnsureInstance()` utilizando un Canvas en espacio de pantalla (*Screen Space - Overlay*) con resolución de referencia de 2960×1440:

| Elemento UI | Nombre en Jerarquía | Comportamiento y Mapeo en Gameplay |
|---|---|---|
| **Joystick Izquierdo** | `LeftJoyStick` | Movimiento analógico completo. Radio interno (< 0.65) = caminar; radio externo (≥ 0.65) = correr (sprint). Doble toque en bordes laterales = Dash izquierda / derecha. |
| **Golpe Débil** | `QuickHitButton` | Toque rápido = ataque ligero inmediato. Mantener pulsado = **Hold para Catch** (sujeta y transporta la pelota). Al soltar = lanzamiento. |
| **Golpe Fuerte** | `StrongHitButton` | Golpe cargado con mayor impulso y dispersión angular. |
| **Salto** | `JumpButton` | Salto de la cápsula (`PlayerJump.cs`). |
| **Pausa / Salir** | `PauseButton` | Abre el menú de desconexión y pausa (`LocalPauseController.cs`) para abandonar la partida de forma limpia. |
| **Control de Cámara** | `CameraButton` | Alterna cíclicamente entre Primera Persona, Segunda Persona (hombro) y Tercera Persona. |
| **Zona Táctil Derecha** | *(Área de pantalla)* | Permite la rotación orbital continua de la cámara al arrastrar sobre el 65% derecho de la pantalla fuera de los botones interactivos. |

---

## 5. Problemas Técnicos Abordados y Soluciones de Ingeniería (Para Memoria del TFG)

Este apartado detalla los problemas de ingeniería encontrados durante el desarrollo de la fase móvil, su diagnóstico y la solución adoptada.

### Problema 1: Orfandad de Punteros en Joystick y Bloqueo al Rotar la Cámara
- **Síntoma:** Al mover el personaje con el joystick izquierdo y simultáneamente arrastrar la pantalla con el pulgar derecho para orientar la cámara, al soltar los dedos el joystick izquierdo quedaba permanentemente bloqueado, ignorando toques posteriores.
- **Diagnóstico:** `MobileTouchControls` asignaba el identificador del dedo a `_joystickFingerId`. En entornos móviles y en el Device Simulator de Unity, las transiciones de toque no siempre garantizan la recepción del evento `TouchPhase.Ended` (en ocasiones pasan directamente a `TouchPhase.None` o son interceptados por gestos del sistema). Al no recibirse `Ended`, `_joystickFingerId` conservaba el ID antiguo y descartaba cualquier nuevo toque por no coincidir con su estado esperado.
- **Solución Implementada:**
  1. **Comprobación activa de liveness:** En cada frame de `PollTouches()`, se verifica si el ID almacenado en `_joystickFingerId` sigue existiendo dentro de la colección `Touchscreen.current.touches`. Si ya no está activo, se resetea a `-1`.
  2. **Reclamación inmediata:** Si un nuevo toque inicia dentro del radio del joystick (`began`), puede reclamar el control de forma inmediata aunque existiera un estado residual previo.
  3. **Aislamiento de zonas:** Los toques dentro de los botones y el joystick finalizan su procesamiento con `return;`, evitando que su desplazamiento se filtre al cálculo de rotación de la cámara (`look += delta`).

### Problema 2: Incompatibilidad de Agarre de Pelota ("Hold para Catch") en Táctil
- **Síntoma:** Al mantener presionado el botón `QuickHitButton` mientras la pelota se acercaba, la cápsula realizaba un golpe normal pero nunca atrapaba el balón, impidiendo la mecánica central de posesión de Fase 11.
- **Diagnóstico:** En Fase 11, `PlayerBallCarry.WantsGrab()` verifica `_input.HitLightHeld`. Este campo solo leía la acción de teclado `hitLightAction.IsPressed()`. En la primera versión táctil, `MobileTouchControls` solo notificaba el impulso `began` (`HitLightPressed`), dejando el estado continuo `HitLightHeld` en `false`. Al conectar el hitbox con la pelota, la condición de agarre evaluaba siempre como falsa.
- **Solución Implementada:**
  1. Se añadieron métodos de inyección continua en `PlayerInputHandler.cs`: `SetTouchHitLightHeld(bool held)` y `SetTouchHitStrongHeld(bool held)`.
  2. En `MobileTouchControls.cs`, se introdujo seguimiento por ID de dedo (`_lightFingerId` y `_strongFingerId`). Mientras el dedo permanezca apoyado en el botón, se transmite `held = true`.
  3. Al soltar el botón, se transmite `held = false`, lo que provoca que `PlayerBallCarry.Update()` detecte el cese del agarre y lance la pelota inmediatamente en la dirección a la que apunta el jugador.

### Problema 3: Superposición de HUD Táctil en Pantalla de Fin de Partida
- **Síntoma:** Al finalizar una partida (local u online), se desplegaba la pantalla de informe y estadísticas (`PanelReportEndGame`), pero el joystick y los botones táctiles permanecían visibles y operativos encima del panel.
- **Diagnóstico:** El Canvas del HUD táctil tenía una prioridad de renderizado `SortOrder = 5600` (superior a las pantallas de menú). Además, su bucle `Update()` solo comprobaba si existía un jugador local, sin tener en cuenta si la partida había terminado.
- **Solución Implementada:**
  1. Se implementó el método `IsEndGameReportVisible()`, que comprueba el estado activo del overlay cinemático (`MatchCinematicOverlay.IsVisible`) y del panel de reporte final (`OnlineMatchReportEndPanelController.Instance.IsOpen`).
  2. Si el informe está activo, el Canvas del HUD se desactiva (`SetActive(false)`), se reinician los IDs de los dedos y se limpian los vectores de movimiento e inputs pendientes en el jugador (`ClearTouchMove()`, etc.) para evitar comportamientos fantasma de fondo.

### Problema 4: Suspensión de Pantalla y Políticas de Modo de Juego en Móvil
- **Síntoma:** La pantalla del dispositivo se oscurecía y bloqueaba por inactividad tras varios segundos sin pulsaciones continuas (por ejemplo, durante cinemáticas o esperas de sala). Asimismo, se mostraban botones de modos no adaptados a móvil en el menú principal.
- **Diagnóstico:** Unity en Android respeta el timeout del sistema operativo si no se configura explícitamente `SleepTimeout`. Por otro lado, los modos de juego local a pantalla dividida (1vs1 local) no son aptos para un solo dispositivo móvil.
- **Solución Implementada:**
  1. En `MobilePlay.cs` se estableció `Screen.sleepTimeout = SleepTimeout.NeverSleep` durante la inicialización.
  2. En `MatchCreationController.cs` se deshabilitaron y colocaron en escala de grises interactiva `Image1vs1` en Android, y temporalmente `Image1vsComputer` para todas las plataformas hasta su desarrollo posterior al TFG.

### Problema 5: Ajustes Físicos en Escenarios con Terremoto (Castle Chinese)
- **Síntoma:** Los personajes podían sufrir caídas repetidas o caer mientras estaban en el aire durante los efectos sísmicos del escenario.
- **Solución Implementada:**
  - Si el jugador se encuentra en el aire (saltando), es inmune a la caída.
  - Al ejecutar un salto o al impactar contra el suelo tras un salto, si el terremoto sigue activo, se realiza una prueba de probabilidad (34% de caída).
  - Mientras el personaje se encuentra en el suelo recuperándose del impacto, adquiere inmunidad temporal contra nuevas caídas hasta reincorporarse.
  - Se implementó un temblor sutil en la cámara mediante desplazamiento oscilatorio en los ejes locales durante el evento sísmico.

---

## 6. Configuración de Build y Plugins Nativos de Android

Para la generación del archivo APK se establecieron las siguientes directrices técnicas:
- **Identificador de Paquete:** `com.sadar.CapsuleArena`
- **Nivel de API Mínimo:** Android 7.0 / Nougat (API Level 24)
- **Nivel de API Objetivo:** Android 14 (API Level 34)
- **Arquitectura de Procesador:** ARM64 (`arm64-v8a`) con backend de scripting **IL2CPP**.
- **Librería de Red Nativa:** `Assets/Plugins/Android/CapsuleArenaNet.androidlib/`, donde se alojan dependencias específicas para la comunicación por sockets en bajo nivel sin interferir con las herramientas de escritorio.

---

## 7. Verificación de Compilación y Calidad

- **Compilador Roslyn:** Verificado mediante ejecución directa del compilador C# de Unity 6 (`csc.dll`) sobre `Assembly-CSharp.rsp`:
  - **Estado:** `ExitCode: 0` (0 errores de compilación, 0 advertencias críticas).
- **Pruebas de Regresión:**
  - Comprobado que la entrada en PC (teclado WASD, ratón orbital, barra espaciadora y clics) permanece 100% inalterada.
  - Comprobada la coexistencia en Device Simulator de rotación orbital y desplazamiento suave en joystick.
  - Comprobado el ciclo de modos de cámara mediante botón UI.
  - Comprobada la apertura del panel de desconexión y la correcta finalización de partida con ocultación del HUD.
