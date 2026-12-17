/// <summary>
/// PROPÓSITO:
/// Enumeración que categoriza los tipos de dispositivos de control soportados en la
/// asignación local de jugadores (Pantalla de selección de inputs).
/// </summary>
public enum InputDeviceType
{
    /// <summary>Ningún dispositivo asignado al slot.</summary>
    None,
    /// <summary>Teclado y ratón de PC.</summary>
    Keyboard,
    /// <summary>Mando físico / Gamepad (Xbox, PlayStation, genérico).</summary>
    Gamepad
}