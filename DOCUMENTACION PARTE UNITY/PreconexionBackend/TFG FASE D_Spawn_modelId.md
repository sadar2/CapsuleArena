# TFG FASE D — Spawn online por modelId

**Estado:** implementado (arquitectura lista; visualmente todos siguen siendo `capsule_default`).

## Qué hace

1. **`CapsuleModelCatalog`** (ScriptableObject en `Resources/CapsuleModelCatalog`):
   - Mapea `modelId` → prefab de red con `NetworkObject`.
   - Entrada actual: `capsule_default` → `Player_Network`.

2. **`OnlinePreMatchService`**:
   - Al pulsar Start, hace **snapshot** de `modelId` por `clientId`.
   - `TryGetModelIdForMatch(clientId)` lo usa el bootstrap en la escena de partida.

3. **`NetworkMatchBootstrapOnline`**:
   - Por cada cliente: lee `modelId` del PreMatch → resuelve prefab en el catálogo → `SpawnAsPlayerObject`.
   - Escribe `NetworkPlayerIdentity.ModelIdValue` (además de Team/Slot).

4. **`NetworkPlayerIdentity.ModelIdValue`**:
   - `NetworkVariable<FixedString64Bytes>` para HUD / cosmetics futuros.

## Cómo añadir un modelo nuevo más adelante

1. Crear prefab de red (copia de `Player_Network` con otro mesh/material).
2. Añadirlo a `DefaultNetworkPrefabs`.
3. Añadir entrada en `CapsuleModelCatalog` (`modelId` + prefab).
4. Asignar ese `modelId` al slot del perfil (Closet / unlock).

## Prueba rápida

En consola del host al spawnear debe verse:

`[NetworkMatchBootstrapOnline] Spawned clientId=... modelId=capsule_default -> team=...`

Y al Start:

`[OnlinePreMatchService] Snapshot modelIds for match: N players`
