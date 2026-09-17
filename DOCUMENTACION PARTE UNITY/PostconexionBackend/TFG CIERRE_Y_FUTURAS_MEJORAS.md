# CapsuleArena — Cierre del TFG y futuras mejoras

**Producto:** cliente Unity 6 URP (Beta jugable) + backend Linux (Docker + Nginx TLS).  
**Fecha de cierre de alcance:** agosto 2026.  
**Rama de referencia:** `release/fase11-BasicGamePlay`.

Este documento congela lo que se entrega y lo que **no** se implementa. El tribunal evalúa un vertical cerrado, no una lista infinita de sistemas.

**La profundidad de producto se cierra en Fase 13.** No se abren más sistemas (ni Fase 12, ni dedicated server, ni Android). Lo que queda es pulir una release Windows, afinar gameplay sobre lo ya hecho y recoger bugs de playtest. Una versión táctil Android, si hay tiempo después, es una **fase de mejoras**, no deuda de esta Beta.

---

## Qué se entrega (cerrado)

| Área | Contenido |
|------|-----------|
| Cuentas | Registro, login, sesión WebSocket, perfil / armario (4 cápsulas) |
| Backend | HTTPS 8443, salas, reportes, rankings (internacional / regional). SMTP real **no**. |
| Local | 1v1 split-screen, `Training2players`, theme swap de 3 escenarios |
| Online | Lobby, PreMatch, `SceneOnlineMatch` 1v1/2v2, host-authoritative |
| Internet | **Fase 13:** Unity Relay para la partida; API por NAT 8443 / host público. Backend: `address` opaco + `X-Session-Token` |
| Escenarios | Chinese Castle, Japanesse Hood, Old Ruins (tamaño 1v1/2v2) |
| Gameplay Beta | Rally, golpes, loft, remate aéreo, carry/explode, OOB, hazards, Ready/Go/GAME OVER |
| HUD | Goles de equipo + tiempo restante (desaparece con el reporte) |
| Audio | Música de menú/partido/fin, SFX, volúmenes, pitch en los últimos 30 s (rampa 3 s a 1.3) |
| Config | Sliders música/FX |

**Hazards en Beta:** únicos Rocks / Ice / Flood; activables Wind, LowGravity, Fatigue, EnergyDrink, Nausea; pelota Iron, Fire, Explosive.

**Input de cierre:** WASD, sprint, doble salto, dash, LMB ligero / RMB fuerte; **coger = mantener el golpe**. No hay `CatchBall` dedicado.

---

## Qué no entra (futuras mejoras)

Prioridad orientativa, no compromiso de implementación:

1. **I-frames** de doble dash al mismo lado (~1 s, pelota atraviesa).
2. **Golpe a la cabeza / KO** (ceguera a medias, invert de look, tumbarse).
3. **Pickups / cajas** por escenario.
4. HUD de **porte / CD / estados** (el marcador ya está).
5. Input **CatchBall** en clic derecho.
6. **SMTP** real (Hotmail) y endurecimiento 9.4.
7. **Let’s Encrypt** / dominio fijo para no instalar `server.crt`.
8. **Dedicated server** de simulación (el host sigue siendo un jugador).
9. Anti-cheat, Premium, más modelos de cápsula.
10. IP pública dinámica automática (DynDNS) en `BackendConfig`.
11. **Cliente Android / pantalla táctil** — **hecho** (septiembre 2026, mejoras post-cierre). Guía: `TFG ANDROID_Cliente_Tactil.md`.

---

## Cómo empaquetar la entrega

### Código

- Cliente: este repo, rama `release/fase11-BasicGamePlay`.
- Backend: repo CapsuleArena-Server (Docker + Nginx). Fase 13 añade `X-Session-Token` en el middleware y confirma que `POST /rooms.address` es un string opaco (`relay:…`), no IPv4. Detalle: `DOCUMENTACION PARTE BACKEND/TFG FASE 13_Relay_Auth_Salas.md`.
- Abrir una vez el Editor para que Package Manager baje `com.unity.services.multiplayer`.

### Build de jugador (Windows)

En Unity: **File → Build Settings → PC, Mac & Linux Standalone (Windows)** → escenas Login, MainMenu, Training2players, SceneOnlineMatch → **Build**.  
Incluir `server.crt` para los testers (Trusted Root) si se sigue con certificado autofirmado.

### Documentación al tribunal

Carpeta `DOCUMENTACION PARTE UNITY` + `DOCUMENTACION PARTE BACKEND`. Lectura sugerida:

1. Fases 7–9 (online, HTTPS, rankings)
2. Fase 10 (escenarios / PreMatch)
3. Fase 11 Word/HTML **Beta** (verdad de gameplay; el `.md` de 11 es el plan antiguo)
4. Fase 12 (aplazada; HUD no vive ahí)
5. Fase 13: Word `TFG FASE 13_Relay_Internet.docx` (memoria) + `.md` Unity/backend
6. Este cierre
7. Fase 14: Memoria técnica `TFG FASE 14_ImprovingGamePlay.md` (refinamiento audiovisual, VFX de gol, hazards, SFX morphing, knockback y físicas).

### Demo recomendada

1. Local 1v1, un escenario, gol + HUD + fin.
2. Online LAN o Relay en casa (dos PCs).
3. (Opcional) un cliente fuera de casa: API 8443 pública + Relay.

---

## Decisión de alcance

Se consolida la base en **Fase 13** (Relay / Internet y cliente Android táctil en 13.3) y se corona con la **Fase 14 (ImprovingGamePlay)** dedicada al pulido competitivo, feedback sensorial y estabilidad de físicas. Detalle completo en `TFG FASE 14_ImprovingGamePlay.md`.
