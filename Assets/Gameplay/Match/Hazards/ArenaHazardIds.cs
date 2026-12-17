namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Identifica los peligros ambientales exclusivos asociados a cada temática de estadio.
    /// Nunca puede haber más de un peligro único activo simultáneamente en el encuentro.
    /// </summary>
    public enum UniqueScenarioHazard : byte
    {
        /// <summary>Sin peligro único de escenario activo.</summary>
        None = 0,
        /// <summary>Castillo Chino: Terremoto y grietas sísmicas que provocan tropiezos y derribos en jugadores.</summary>
        Rocks = 1,
        /// <summary>Templo Japonés: Pista helada que reduce drásticamente la fricción y aumenta la inercia.</summary>
        Ice = 2,
        /// <summary>Ruinas: Inundación acuática que ralentiza el movimiento y reduce la altura de salto.</summary>
        Flood = 3
    }

    /// <summary>
    /// PROPÓSITO:
    /// Modificadores ambientales globales acumulables (pueden combinarse mediante operaciones de bits).
    /// Alteran la física de los avatares, la gravedad, la resistencia o los controles.
    /// </summary>
    [System.Flags]
    public enum ActivatableHazard : int
    {
        /// <summary>Sin modificador activable activo.</summary>
        None = 0,
        /// <summary>Ráfagas de viento lateral que empujan a la pelota y producen deriva en los jugadores.</summary>
        Wind = 1 << 0,
        /// <summary>Gravedad reducida que amplifica los saltos y ralentiza la caída de los cuerpos.</summary>
        LowGravity = 1 << 1,
        /// <summary>Fatiga extrema: impide esprintar e inhabilita el salto a los contendientes.</summary>
        Fatigue = 1 << 2,
        /// <summary>Bebida energética: velocidad de desplazamiento multiplicada y esprint permanente aumentado.</summary>
        EnergyDrink = 1 << 3,
        /// <summary>Náusea / confusión: invierte los ejes de control del joystick y teclado.</summary>
        Nausea = 1 << 4
    }

    /// <summary>
    /// PROPÓSITO:
    /// Modificadores mágicos o físicos aplicados directamente a la pelota de juego.
    /// </summary>
    public enum BallHazard : byte
    {
        /// <summary>Pelota estándar con física convencional.</summary>
        None = 0,
        /// <summary>Balón de hierro: acumula velocidad cinética con cada golpe y noquea a quien la reciba.</summary>
        Iron = 1,
        /// <summary>Balón de fuego: genera estela de humo y ciega temporalmente la pantalla de los receptores.</summary>
        Fire = 2,
        /// <summary>Balón explosivo: detona en impacto tras ser disparada con golpe fuerte o al contacto.</summary>
        Explosive = 3
    }
}