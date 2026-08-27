# TFG FASE 11 — Gameplay de arena (buffs, pelota, habilidades)

**Estado:** implementada como **BasicGamePlay** (agosto 2026). Rama/commit: `Phase 11 BasicGamePlay`.  
**Fase 10:** cerrada. **Fase 12:** i-frames, estados de cabeza/KO, pickups y HUD de CD (ver `TFG FASE 12_AdvancedGamePlay.md`).  
**SMTP / Hotmail:** después del gameplay avanzado (final del TFG).

**Precondiciones:** Fase 10 completada — catálogo de escenarios, sliders duración/escenario (local y online), theme swap en `Training2players` / `SceneOnlineMatch`. Sockets de gameplay (hielo, pickups) se añaden en esta fase.

**Repositorio:** cliente Unity. Backend no es requisito (efectos son Netcode host-authoritative, como el golpe a la pelota).

---

## Objetivo

Que el partido deje de ser un Pong simétrico. Sistemas **ajustables por Inspector** (tiempos, % velocidad, ventanas). Primero que se sienta bien en local; luego replicar online igual que `RequestBallHit`.

---

## Decisiones de input (importante)

Hoy **clic derecho = HitStrong** (`inputactions` → `HitStrong`). No está libre.

| Acción | Teclado / ratón (Fase 11) | Gamepad |
|--------|---------------------------|---------|
| Golpe ligero | Clic **izquierdo** (igual) | RT |
| Golpe fuerte | **F** (se mueve aquí) | LT (igual) |
| Coger / soltar pelota | Clic **derecho** | LB |
| Dash lateral | Doble tap A/D (igual) | Doble tap stick X |
| I-frames | Segundo dash **seguido al mismo lado** | igual |

Si al probar F/LB no encaja, se retoca el asset de Input; la regla es: **derecho = coger/soltar**.

---

## Subfases

| Subfase | Entrega |
|---------|---------|
| **11.1** | Pelota: +15 % velocidad por golpe **sin tocar suelo**; el impacto empuja / manda volando según velocidad. |
| **11.2** | Coger pelota: ventana corta, 3 s de porte, lanzar o explosión + aturdimiento 3 s, CD 6 s. |
| **11.3** | Dos dashes seguidos al mismo lado → 1 s de invulnerabilidad (la pelota atraviesa). |
| **11.4** | Estados de jugador: hielo (inercia), golpe a la cabeza (ciego medio / controles invertidos), KO al suelo. |
| **11.5** | Buffs/debuffs de escenario (spawn, cajas o anclas). Un mecanismo primero; el resto se decide en esa subfase. |
| **11.6** | Ajuste fino + online (RPCs) + HUD mínimo de estados/CD. |

---

## 11.1 Pelota (cadena aérea)

`BallController` hoy: Rigidbody, `maxSpeed` 22, golpe `ApplyHit` (light 12 / strong 18).

Reglas:

1. Cada golpe a la pelota **antes de que toque suelo** multiplica velocidad × **1.15** (Inspector).
2. Tocar suelo (o reset de gol) **rompe la cadena** y vuelve al multiplicador 1.
3. Al golpear a un rival, la fuerza escala con la velocidad actual: roce / empujón / “volar”. Umbrales en Inspector.
4. Tope de velocidad para que no salga del mundo (subir o sustituir el clamp 22).

Online: el host aplica la cadena; clientes interpolan pose como ahora.

---

## 11.2 Coger / soltar / explotar

Nueva acción `CatchBall` (clic derecho).

| Parámetro | Default | Notas |
|-----------|---------|--------|
| Ventana de agarre | ~0.20–0.35 s | Distancia + que la pelota se acerque al jugador. Ajustable. |
| Tiempo de porte | 3 s | Puede andar; no golpearla mientras la lleva. |
| Lanzar | clic derecho otra vez **o** HitLight/HitStrong | Impulso hacia la cámara / aim. |
| Soltar sin lanzar | clic derecho suave / hold-release (definir en 11.2) | Pelota cae a los pies. |
| Explosión si se agota el porte | aturdimiento **3 s** | No lanzó a tiempo. |
| Cooldown tras coger | **6 s** | Aunque suelte o lance. No puede volver a coger. |

“Soltar ≠ lanzar”: soltar no da impulso; igual consume el CD de 6 s.

Implementación prevista: pelota kinematic parented al jugador durante el porte (host authority online).

---

## 11.3 I-frames con doble dash

Ya existe dash: doble tap A/D, `dashDuration` 0.35 s, `dashCooldown` 0.6 s, `IsDodging` durante el dash.

Nuevo: dos dashes **consecutivos al mismo lado** (ventana combo, p.ej. 1.0–1.4 s desde el primero, incluyendo el CD) → **1 s** en el que:

- la pelota **no aplica hit** al jugador (layer / ignore / flag `IsBallPhasing`);
- opcional: VFX / flash.

Un dash suelto sigue siendo solo el dodge corto actual. Números en Inspector.

---

## 11.4 Estados sobre el jugador

Capa `PlayerStatusEffects` (o similar) que `GameplayPauseApplier` también respete (en pausa/gol no se tiran tiempos raros, o sí se pausan — decidir: **pausar timers en GoalPause**).

### Hielo

Trigger `IceZones` de Fase 10. En hielo: menos fricción / más inercia (`PlayerMotor.acceleration` bajo, `linearDamping` bajo). Al salir, lerp de vuelta. Un escenario puede tener mucho hielo, el otro poco o nada.

### Golpe fuerte a la cabeza

Si un **golpe fuerte** (o pelota por encima de umbral de velocidad) impacta en collider `Head` (hijo del prefab):

Elegir **al azar** uno:

| Efecto | Duración (default) | Feedback |
|--------|--------------------|----------|
| Medio campo negro (un ojo) | 2–4 s | UI fullscreen: máscara mitad izq/dcha al azar |
| Controles invertidos | 2–4 s | `Move` y look × −1 |

### KO

Si **mientras** está bajo un efecto de cabeza (o con un segundo impacto fuerte seguido, umbral en Inspector) → cae al suelo **inconsciente** N segundos: sin input, cápsula tumbada o trigger de animación placeholder.

Los tres tiempos se tunean jugando; los defaults de esta tabla son punto de partida.

---

## 11.5 Buffs / debuffs de escenario

Cada mapa tendrá pickups distintos. **Cómo se obtienen se cierra al empezar 11.5**, no ahora. Candidatos:

- spawn aleatorio en `PickupSpawns`
- cajas destructibles
- activar una pieza del escenario (placa, botón)

Empezar por **un** canal (recomendado: spawn en puntos) y reutilizarlo en los dos mapas con tablas distintas (`ArenaCatalog` o componente por escena: lista de effect-ids + pesos).

Ejemplos de efectos (no hace falta todos en el primer corte):

- speed up / slow
- golpe más fuerte un tiempo
- hielo en los pies aunque no haya zona
- CD de catch reducido
- pelota más pesada / más ligera

Aleatorios de mapa vs “el jugador los activa”: ambos caben; el mapa define la tabla.

---

## 11.6 Online y HUD

Mismos puntos de autoridad que el hit de pelota (`NetworkMatchBootstrapOnline`):

- catch / carry / explode
- status (hielo, ceguera, invert, KO, i-frames)
- pickup spawn (server spawnea)

HUD mínimo (local player): icono de estado, barra de porte 3 s, CD de catch 6 s, flash de i-frames.

---

## Fuera de Fase 11

- SMTP / correo real de recuperación
- 9.4 hardening
- Relay / anti-cheat
- Premium / más modelos de cápsula
- Audio/FX completo (placeholders sí; OST no es cierre)
- Tercer escenario si no se hizo en 10

---

## Criterio de cierre

1. Cadena aérea de pelota perceptible y el rival vuela más cuanto más rápido va el balón.
2. Coger/soltar/lanzar/explotar con los tiempos 3 s / 3 s / 6 s y ventana ajustable.
3. Doble dash al mismo lado → 1 s atravesado por la pelota.
4. Hielo, ceguera a medias, invert y KO se sienten y se ven.
5. Al menos un sistema de pickup por escenario, distinto entre mapa A y B.
6. 1v1 local y online 1v1/2v2 no rompen goles ni timer.

Después: **SMTP** (código real al Hotmail) como cierre de backend, no como gameplay.
