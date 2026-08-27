# TFG FASE 12 — Gameplay avanzado (i-frames, estados, pickups, HUD)

**Estado:** planificada (agosto 2026). **Fase 11 BasicGamePlay cerrada.**  
**Precondiciones:** rally, carry, hazards de escenario/activables/pelota, audio de partida y configuración de volúmenes ya están en el cliente.

**Repositorio:** cliente Unity. Misma autoridad host que el golpe y los hazards de Fase 11.

---

## Objetivo

Completar lo que el plan original de Fase 11 dejó fuera de la Beta: dodge largo, estados sobre el jugador, pickups de mapa y HUD de portes/CDs.

---

## Alcance

| Ítem | Entrega |
|------|---------|
| **12.1 I-frames** | Dos dashes seguidos al mismo lado → ~1 s en el que la pelota no aplica hit (`IsBallPhasing`). VFX/flash opcional. Un dash suelto sigue siendo el dodge corto de Fase 11 (0.35 s). |
| **12.2 Estados de cabeza / KO** | Golpe fuerte (o pelota rápida) en collider `Head`: al azar medio campo negro **o** controles invertidos (2–4 s). Segundo impacto fuerte o combo → KO al suelo N segundos. Pausar timers en GoalPause. |
| **12.3 Pickups de escenario** | Canal único (spawn en puntos o cajas). Tablas distintas por mapa (`ArenaCatalog` / componente de tema). Ejemplos: speed, golpe más fuerte, hielo en los pies, CD de catch reducido, pelota más pesada/ligera. |
| **12.4 Input catch (opcional)** | Si al jugar no encaja el hold del golpe: acción `CatchBall` en clic derecho y mover HitStrong a **F** / LB. |
| **12.5 HUD** | Icono de estado, barra de porte (2.0–2.5 s), CD de catch (5 s), flash de i-frames. Local player. |
| **12.6 Online** | Mismos RPCs/host authority que carry y hazards. 1v1 y 2v2 no rompen goles ni timer. |

---

## Fuera de Fase 12

- SMTP / correo real de recuperación
- Relay / anti-cheat
- Premium / más modelos de cápsula

---

## Criterio de cierre

1. Doble dash al mismo lado → 1 s atravesado por la pelota.
2. Hielo de pickup/cabeza, ceguera a medias, invert y KO se sienten y se ven (además del Ice de mapa de Fase 11).
3. Al menos un sistema de pickup por escenario, distinto entre mapas.
4. HUD de porte/CD/estado visible en local y online.
5. 1v1 local y online 1v1/2v2 no rompen goles ni timer.
