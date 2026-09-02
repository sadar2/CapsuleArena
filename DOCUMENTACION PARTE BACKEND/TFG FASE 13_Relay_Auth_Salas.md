# TFG FASE 13 — Backend: salas Relay y sesión HTTP

**Estado:** cambios menores sobre Fase 8–9 (agosto 2026).  
**Repo:** `CapsuleArena-Server`.  
**Cliente:** `DOCUMENTACION PARTE UNITY/PostconexionBackend/TFG FASE 13_Relay_Internet.md`.

El backend **no** implementa Unity Relay. Sigue siendo el directorio de cuentas, salas y rankings. Esta fase solo ajusta el **contrato de `POST /rooms`** y el **middleware de auth** para convivir con UGS.

---

## Qué no cambia

| Área | Sigue igual que Fases 8–9 |
|------|---------------------------|
| Docker | `api` :3000 interno, `nginx` TLS 8443, `postgres` |
| Auth de juego | Token de sesión 64 hex, bcrypt, sesión única, WebSocket `/ws` |
| Endpoints de salas | `POST /rooms`, `GET /rooms`, join/leave, heartbeat, delete |
| Prisma `Room` | `host_address` (string), `host_port` (int), heartbeat, status `waiting` / `in_progress` |
| Rankings y `POST /matches/report` | Sin cambios |
| SMTP / Let’s Encrypt | Fuera de alcance |

No hay tabla nueva, ni microservicio de relay, ni puerto UDP en Linux para la partida.

---

## Por qué hay que tocar el servidor

Unity Relay publica un **join code**, no una IPv4. El cliente lo guarda en el mismo campo `address` que antes era “IP del host”. Además, el sign-in anónimo de UGS puede interferir con el header `Authorization` de Unity al crear la sala (`POST /rooms` → 401) mientras login y WebSocket siguen válidos.

---

## 1. Contrato de `POST /rooms`

Archivo: `src/schemas/room.schemas.ts`

```
name        string  3–24, [A-Za-z0-9 ]
maxPlayers  2 | 4
password    opcional, máx. 64
address     string trim, min 3, max 64     ← opaco; no es IPv4
port        int, 1–65535                   ← no admite 0
```

`room.service.ts` copia `input.address` → `hostAddress` e `input.port` → `hostPort` y lo devuelve en el DTO público (`address`, `port`). El listado `GET /rooms` no interpreta el prefijo `relay:`; es el cliente Unity quien lo detecta.

### Valores que envía Unity

| Modo | `address` | `port` |
|------|-----------|--------|
| Relay | `relay:<joinCode>` (p.ej. `relay:ABC12D`) | **7777** (placeholder) |
| LAN fallback | IPv4 de la NIC (p.ej. `192.168.1.73`) | UDP real 7777–7826 |

**Por qué 7777 y no 0:** Zod tiene `.min(1)`. Enviar `port: 0` devolvía `VALIDATION_ERROR` y el cliente mostraba un mensaje genérico de formulario (antes, peor: texto de login). El puerto publicado en Relay **no se usa** para conectar; el guest hace `JoinAllocation` con el join code extraído de `address`.

**Por qué no forzar IPv4 en Zod:** un regex de IPv4 rompería Relay. `host_address` es un identificador opaco de hasta 64 caracteres. El join code UGS (≈6 caracteres) + prefijo `relay:` cabe sin migración Prisma.

Join / leave / heartbeat **no** cambian de schema: el guest no reenvía address/port; el servidor ya los tiene de la creación.

---

## 2. Middleware: `X-Session-Token`

Archivo: `src/middleware/auth.middleware.ts`

### Problema

Tras `AuthenticationService.SignInAnonymouslyAsync` (necesario para Relay), `POST /rooms` podía responder **401 UNAUTHORIZED**. En el mismo cliente, `/me` y el WebSocket seguían con el token CapsuleArena. El header `Authorization: Bearer <64-hex>` que Unity cree enviar puede quedar sustituido por un **JWT de UGS**.

### Contrato

El cliente (`AccountApiClient.SendJson`) envía **los dos**:

```
Authorization: Bearer <token CapsuleArena 64 hex>
X-Session-Token: <mismo token 64 hex>
```

El middleware resuelve el token así:

1. Leer `X-Session-Token` y el Bearer de `Authorization`.
2. Si `X-Session-Token` coincide con `^[a-f0-9]{64}$` → **usar ese** (sesión CapsuleArena).
3. Si no, si el Bearer es 64 hex → usarlo (clientes antiguos / Postman).
4. Si no, usar lo que haya (fallará `validateSessionToken` si es un JWT de Unity).
5. El resto es idéntico a Fase 8: SHA-256, `sessions`, `revokedAt` / `expiresAt`, `response.locals.auth`.

Los JWT de UGS **no** se validan aquí; no son sesiones de CapsuleArena.

Despliegue: copiar el middleware a la VM y levantar **todo** el compose (`api` + `nginx`). Ver sección Docker.

---

## 3. Docker / nginx (operación, no código nuevo)

Unity en Beta usa **`https://HOST:8443`** (Fase 9). Node sigue en HTTP interno `:3000`.

| Comando | Efecto |
|---------|--------|
| `docker compose up -d` | Arranca api, postgres, nginx. Correcto para jugar. |
| `docker compose up -d --build` | Rebuild de **todos** los servicios, incluido nginx. |
| `docker compose up -d --build api` | Rebuild **solo** API. Nginx puede quedar `Exited`. El cliente deja de hacer login (“no se puede conectar”) aunque la API en 3000 esté viva. |

Tras cambiar `auth.middleware.ts` en la VM: rebuild de `api` **y** comprobar `docker compose ps` → `capsulearena-nginx` **Up**. Si no, `docker compose up -d`.

---

## 4. NAT y alcance de esta fase

| Tráfico | Puerto en el router | Destino |
|---------|---------------------|---------|
| API + WSS | TCP **8443** → VM | nginx → api |
| Partida Netcode | **Ninguno** (Relay) | Servidores de Unity, no la VM |

CGNAT en el ISP: el 8443 público no llega. Relay no lo soluciona. Dedicated server y Let’s Encrypt siguen fuera de alcance (`TFG CIERRE_Y_FUTURAS_MEJORAS.md`).

---

## Archivos servidor

| Archivo | Cambio Fase 13 |
|---------|----------------|
| `src/schemas/room.schemas.ts` | `address` string 3–64 (no IPv4); `port` 1–65535 (documentar placeholder 7777) |
| `src/middleware/auth.middleware.ts` | Preferir token 64 hex en `X-Session-Token` |
| `src/services/room.service.ts` | Sin cambio de lógica; persiste address/port opacos |
| `prisma/schema.prisma` (`Room`) | Sin migración |

---

## Criterio de cierre (backend)

1. `POST /rooms` con `address: "relay:XXXXXX"` y `port: 7777` → 201 y la sala aparece en `GET /rooms`.
2. Tras Allocate de Relay en Unity, el mismo token CapsuleArena sigue autorizando `POST /rooms` (no 401).
3. Join/leave/heartbeat/report siguen igual.
4. Nginx en 8443 Up después de cualquier rebuild.

---

## Lectura cruzada

Flujo Unity, fallback LAN, dashboard UGS e incidencias de cliente: `DOCUMENTACION PARTE UNITY/PostconexionBackend/TFG FASE 13_Relay_Internet.md`.
