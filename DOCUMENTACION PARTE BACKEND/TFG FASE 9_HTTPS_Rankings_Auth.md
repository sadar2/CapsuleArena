# TFG FASE 9 — HTTPS, UI de rankings y auth avanzada

**Estado:** planificado.  
**Precondiciones:** Fase 8 completa (cuentas, WS sesión, salas, report, API rankings).

**Entorno:**
- **Servidor API + Postgres** → Linux Mint (VM) / despliegue
- **Unity** → Windows 11

---

## Objetivos

1. Servir la API y el WebSocket por **HTTPS / WSS** (dejar de usar HTTP plano fuera de desarrollo local).
2. Pantalla de **rankings** en Unity (internacional + regional/continente) usando la API ya existente de Fase 8.
3. **Recuperar contraseña** (flujo email o mecanismo acordado).
4. (Opcional / si hay tiempo) polish menor de auth/sesión y configuración de `BackendConfig` para prod vs dev.

---

## Decisiones (iniciales)

| # | Decisión |
|---|----------|
| 1 | En **dev** se puede mantener HTTP; en **build/prod** solo HTTPS. |
| 2 | Rankings: UI de menú; el cliente HTTP (`GET /rankings/international`, `/rankings/regional`) ya está en Unity. |
| 3 | Certificados: Let's Encrypt o certificado de desarrollo documentado; Unity debe confiar en el endpoint (sin hacks inseguros en prod). |
| 4 | WebSocket de sesión pasa a `wss://` alineado con la base HTTPS. |

---

## Subfases propuestas

| Subfase | Entrega |
|---------|---------|
| **9.1** | HTTPS en servidor (reverse proxy nginx/Caddy o TLS en Node) + `BackendConfig` / URLs Unity `https` + `wss`. |
| **9.2** | UI rankings (internacional / regional por continente) en MainMenu. |
| **9.3** | Recuperar contraseña (API + pantallas login). |
| **9.4** | (Opcional) Hardening: cookies/headers, rotación token, docs de despliegue. |

---

## Fuera de alcance (posterior)

- Relay / dedicated server de gameplay
- Anti-cheat
- Audio/FX y polish de gameplay

---

## Relación con Fase 8

- **Hecho en 8:** report post-partida, `PanelReportEndGame`, endpoints de rankings.
- **Aplazado a 9:** UI de rankings + migración HTTP → HTTPS.
