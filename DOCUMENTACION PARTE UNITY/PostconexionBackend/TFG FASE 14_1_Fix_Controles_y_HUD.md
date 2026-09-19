# TFG FASE 14.1: Estabilización de Controles Multiplataforma y HUD Táctil

## 1. Descripción del Problema
Tras la implementación de la interfaz táctil para Android (Fase 13.3), se detectó un fallo crítico en el modo de juego Local (Windows / Pantalla Dividida). El síntoma principal era la pérdida total de movimiento del jugador mediante teclado y la incapacidad del segundo jugador (con Gamepad) para rotar la cámara con el joystick derecho. Adicionalmente, el HUD táctil de Android se renderizaba de forma indebida en la versión de escritorio durante los partidos locales.

## 2. Diagnóstico Técnico
El problema provenía del gestor global de controles móviles `MobileTouchControls`, el cual:
1. **Sobrescritura de hardware:** En su ciclo `Update()` (con prioridad `-50`), al detectar que el entorno no debía mostrar controles táctiles (partida local), invocaba de forma repetida los métodos `ClearLook()` y `ClearTouchMove()` de `PlayerInputHandler`.
2. **Inyección de vectores nulos:** Estos métodos no solo limpiaban las variables táctiles internas, sino que forzaban agresivamente `Look = Vector2.zero` y `Move = Vector2.zero`, aplastando en cada frame cualquier input físico real capturado previamente por el `PlayerInputHandler` (que se ejecuta en el orden `-100`).
3. **Persistencia Visual del HUD:** La lógica de ocultación del Canvas fallaba si el prefab `MobileControlsHUD` ya existía de antemano en la escena. Al no buscar el Canvas si la variable era nula y tocaba esconderlo, la interfaz de Android quedaba congelada en la pantalla de Windows.

## 3. Solución Implementada
Se han aplicado parches no destructivos para independizar el sistema táctil del hardware local:

### 3.1. `PlayerInputHandler.cs`
- **Refactorización de `ClearTouchMove()`:** Se eliminó la línea que forzaba `Move = Vector2.zero`. Ahora el método se limita a cancelar el registro del toque virtual (`_hasTouchMove = false`), permitiendo que el teclado tome las riendas en la siguiente evaluación.
- **Refactorización de `ClearLook()`:** Se quitó la orden estricta `Look = Vector2.zero`. Ahora solo cancela `_hasTouchLook = false`, dejando vía libre al gamepad o al ratón para que dicten la rotación de la cámara.

### 3.2. `MobileTouchControls.cs`
- **Búsqueda activa y ocultación:** Se actualizó `Update()` para que, si aún no tiene localizado el `Canvas` (`_canvas == null`), intente buscar "MobileControlsHUD" en la jerarquía. Una vez encontrado, si no es una plataforma/entorno que lo requiera, apaga el GameObject (`SetActive(false)`), eliminando la UI fantasma.

### 3.3. `CameraController.cs`
- Se validaron y afinaron los umbrales de sensibilidad del Gamepad analógico vs Ratón. El multiplicador de input (`deltaScale`) aplica su factor nativo heredado de la Fase 11 (`1.0f` para stick, `0.02f` para desplazamientos en píxeles), estabilizando el giro orbital.

## 4. Resultado Final
Se recupera completamente la estabilidad del modo Split Screen en Windows (Jugador 1: Teclado/Ratón | Jugador 2: Gamepad) con la cámara operando a pleno rendimiento y el entorno visual limpio de interfaces de desarrollo Android, manteniendo intacta la funcionalidad del juego para móviles.
