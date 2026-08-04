# TFG FASE 7.5 â€” Abandonar partida / desconexiÃ³n / limpieza de salas

**Estado:** implementado (cÃ³digo).
**Precondiciones:** Fase 7.3 online 1v1 + PreMatch + sync jugadores/pelota/cÃ¡maras.

---

## Objetivos

1. Permitir **salir de la partida** (y del PreMatch) hacia el menÃº principal.
2. Si se pierde el **host**: todos vuelven al menÃº con mensaje **"Host perdido"**.
3. Si un **guest** abandona: el resto ve **"\<nombre\> abandonÃ³ la partida"** y en **1v1 la partida se cancela**.
4. La **sala del directorio mock** debe eliminarse al cerrar limpio; si el host muere sin avisar, limpiar por **heartbeat + stale**.

---

## Decisiones acordadas

| # | DecisiÃ³n |
|---|----------|
| 1 | En **1v1**, si **cualquier** jugador sale â†’ **fin de partida** + borrar sala. |
| 2a | Host cae / se va â†’ mensaje UI: **"Host perdido"**. |
| 2b | Guest sale â†’ mensaje UI: **"\<displayName\> abandonÃ³ la partida"**. |
| 3 | Heartbeat host cada **10 s**; salas stale tras **60 s** sin heartbeat. Cleanup al Refresh, al CreateRoom y al arrancar/leer el directorio. |
| 4 | TambiÃ©n se puede **salir desde PreMatch** (misma lÃ³gica de sala + disconnect). |

---

## ImplementaciÃ³n

### Scripts nuevos
- `OnlineLeaveFeedback.cs` â€” mensaje pendiente al volver al menÃº.
- `OnlineLeaveBannerPresenter.cs` â€” banner en MainMenu (o fallback runtime).

### Scripts tocados
- `IRoomDirectory` / `SharedFileRoomDirectory` / `MockRoomDirectory` â€” `TouchRoom`, stale **60 s**.
- `OnlineLobbyService2` â€” `RequestLeave`, heartbeat, disconnect, mensajes `CA_SESS_*`, `DeleteRoom` en host.
- `ExitToMenuHandler` â€” si hay sesiÃ³n Netcode â†’ `RequestLeave`.
- `OnlinePreMatchPanelController` â€” Leave â†’ `RequestLeave`.

### Mensajes CustomMessaging
- `CA_SESS_GUEST_ABANDON` â€” guest â†’ host (displayName).
- `CA_SESS_HOST_CLOSING` â€” host â†’ guests antes de apagar.

---

## Checklist

- [x] Heartbeat 10 s + stale 60 s en `SharedFileRoomDirectory`
- [x] `RequestLeave` en `OnlineLobbyService2` (host vs client)
- [x] Host: `DeleteRoom` + shutdown + menÃº
- [x] Guest: notificar abandono con `displayName` + shutdown + menÃº
- [x] 1v1: cualquier salida/desconexiÃ³n â†’ cancelar partida + borrar sala
- [x] Clientes: al perder host â†’ UI **"Host perdido"** â†’ menÃº
- [x] Host: al perder guest â†’ UI abandono / rival desconectado â†’ fin 1v1
- [x] BotÃ³n Salir en PreMatch + en partida (pause â†’ ExitToMenu)
- [ ] Probar: salir limpio host, salir limpio guest, matar exe host, Refresh lista sin fantasmas

---

## CÃ³mo probar

1. Host + guest en PreMatch â†’ Leave en host â†’ guest ve **"Host perdido"**; sala desaparece del JSON.
2. Guest Leave â†’ host ve **"\<nombre\> abandonÃ³â€¦"** â†’ ambos al menÃº; sala borrada.
3. En partida, pause â†’ Exit: mismo flujo.
4. Matar exe del host â†’ guest **"Host perdido"**; sala muere a los ~60 s o al Refresh.
5. Banner aparece al cargar MainMenu (auto-hide ~6 s).
