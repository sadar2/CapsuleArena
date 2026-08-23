# TFG FASE 9 — HTTPS, rankings y recuperar contraseña

**Estado:** completa (agosto 2026).  
**9.4 (hardening extra) queda fuera de alcance** — para un TFG de videojuegos con backend, TLS + bcrypt + sesión única de Fase 8 es suficiente.  
**Correo real (Hotmail/SMTP):** aplazado. El reset usa código mock `1983` hasta integrar SMTP.

**Precondiciones:** Fase 8 completa (cuentas, WS sesión, salas, report, API rankings).

**Entorno:**
- **Servidor API + Postgres** → Linux Mint (VM) / Docker
- **Unity** → Windows 11

**Repositorios:**
- Cliente: `sadar2/CapsuleArena` rama `release/fase9`
- Servidor: `sadar2/CapsuleArena-Server` rama `release/fase9-https`

---

## Objetivos

1. Servir API y WebSocket por **HTTPS / WSS** (además de HTTP de desarrollo). ✅
2. Pantalla de **rankings** en Unity (internacional + regional). ✅
3. **Recuperar contraseña** (panel de login + API; código mock mientras no hay SMTP). ✅

---

## Decisiones

| # | Decisión |
|---|----------|
| 1 | Node sigue en **HTTP :3000** dentro de Docker. **Nginx** termina TLS. |
| 2 | En el host de la VM, **8443→443** del contenedor Nginx (Apache ya usa 80/443). |
| 3 | Certificado **autofirmado** generado en Docker (Alpine + OpenSSL). SAN = IP LAN de la VM (`CERT_IP`). |
| 4 | Unity: `BackendConfig.useTls` elige `http:3000` o `https:8443` / `wss`. |
| 5 | Rankings: UI de menú sobre `GET /rankings/international` y `GET /rankings/regional`. |
| 6 | Reset de contraseña: código fijo **`1983`**. Más adelante: código de un solo uso por email. |
| 7 | **9.4 no se implementa** (headers extra, rotación de token, Let’s Encrypt). |

---

## Subfases

| Subfase | Entrega | Estado |
|---------|---------|--------|
| **9.1** | Nginx TLS + certs en Docker + `BackendConfig` HTTP/HTTPS. | ✅ |
| **9.2** | UI rankings en MainMenu. | ✅ |
| **9.3** | Recuperar contraseña (API + `PanelPasswordRecovery`). | ✅ |
| **9.4** | Hardening opcional. | ❌ fuera de alcance |

---

## 9.1 HTTPS (servidor)

### Arquitectura

```
Unity (UseTls=true)
    https://VM:8443  /  wss://VM:8443/ws
            ↓
    host 8443 → nginx:443  (TLS)
            ↓
    api:3000  (HTTP interno, REST + WebSocket upgrade)
            ↓
    postgres:5432
```

Con `UseTls=false` (Editor/dev): Unity habla directo `http://VM:3000` / `ws://VM:3000/ws`.

### Compose

Servicios nuevos respecto a Fase 8:

- **`certs`**: Alpine + OpenSSL. Si no existen `nginx/certs/server.crt` y `server.key`, genera un certificado autofirmado con SAN `IP:CERT_IP`.
- **`nginx`**: reverse proxy TLS. REST + upgrade WebSocket.

Variables `.env` (no se commitea `.env`):

- `CERT_IP` — IP LAN de la VM (por defecto `192.168.1.73`)
- `HTTPS_HOST_PORT` — puerto host (por defecto `8443`)

### Confiar el certificado en Windows

Importar `nginx/certs/server.crt` al almacén de autoridades raíz:

```text
certutil -addstore -f "Root" nginx\certs\server.crt
```

Sin esto, `curl` y Unity rechazan el HTTPS autofirmado.

### Despliegue en la VM

```bash
docker compose up -d --build
```

Health: `https://<IP>:8443/health` (tras confiar el cert) o `http://<IP>:3000/health`.

---

## 9.3 Recuperar contraseña (servidor)

No hay SMTP. El código de recuperación es constante:

```text
MOCK_PASSWORD_RESET_CODE = "1983"
```

| Método | Ruta | Auth | Uso |
|--------|------|------|-----|
| POST | `/auth/forgot-password` | no | Body `{ "email" }`. Siempre 200 si el email es válido. No revela si la cuenta existe. |
| POST | `/auth/reset-password` | no | Body `{ "email", "code", "newPassword" }`. Si `code === "1983"` y el usuario existe: bcrypt del nuevo password, revoca sesiones activas. |

Errores:

- `VALIDATION_ERROR` (400) — email/password inválidos (mín. 8 caracteres).
- `INVALID_RESET_CODE` (400) — código distinto de `1983` **o** email inexistente (mismo código a propósito).

Archivos tocados:

```
src/schemas/auth.schemas.ts
src/services/auth.service.ts
src/controllers/auth.controller.ts
src/routes/auth.routes.ts
```

No hay migración Prisma: se reutiliza `users.password_hash` y `sessions`.

### Copiar a la VM (solo estos cuatro)

Tras un cambio de 9.3, basta copiar esos `.ts` y `docker compose up -d --build`. No hace falta tocar `.env`, `compose.yaml` ni certificados.

### Evolución (fuera de esta fase)

Sustituir `1983` por un código aleatorio de un solo uso, guardado con caducidad, enviado por SMTP (Hotmail). Las rutas y el panel Unity se mantienen. **No entra en Fase 10 ni 11**; se deja para el final del TFG.

---

## Relación con Fase 8

- **Hecho en 8:** report post-partida, API rankings, login HTTP.
- **Hecho en 9:** TLS, UI rankings, recuperar contraseña (mock).
- **Siguiente (Unity):** Fase 10 escenarios/PreMatch, Fase 11 gameplay. SMTP al final.
