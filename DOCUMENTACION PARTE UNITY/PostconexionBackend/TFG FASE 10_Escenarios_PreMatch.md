# TFG FASE 10 — Escenarios de arena y selección en PreMatch

**Estado:** completada (agosto 2026).  
**Rama:** `release/fase10` (desde `release/fase9`).  
**Backend:** sin cambios en esta fase.  
**Siguiente:** Fase 11 — buffs, debuffs, hielo, pickups (ver `TFG FASE 11_Gameplay.md`).

**Precondiciones cumplidas:** Fase 9 (HTTPS, auth, rankings). Shells de partida: `Training2players` (local) y `SceneOnlineMatch` (online).

---

## Objetivo

Sustituir la arena única (“cubo gris”) por **escenarios visuales seleccionables** antes de jugar. El host (online) o el jugador (local) elige **duración** y **escenario**; al iniciar la partida se aplica el tema elegido. El **tamaño** del campo sigue ligado al modo de sala (1v1 pequeño, 2v2 grande), no al tema visual.

**Fuera de alcance (Fase 11):** buffs, debuffs, cajas, hielo jugable, i-frames, lógica de pickups.

---

## Entrega realizada

| Área | Resultado |
|------|-----------|
| Catálogo | `ArenaCatalog` (`Resources/ArenaCatalog.asset`) con 3 temas |
| Escenas shell | 2 escenas en Build Settings (no se duplicaron escenas por tema) |
| Temas visuales | Prefabs `ArenaTheme_*` instanciados en runtime |
| UI local | Sliders de duración y escenario en `PanelInputSelection` |
| UI online | Mismos sliders en `PanelPreMatch`; solo el host cambia ajustes |
| Sincronización red | Duración + índice de escenario vía `CA_PM_SETTINGS` |
| Modo 1v1 local | `LocalArenaBootstrap` fuerza geometría 1v1 y spawn correcto |
| Partida online | Tema aplicado en host y guests (`ArenaThemeRuntime` + RPC) |

---

## Arquitectura: theme swap (no escenas duplicadas)

En lugar de copiar `Training2players` / `SceneOnlineMatch` por cada tema, se mantiene **una escena local y una online**. Al cargar la partida:

1. Se lee `arenaId` desde `MatchConfig` / PreMatch.
2. `ArenaThemeRuntime.ApplyTheme(arenaId)` destruye el `ArenaTheme_*` de la escena e instancia el prefab del catálogo.
3. `NetworkMatchBootstrapOnline` / `LocalArenaBootstrap` re-enlazan goles, spawns, pelota y `ArenaConfigurator`.

Ventajas: menos escenas en Build Settings, un solo bootstrap de red, mismos contratos de spawn/goles en todos los temas.

```
MatchConfig.arenaId  ──►  ArenaCatalog.themePrefab
                              │
                              ▼
                    ArenaThemeRuntime.ApplyTheme()
                              │
              ┌───────────────┴───────────────┐
              ▼                               ▼
     LocalArenaBootstrap          NetworkMatchBootstrapOnline
     (Training2players)           (SceneOnlineMatch + Sync RPC)
```

---

## Catálogo (`ArenaCatalog`)

Asset: `Assets/Resources/ArenaCatalog.asset`  
Script: `Assets/Gameplay/Match/Arenas/ArenaCatalog.cs`

| Campo | Uso |
|-------|-----|
| `arenaId` | Identificador estable en `MatchConfig` y red |
| `displayName` | Nombre para UI / logs |
| `preview` | Textura miniatura en slider de escenario |
| `themePrefab` | Prefab raíz del tema (sustituye `ArenaTheme_*` en escena) |
| `enabled` | Si false, no aparece en el selector |

**Entradas actuales:**

| Índice slider | `arenaId` | Prefab | Preview |
|---------------|-----------|--------|---------|
| 0 | `chinese_castle` | `ArenaTheme_CastleChinesse` | `ChinesseCastleMini.jpg` |
| 1 | `japanese_hood` | `ArenaTheme_JapanesseHood` | `JapanesseHood.bmp` |
| 2 | `old_ruins` | `ArenaTheme_Ruis` | `Ruins.jpg` |

Default: `chinese_castle`.

`MatchConfig.arenaId` deja de ser el string `"Default"` ignorado; se rellena al lanzar partida local u online.

---

## UI: dos sliders (local y online)

Misma UX en **creación local** (`InputSelectionController`) y **PreMatch online** (`OnlinePreMatchPanelController` + `OnlinePreMatchService`).

| Slider | Rango | Comportamiento |
|--------|-------|----------------|
| **Duración** | 2–15 minutos | Enteros; texto “N min”; se guarda en `MatchConfig.matchDurationMinutes` |
| **Escenario** | índice 0–2 | Enteros; miniatura (`StageImageMiniature` / `GameStageImage`) según catálogo |

**Online:** solo el **host** puede mover los sliders. Los invitados ven la miniatura y duración sincronizadas (`OnSettingsChanged`). Al pulsar Play, el host envía la configuración final y todos cargan `SceneOnlineMatch` con el mismo `arenaId`.

**Local:** ambos sliders son interactuables; al lanzar 1v1 se escribe `MatchConfig` y se carga `Training2players`.

---

## Sincronización PreMatch (online)

Canal existente de PreMatch — mensaje **`CA_PM_SETTINGS`** (no hace falta `CA_PM_ARENA` aparte):

- Payload: `matchDurationMinutes` (2–15) + `stageIndex` (0–2).
- Host hace broadcast al cambiar sliders y al invitar clientes (`InviteAllClientsRoutine`).
- `OnlinePreMatchService.SelectedArenaId` resuelve `StageArenaIds[stageIndex]`.
- `CommitMatchConfigForOnline()` escribe `arenaId` y duración en `MatchConfigStore` antes del `LoadScene`.

Escena Netcode cargada: siempre **`SceneOnlineMatch`**. El tema se aplica **después** del load en servidor y clientes (`NetworkVariable` `_syncedArenaId` + `SyncArenaThemeClientRpc`).

---

## Contrato de prefab de tema

Cada `ArenaTheme_*` debe mantener la jerarquía que esperan respawn, goles y configurador:

```
ArenaTheme_*  (+ ArenaConfigurator, GoalDetector, GameStateManager, PlayerRespawnManager, …)
  Ground / PlayArea
  Scenario / 1vs1  y  2vs2
  OuterRing                    (visible en 2v2)
  Goals / Goals1vs1 y Goals2vs2
  PlayerSpawns_1v1 / PlayerSpawns_2v2
  BallSpawns_1v1 / BallSpawns_2v2
Ball   (escena shell; no dentro del prefab de tema)
```

Rutas usadas por código: `PlayerRespawnManager`, `BallRespawnManager`, `NetworkMatchBootstrapOnline.ApplyArenaThemeAndRebind`, `LocalArenaBootstrap`.

**Tamaño de campo** (sin cambios respecto a fases anteriores):

| Modo | Área aprox. | Activación |
|------|-------------|------------|
| 1v1 | ~40×40 | `ArenaConfigurator.Apply(OneVsOne)` |
| 2v2 | ~60×60 | `ArenaConfigurator.Apply(TwoVsTwo)` desde modo de sala |

Local: `LocalArenaBootstrap` desactiva `MatchModeSelector` offline y fuerza 1v1.  
Online: `NetworkMatchBootstrapOnline.ForceMatchModeFromLobby()`.

---

## Archivos principales

```
Assets/Gameplay/Match/Arenas/
  ArenaCatalog.cs
  ArenaThemeRuntime.cs
Assets/Resources/ArenaCatalog.asset
Assets/Prefabs/Arenas/
  ArenaTheme_CastleChinesse.prefab
  ArenaTheme_JapanesseHood.prefab
  ArenaTheme_Ruis.prefab
Assets/Gameplay/Match/LocalArenaBootstrap.cs
Assets/Core/Networking/Runtime/NetworkMatchBootstrapOnline.cs
Assets/Core/Networking/Runtime/PreMatch/OnlinePreMatchService.cs
Assets/UI/Networking/OnlinePreMatchPanelController.cs
Assets/UI/Script/InputSelectionController.cs
Assets/UI/Images/Icons/
  ChinesseCastleMini.jpg
  JapanesseHood.bmp
  Ruins.jpg
Assets/Scenes/Training2players.unity
Assets/Scenes/SceneOnlineMatch.unity
ProjectSettings/EditorBuildSettings.asset
```

---

## Criterio de cierre — cumplido

1. Host en PreMatch elige duración (2–15 min) y escenario (0–2); invitados ven la misma miniatura y minutos.
2. Play online carga la arena correcta para todos (misma escena + mismo `arenaId` / tema).
3. 1v1 → campo pequeño; 2v2 → grande, en los tres temas.
4. Local usa el mismo catálogo y sliders; aplica tema al entrar en `Training2players`.
5. Goles, respawn, timer, fin de partida y report online verificados en pruebas (p. ej. `chinese_castle`, 1v1, 2 min).
6. Buffs / debuffs / efectos → **Fase 11** (no implementados aquí).

---

## Fuera de esta fase (recordatorio)

- Buffs, debuffs, hielo, pickups, hazards → **Fase 11**
- SMTP / recuperación de contraseña real → final del TFG
- Relay / dedicated server Netcode
- Duplicar escenas por tema (descartado a favor de theme swap)

---

## Referencias cruzadas

- Fase 9: `TFG FASE 9_HTTPS_Rankings_Recovery.md`
- Fase 11: `TFG FASE 11_Gameplay.md`
