namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Identifica los peligros ambientales exclusivos asociados a cada temÃ¡tica de estadio.
    /// Nunca puede haber mÃ¡s de un peligro Ãºnico activo simultÃ¡neamente en el encuentro.
    /// </summary>
    public enum UniqueScenarioHazard : byte
    {
        /// <summary>Sin peligro Ãºnico de escenario activo.</summary>
        None = 0,
        /// <summary>Castillo Chino: Terremoto y grietas sÃ­smicas que provocan tropiezos y derribos en jugadores.</summary>
        Rocks = 1,
        /// <summary>Templo JaponÃ©s: Pista helada que reduce drÃ¡sticamente la fricciÃ³n y aumenta la inercia.</summary>
        Ice = 2,
        /// <summary>Ruinas: InundaciÃ³n acuÃ¡tica que ralentiza el movimiento y reduce la altura de salto.</summary>
        Flood = 3
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// Modificadores ambientales globales acumulables (pueden combinarse mediante operaciones de bits).
    /// Alteran la fÃ­sica de los avatares, la gravedad, la resistencia o los controles.
    /// </summary>
    [System.Flags]
    public enum ActivatableHazard : int
    {
        /// <summary>Sin modificador activable activo.</summary>
        None = 0,
        /// <summary>RÃ¡fagas de viento lateral que empujan a la pelota y producen deriva en los jugadores.</summary>
        Wind = 1 << 0,
        /// <summary>Gravedad reducida que amplifica los saltos y ralentiza la caÃ­da de los cuerpos.</summary>
        LowGravity = 1 << 1,
        /// <summary>Fatiga extrema: impide esprintar e inhabilita el salto a los contendientes.</summary>
        Fatigue = 1 << 2,
        /// <summary>Bebida energÃ©tica: velocidad de desplazamiento multiplicada y esprint permanente aumentado.</summary>
        EnergyDrink = 1 << 3,
        /// <summary>NÃ¡usea / confusiÃ³n: invierte los ejes de control del joystick y teclado.</summary>
        Nausea = 1 << 4
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// Modificadores mÃ¡gicos o fÃ­sicos aplicados directamente a la pelota de juego.
    /// </summary>
    public enum BallHazard : byte
    {
        /// <summary>Pelota estÃ¡ndar con fÃ­sica convencional.</summary>
        None = 0,
        /// <summary>BalÃ³n de hierro: acumula velocidad cinÃ©tica con cada golpe y noquea a quien la reciba.</summary>
        Iron = 1,
        /// <summary>BalÃ³n de fuego: genera estela de humo y ciega temporalmente la pantalla de los receptores.</summary>
        Fire = 2,
        /// <summary>BalÃ³n explosivo: detona en impacto tras ser disparada con golpe fuerte o al contacto.</summary>
        Explosive = 3
    }
}