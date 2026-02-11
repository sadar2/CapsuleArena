\## FASE1 - Movimiento de Jugador

\- Movimiento relativo a cámara

\- Sprint

\- Salto (doble salto estable)

\- Dash lateral (doble tap)

\- Cambios de cámara (First/Shoulder/Third) con transición suave

\- Input System configurado (teclado + gamepad)

\## FASE 2 - Golpeo de la Pelota

\- Fisica de la pelota

\- Implatanción de Triggers para realizar los golpes

 	- Golpe Light 360º

 	- Golpe Strong Frontal

\- Implantación de un PlayerCombatLegacy y PlayerCombatAvanzadado

\- Golpe Light

\- Golpe Strong

\## FASE 3 - Creación del sistema de Juego de la Arena

\- Creación de las porterías de la Arena TeamA y TeamB

\- Creación del Sistema de goles de ambos equipos

\- Creación de los puntos de Respawn de la pelota por cada gol

\- Creación de selector de escenario 1vs1 y 2vs2 con cambios de tamaño

\## FASE 4 - Gestión del Estado del Partido

\- Implementación del GameStateManager como autoridad del flujo del partido

\- Definición de estados del juego (Playing, GoalPause, Kickoff)

\- Bloqueo y reactivación del gameplay según estado del partido

\- Integración del sistema de goles con el flujo del partido

\- Respawn sincronizado de jugadores y pelota tras cada gol

\- Preparación del sistema para modos locales y multijugador

\## FASE 5 - 1v1 local

\- Implementado 1v1 local real con dos jugadores simultáneos

\- Input separado por jugador (teclado / gamepad)

\- Split-screen horizontal

\- Respawn completo de jugadores y pelota tras gol

\- Sistema de estados de partido estable

\## FASE 6 – Sistema UI Modular y Configuración de Partida



\### Añadido

\- Sistema completo de Menú Principal modular.

\- PanelGameCreation con selección de modo Local/Online.

\- PanelInputSelection con sistema Drag \& Drop de dispositivos.

\- MatchConfig como modelo de configuración de partida.

\- MatchConfigStore como persistencia entre escenas.

\- Conexión UI → Gameplay mediante configuración estructurada.

\- Integración dinámica con PlayerInputBinder.

\- Slider de duración (2–15 minutos, enteros).



\### Modificado

\- LocalMatchBootstrap para soportar binding dinámico de dispositivos.

\- PlayerInputBinder adaptado para configuración desde MatchConfig.

\- HitboxLegacy ajustado para compatibilidad con sistema actual.

\- Reorganización jerárquica del Canvas para separación visual/lógica.



\### Eliminado / Refactorizado

\- Dependencias directas UI → Gameplay.

\- Asignaciones fijas de input en prefabs.

\- Dependencias rígidas de PlayerCombat en hitboxes.



\### Arquitectura

\- Separación clara UI / Configuración / Gameplay.

\- Sistema escalable preparado para Online.

