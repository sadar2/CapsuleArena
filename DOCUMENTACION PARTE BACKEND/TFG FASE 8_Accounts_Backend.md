# TFG FASE 8 — Cuentas reales, backend y online sin mocks

**Estado:** completa (agosto 2026).  
**Entorno acordado:**
- **Servidor API + Postgres** → Linux Mint 22.2 (VM VirtualBox)
- **Unity (Editor + builds)** → PC host Windows 11

**Precondiciones:** Fases 7.3–7.5 (lobby mock, PreMatch, sync, leave).

---

## Objetivos

1. Sustituir login mock por **cuentas reales** en BD externa. ✅
2. **Sesión única:** una cuenta no puede estar activa en dos dispositivos a la vez. ✅
3. Almacenar perfil, 4 cápsulas y estadísticas en servidor. ✅
4. Tras partida o abandono online, **actualizar stats** en servidor. ✅
5. **Quitar mocks** (login, directorio de salas JSON local). ✅
6. Partidas siguen alojadas por **Host jugador** (Netcode); el servidor no simula gameplay. ✅

---

## Decisiones cerradas

| # | Decisión |
|---|----------|
| 1 | **Registro real** en 8.1 (no depender solo de cuentas seed). Seeds opcionales solo para desarrollo. |
| 2 | **Sesión única con desafío:** si B intenta login y A ya está conectado → A recibe “¿Desconectar?”; si acepta → A logout + B entra; si rechaza → B recibe “Petición denegada”. |
| 3 | **Stack:** Node.js (TypeScript) + PostgreSQL. Cliente Unity en C# con HTTP/WebSocket. |
| 4 | **Abandono:** quien se va → derrota + `disconnects++`. El otro **no** gana victoria. |
| 5 | **Sin mocks:** salas y auth en servidor real. |
| 6 | UI de rankings, HTTPS, recuperar contraseña → **Fase 9** (completa; 9.4 y SMTP aplazados). |

---

## Modelo de datos (entregado)

Esquema refactorizado respecto al borrador inicial:

### `users`
- Auth: `id`, `email`, `password_hash`, timestamps

### `profiles`
- `display_name`, cápsulas (4 slots + active), stats competitivas (`matches_played`, `wins`, `draws`, `losses`, `disconnects`, `points`, …)

### `personal_data`
- PII + `continent` (`europe|asia|america|africa|oceania`) para ranking regional

### `sessions`
- Sesión única por usuario + token

### `rooms`
- Metadatos de sala (sustituye directorio JSON local)

### `match_reports`
- Auditoría post-partida / abandono

---

## API entregada

| Método | Ruta | Uso |
|--------|------|-----|
| POST | `/auth/register` | Crear cuenta |
| POST | `/auth/login` | Login (puede quedar `pending` si hay sesión activa) |
| POST | `/auth/logout` | Cerrar sesión |
| POST | `/auth/login/respond` | A acepta/rechaza desafío de B |
| GET | `/me` | Perfil + stats + cápsulas |
| PUT | `/me/profile` | Actualizar nickname, datos, cápsulas |
| GET/POST | `/rooms` | Listar / crear sala |
| POST | `/rooms/:id/join` | Unirse |
| POST | `/matches/report` | Resultado post-partida |
| GET | `/rankings/regional` | Por continente |
| GET | `/rankings/international` | Global |

**WebSocket `/ws`:** sesión única (desafío accept/deny, kick `SESSION_REPLACED`).

> **Nota:** endpoints de rankings existen desde Fase 8. La **pantalla de rankings**, HTTPS y recuperar contraseña están en **Fase 9**.

---

## Subfases

| Subfase | Entrega | Estado |
|---------|---------|--------|
| **8.1** | Servidor Node+TS + Postgres (Docker). Register/login/logout. Hash bcrypt. | ✅ |
| **8.2** | WebSocket: desafío de sesión única (aceptar / denegar). | ✅ |
| **8.3** | Unity: `AccountApiClient`, login/registro real, token, fin de mock. | ✅ |
| **8.4** | Sync perfil + 4 cápsulas + Closet con API. | ✅ |
| **8.5** | Salas en servidor (quitar dependencia de mock de directorio). | ✅ |
| **8.6** | Report post-partida/abandono + `PanelReportEndGame` + API rankings. UI rankings → Fase 9. | ✅ |

---

## Red VM ↔ Windows (dev Fase 8)

1. VirtualBox: adaptador **puente** o **NAT + reenvío de puertos** (3000 API, 5432 solo interno).
2. Servidor escucha en `0.0.0.0`.
3. Unity: `http://<IP_VM>:3000` vía `BackendConfig` (HTTP en desarrollo).
4. Firewall Mint: permitir puerto 3000 desde la red del host.

HTTPS de producción / rankings UI / recuperar password → **Fase 9** (ver `TFG FASE 9_HTTPS_Rankings_Auth.md`).

---

## Reglas de stats (abandono)

- **Fin limpio** (tiempo/marcador): victoria / empate / derrota + `matches_played++`.
- **Abandono / disconnect forzado:** solo el que se va → `losses++`, `disconnects++`, `matches_played++`. El otro no suma victoria.

---

## Relación con fases

- **7.3–7.5:** se reemplazó mock de auth y salas; se mantiene Netcode host/client.
- **Fase 9:** UI rankings, HTTPS, recuperar password (completa; ver `TFG FASE 9_HTTPS_Rankings_Auth.md`).
- **Fase 10–11:** escenarios + gameplay (Unity). SMTP real al final del TFG.
