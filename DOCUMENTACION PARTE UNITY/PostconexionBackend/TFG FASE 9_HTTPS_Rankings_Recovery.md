# TFG FASE 9 — Cliente Unity: HTTPS, rankings y recuperar contraseña

**Estado:** completa (agosto 2026).  
**Escenas:** `Scene_Login`, `Scene_MainMenu`.  
**Backend:** ver `DOCUMENTACION PARTE BACKEND/TFG FASE 9_HTTPS_Rankings_Auth.md`.

---

## 9.1 HTTPS en Unity

`BackendConfig` (`Assets/Resources/BackendConfig.asset`) distingue HTTP y HTTPS:

| Campo | Uso |
|-------|-----|
| `host` | IP/hostname de la VM |
| `httpPort` | 3000 — Node directo |
| `httpsPort` | 8443 — Nginx TLS en el host |
| `useTls` | `false` → `http`/`ws` + httpPort; `true` → `https`/`wss` + httpsPort |

El inspector (`BackendConfigEditor`) muestra las URLs activas y permite ping a `/health`.

El certificado autofirmado debe estar en **Autoridades de certificación raíz de confianza** de Windows (si no, UnityWebRequest falla).

---

## 9.2 Rankings (`Scene_MainMenu`)

### UI (Editor)

- Overlay **`PanelRankings`** (desactivado por defecto), hijo del Canvas.
- Entrada en **`PanelMainMenu`**: **`RankingsButton`**.
- Pestañas: `TabInternationalImage`, `TabRegionalImage` (RawImage).
- Lista: un TMP **`ListArenaText`** (no ScrollView). Cabeceras de columna son labels fijas.
- `StatusText`, `ErrorText`, `ReturnButton`.

### Script

`Assets/UI/Menus/Rankings/RankingsPanelController.cs` vive en `UIController`.

- Clic en `RankingsButton` → `MainMenuController.OpenRankings()` (el EventTrigger no debe apuntar a `ExitGame`).
- Internacional: `GET /rankings/international?limit=10`.
- Regional: `GET /rankings/regional?limit=10` (continente del perfil; no hay selector).
- La fila del jugador actual se resalta en amarillo.
- Return oculta el overlay y reactiva `PanelMainMenu`.

---

## 9.3 Recuperar contraseña (`Scene_Login`)

### UI (Editor)

- Overlay **`PanelPasswordRecovery`** (desactivado), hermano de `LoginPanel` bajo `LoginCanvas`.
- Campos: `EmailInput`, `SendCodeButton`, `CodeInput`, `NewPasswordInput`, `ConfirmPasswordInput`, `ConfirmButton`, `ReturnButton`, `StatusText`, `ErrorText`.
- Las dos claves: Content Type = Password.
- El botón existente **`ForgotPasswordButton`** abre el overlay.

### Script

`PasswordRecoveryPanelController` se añade a `LoginCanvas` (objeto siempre activo). Si Unity pierde el componente al guardar la escena, `EnsureInstance()` lo crea en runtime al pulsar Forgot.

Flujo:

1. Forgot → oculta `LoginPanel`, muestra el overlay.
2. Send code → `POST /auth/forgot-password`. Status: código temporal **1983**.
3. Confirm → `POST /auth/reset-password` con email + código + nueva clave (mín. 8, deben coincidir).
4. Éxito → vuelve al login con mensaje “Contraseña actualizada”.
5. Return → login sin guardar.

No hay envío de email en esta fase.

---

## Cliente HTTP

`AccountApiClient` / `BackendConfig`:

- `ForgotPasswordUrl` → `POST /auth/forgot-password`
- `ResetPasswordUrl` → `POST /auth/reset-password`

Mensaje UI de `INVALID_RESET_CODE`: “Código o email incorrectos.”

---

## Otros

Warnings de compilación menores (RPC Netcode, TMP wrapping, campos Inspector no leídos) se limpiaron al pasar; no cambian el diseño de Fase 9.

---

## Siguiente

- **Fase 10:** escenarios + selector en PreMatch (`TFG FASE 10_Escenarios_PreMatch.md`).
- **Fase 11:** gameplay de arena (`TFG FASE 11_Gameplay.md`).
- **SMTP / Hotmail:** al final del TFG, no en 10 ni 11.
