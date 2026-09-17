# Memoria Técnica — Fase 14: ImprovingGamePlay (Refinamiento Integral de Gameplay, Audiovisual y Físicas)

**Proyecto:** CapsuleArena  
**Fase de Desarrollo:** Fase 14 (ImprovingGamePlay)  
**Fecha:** Septiembre 2026  
**Rama Git:** `release/fase14-ImprovingGamePlay`  
**Tecnologías:** Unity 6 (URP), C#, Unity Netcode for GameObjects, Unity Relay, Input System, Físicas PhysX.

---

## 1. Resumen Ejecutivo y Objetivos

La **Fase 14 (ImprovingGamePlay)** surge como una etapa dedicada a elevar drásticamente la calidad percibida (*game feel*), el dinamismo y el pulido audiovisual de CapsuleArena tras la integración del cliente Android (Fase 13.3) y la documentación de catálogo de scripts (Fase 13.4).

A través de sesiones de juego y pruebas de estrés, se identificaron áreas clave donde el juego requería mayor retroalimentación sensorial, ajustes de equilibrio físico y salvaguardas de estabilidad:

1. **Celebración de Gol y Gratificación Audiovisual:** El momento culminante de la partida (marcar un gol) carecía de impacto visual y sonoro inmediato.
2. **Rebalanceo de Hazards de la Arena:** La duración de los eventos (20-25s) resultaba excesiva, y el hazard de viento constante entorpecía la movilidad sin dar tregua.
3. **Ofuscación Táctica de la Bola de Fuego:** El efecto visual de la pelota ardiente era demasiado transparente, permitiendo prever la trayectoria con excesiva facilidad.
4. **Retroalimentación Sonora de Transformaciones (`Morphing`):** Los cambios de estado de la pelota y los eventos de reaparición carecían de señal acústica distintiva.
5. **Knockback Dinámico Jugador-Balón:** Si un jugador recibía un balonazo veloz sin devolverlo a tiempo, la colisión no transmitía la contundencia física adecuada.
6. **Animación Procedural del Personaje y Control de Inercia:** La cápsula se desplazaba de manera rígida, sin sensación de velocidad ni reacción al sprint o al dash.
7. **Cámara Libre con Anti-Clipping Avanzado:** Eliminación de penetración de cámara a través de muros mediante trazado de esferas y amortiguación elástica.
8. **Blindaje de Límites y Multitouch:** Watchdog periódico para evitar caídas al infinito y refinamiento en el enrutamiento de dedos táctiles en Android.

---

## 2. Experiencia de Gol: Rayos Eléctricos y Sonido de Red

### 2.1 Triggers de Red y Detección Limpia
En el prefab de portería [`Goal.prefab`](file:///D:/UnityProjects/CapsuleArena/Assets/Prefabs/Items/Goal.prefab), se estandarizaron los volúmenes de trigger asociados a cada equipo (`TeamA_Goal` y `TeamB_Goal`).
- Se aplicó el material translúcido estilizado [`Goal_Lila_Transparent.mat`](file:///D:/UnityProjects/CapsuleArena/Assets/Materials/Goal_Lila_Transparent.mat) en el área de la red para distinguir visualmente el fondo de portería sin obstruir la visibilidad del campo.

```
                  ┌──────────────────────────────┐
                  │    TeamA_Goal / TeamB_Goal    │
                  │   (Trigger Collider en Red)  │
                  └──────────────┬───────────────┘
                                 │
                         OnTriggerEnter()
                                 │
             ┌───────────────────┴───────────────────┐
             ▼                                       ▼
   SfxService.PlayGoal()                 GoalLightningEffect.TriggerEffect()
   (SFX 'Goal.mp3')                      - Arco procedimental (LineRenderer)
                                         - Chispas en red y en respawn central
                                         - Material M_Goal_Lightning_Additive
```

### 2.2 Efecto Procedural de Rayo Eléctrico (`GoalLightningEffect.cs`)
Se diseñó un componente monocomportamiento que genera un arco voltaico zigzagueante entre el punto de impacto en la red y el centro de saque:
- **Trazado Dinámico:** Genera de forma procedural entre 12 y 16 nodos de interpolación en un `LineRenderer`, aplicando desviaciones fractales en perpendicular a la trayectoria.
- **Material URP Additive:** Creado el material [`M_Goal_Lightning_Additive.mat`](file:///D:/UnityProjects/CapsuleArena/Assets/Materials/M_Goal_Lightning_Additive.mat) con shader `Universal Render Pipeline/Particles/Unlit` configurado en mezcla aditiva y emisión HDR cian/eléctrica, aprovechando el postprocesado Bloom de la escena.
- **Sistemas de Partículas en Extremos:** Emite ráfagas de chispas en la portería y una corona de partículas en el punto de respawn central ([`BallRespawnManager.Instance.GetKickoffPosition()`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/BallRespawnManager.cs)).
- **Sincronización Multijugador:** El efecto se conecta a [`GoalTriggger.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/GoalTriggger.cs) en partidas locales y se replica mediante [`GameStateManager.TriggerGoalKickoffFromNetwork`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/GameStateManager.cs) en online.

### 2.3 Sonido de Gol
- Registrado el clip [`Goal.mp3`](file:///D:/UnityProjects/CapsuleArena/Assets/Audio/SFX/Goal.mp3) en [`SfxCatalog.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Core/Audio/SfxCatalog.cs) y en el asset [`SfxCatalog.asset`](file:///D:/UnityProjects/CapsuleArena/Assets/Resources/SfxCatalog.asset).
- Añadido el método `PlayGoal(float volume = 1f)` en [`SfxService.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Core/Audio/SfxService.cs).

---

## 3. Rebalanceo y Dinámicas de Hazards de Arena

### 3.1 Acortamiento de Duraciones Generales
Para evitar que los eventos del entorno monopolicen el ritmo del partido, en [`ArenaHazardDirector.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/Hazards/ArenaHazardDirector.cs) se redujeron los tiempos máximos:
- **Hazards Únicos de Escenario:** Reducidos de 25s a **15s**.
- **Hazards de Pelota (Fire, Iron, Explosive):** Reducidos de 20s a **14s**.
- **Hazards Activables de Entorno:** Fijados en **20s** de ciclo total.

### 3.2 Viento en Oleadas Rítmicas (Ráfagas y Pausas de ~5s)
El hazard de viento (`ArenaHazardIds.Wind`) provocaba frustración al empujar sin descanso hacia un lado de la pista durante todo el evento. Se transformó en un ciclo estocástico de oleadas:

```
Tiempo de Hazard: [ 0s ────────────── 10s ────────────── 20s ]
Ciclo de Viento : ── Ráfaga (5s) ──► Pausa (5s) ──► Ráfaga (5s) ──► Pausa (5s) ──► Fin
Empuje Físico   : [ Aceleración ]  [   Zero   ]  [ Aceleración ]  [   Zero   ]
Partículas / SFX: [   Emisión   ]  [ Pausado  ]  [   Emisión   ]  [ Pausado  ]
```

1. **Gestión del Estado:** En [`ArenaHazardDirector.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/Hazards/ArenaHazardDirector.cs), se introdujeron `windGustDurationMin/Max` (4.5s – 5.5s) y `windPauseDurationMin/Max` (4.5s – 5.5s).
2. **Sincronización en Red:** La propiedad `IsWindGustActive` se transmite en tiempo real vía RPC a través de [`NetworkMatchBootstrapOnline.Hazards.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Core/Networking/Runtime/NetworkMatchBootstrapOnline.Hazards.cs).
3. **Cálculo Físico:** En [`ArenaHazardGameplay.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/Hazards/ArenaHazardGameplay.cs), `WindAcceleration()` y `WindDriftVelocity()` devuelven `Vector3.zero` cuando la ráfaga no está activa.
4. **Presentación Audiovisual:** En [`ArenaHazardPresentation.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/Hazards/ArenaHazardPresentation.cs), las partículas se pausan y el loop de audio hace fade-out durante las pausas, recuperando el volumen en las ráfagas.

### 3.3 Pelota de Fuego: Columna de Humo Opaca (+50% ancho, +20% alto)
En [`ArenaHazardBallDriver.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Match/Hazards/ArenaHazardBallDriver.cs):
- La escala del transform del sistema de humo volumétrico se ajustó a `new Vector3(baseScale * 1.5f, baseScale * 1.2f, baseScale * 1.5f)`.
- Se configuró la emisión a 135 partículas/s con un tamaño inicial de 1.65m y un tope de 380 partículas activas.
- **Efecto de Jugabilidad:** La densa estela de humo negro y ascuas ciega momentáneamente a los jugadores cercanos a la pelota, dificultando medir el momento exacto del golpeo y aportando un desafío táctico extra.

---

## 4. Paisaje Sonoro: Transiciones `Morphing`

Se integró el efecto sonoro [`Morphing.mp3`](file:///D:/UnityProjects/CapsuleArena/Assets/Audio/SFX/Morphing.mp3) en el catálogo de audio y se conectó a tres eventos críticos del ciclo de juego:

1. **Metamorfosis del Balón (`ArenaHazardBallDriver.cs`):** Cada vez que la pelota cambia de estado (de normal a fuego, hierro o explosiva, entre estados elementales, o al recuperar la normalidad), se dispara `PlayMorphing()`.
2. **Reaparición de la Pelota (`BallRespawnManager.cs`):** Suena cada vez que la pelota efectúa su reaparición central tras un gol o un saque de banda (omitiendo el spawn estático de inicio de partida).
3. **Reaparición de Jugadores (`PlayerRespawnManager.cs`):** Al teletransportar a los jugadores a sus puntos de spawn tras un gol o corrección de posición, se emite `Morphing` con un filtro de debounce de 0.25s para evitar solapamientos estridentes en partidas 2v2.

---

## 5. Físicas de Balón e Impacto sobre Jugadores (Knockback Dinámico)

En [`BallController.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Ball/BallController.cs) se implementó la respuesta física cuando la pelota choca contra un jugador que no ha iniciado un golpe previo:

```
Fórmula de Desplazamiento por Impacto:
Si velocidad <= velocidad_base (12 m/s):
    Distancia = 0.2 m
Si velocidad > velocidad_base:
    % Extra = (velocidad - velocidad_base) / velocidad_base * 100
    Distancia = 0.2 m * (% Extra / 2)
    (Ejemplo: +20% extra -> 2.0 m; +40% extra -> 4.0 m)
```

- **Exenciones de Diseño:**
  - Si el jugador está ejecutando un **Dash** (`motor.IsDodging`), se considera que esquiva la trayectoria y no sufre empuje.
  - Si el jugador está en postura de **Hold para Catch** (`carry.WantsGrab`), el impacto es absorbido y se convierte en captura o desvío controlado en lugar de colisión dañina.
- **Prevención de Desbordamiento:** El impulso aplicado mediante `ForceMode.VelocityChange` se acota a un máximo de seguridad de 80 unidades para evitar eyecciones anómalas en rallies extremadamente altos.

---

## 6. Animación Procedural del Personaje y Control de Inercia

En [`PlayerMotor.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Player/PlayerMotor.cs) se introdujo un sistema de animación física procedural sin dependencias de clips esqueléticos externos:

1. **Desacoplamiento Visual (`CapsuleVisual`):**
   - Para evitar que las inclinaciones visuales desvíen la verticalidad de la cápsula física o perturben el eje de la cámara, el renderer se traslada dinámicamente a un nodo hijo denominado `CapsuleVisual`.
2. **Inclinación Dinámica (*Tilt*):**
   - **Al caminar:** Inclinación máxima de **12°** hacia adelante o hacia los lados según el vector de movimiento.
   - **Al esprintar:** Inclinación acentuada de **24°** que acentúa la sensación de velocidad y peso cinético.
   - **Retorno elástico:** Mediante `Mathf.Lerp` con factor de suavizado (`tiltSmoothSpeed = 14`), la cápsula recupera su verticalidad al soltar los controles.
3. **Giro Procedural de 360° en Dash:**
   - Durante la ejecución del dash lateral, el modelo visual ejecuta una rotación suave de 360 grados sobre el eje longitudinal (`rollAngle = -currentDashSide * 360f * spinProgress`), ofreciendo una acrobacia visual pulida.
4. **Blindaje de Rotaciones en PhysX:**
   - Se activó `rb.freezeRotation = true`, `rb.constraints = RigidbodyConstraints.FreezeRotation` y la anulación en cada paso físico de `rb.angularVelocity = Vector3.zero`, erradicando definitivamente cualquier efecto de giro descontrolado (peonza) ante colisiones angulares.

---

## 7. Cámara Inteligente con Detección de Colisiones (Spring-Arm)

En [`CameraModeController.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/Gameplay/Player/CameraModeController.cs) se refactorizó por completo el posicionamiento en tercera persona y modo hombro:

- **Sustitución de Raycast por SphereCast:** Se lanza un trazado esférico de radio configurable (`collisionRadius = 0.22m`) desde un punto situado a 0.55m del pivote del jugador, evitando que la propia cápsula del jugador sea detectada como obstáculo.
- **Amortiguación Asimétrica:**
  - Al aproximarse a un obstáculo o pared: respuesta instantánea (`smoothTime = 0.04s`) para impedir que la cámara atraviese la geometría.
  - Al alejarse hacia espacio abierto: transición amortiguada suave (`smoothTime = 0.22s`) para eliminar saltos bruscos.
- **Eliminación de Clics en Torso:** Se removió la detección táctil sobre la malla del jugador, la cual generaba conmutaciones de cámara no deseadas durante combates intensos en pantallas táctiles o simuladores.
- **Snap Inmediato:** Al cambiar voluntariamente de modo mediante atajos (1, 2, 3) o botón de interfaz, la cámara realiza un *snap* inmediato a la distancia óptima.

---

## 8. Pulido de Controles Táctiles Móviles y HUD

En [`MobileTouchControls.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/UI/Mobile/MobileTouchControls.cs):
- **Enrutamiento Estricto de Dedos (Finger ID Routing):** Se individualizó el seguimiento del joystick de movimiento (`_joystickFingerId`), botón de golpe ligero (`_lightFingerId`), botón fuerte (`_strongFingerId`) y toques libres dedicados al giro de cámara (`_cameraFingers`).
- **Prevención de Bloqueos:** Se erradicó el error donde arrastrar la cámara cerca del borde izquierdo secuestraba los comandos de movimiento, o donde un dedo sobre un botón impedía rotar la visión con el otro.
- **Reset de Seguimiento:** Incorporado `ResetTouchTracking()` tras respawns o cambios de fase para limpiar toques huérfanos.

---

## 9. Watchdog de Seguridad de Límites (`PlayerRespawnManager.cs`)

Para evitar situaciones límite donde un jugador pudiera quedar atrapado fuera de la pista o caer al vacío por colisiones a alta velocidad:
- Se añadió un bucle supervisor que se ejecuta cada 3.0 segundos.
- Compara la posición del jugador con el rectángulo jugable (`ArenaConfigurator.TryGetPlayRect`) aplicando una tolerancia de 3.5m.
- Si detecta que un jugador se encuentra fuera de coordenadas o por debajo de `Y = -4.0`, ejecuta de manera autoritativa un teletransporte de rescate al punto de spawn correspondiente.
- En partidas online, el teletransporte se sincroniza a través de `NetworkPlayerInputGate.TeleportOwnerClientRpc`.

---

## 10. Renovación de Arte de Interfaz (UI) y Botones

- **Nuevos Sprites Estilizados:** Incorporada la serie de botones en [`Assets/UI/Images/Buttons/`](file:///D:/UnityProjects/CapsuleArena/Assets/UI/Images/Buttons/):
  - `clossetCool.png`: Acceso al armario y personalización.
  - `rankingsCool.png`: Tablas de clasificación regional e internacional.
  - `refreshCool.png`: Actualización de salas y clasificaciones.
  - `returnCool.png`: Navegación de retorno intuitiva.
  - `saveCool.png` y `shutdownCool.png`: Operaciones de sistema y persistencia.
- **Componente `Billboard.cs`:** Nuevo script para asegurar que indicadores sobre la cabeza y etiquetas contextuales en el espacio 3D se mantengan permanentemente orientados a la cámara activa.
- **Políticas de Plataforma en Menús:** En [`MatchCreationController.cs`](file:///D:/UnityProjects/CapsuleArena/Assets/UI/Script/MatchCreationController.cs), las modalidades locales se deshabilitan elegantemente en dispositivos táctiles manteniendo una opacidad legible (85%) sin transparencias excesivas.

---

## 11. Conclusión y Estado de Entrega

La **Fase 14 (ImprovingGamePlay)** dota a CapsuleArena de la madurez, precisión física y respuesta audiovisual necesarias para una experiencia competitiva sólida. Todos los subsistemas han sido verificados tanto en juego local como en partidas replicadas mediante Netcode y Unity Relay, cumpliendo plenamente los estándares exigidos para la evaluación del TFG.
