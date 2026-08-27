namespace Gameplay.Match.Hazards
{
    public enum UniqueScenarioHazard : byte
    {
        None = 0,
        Rocks = 1,
        Ice = 2,
        Flood = 3
    }

    [System.Flags]
    public enum ActivatableHazard : int
    {
        None = 0,
        Wind = 1 << 0,
        LowGravity = 1 << 1,
        Fatigue = 1 << 2,
        EnergyDrink = 1 << 3,
        Nausea = 1 << 4
    }

    public enum BallHazard : byte
    {
        None = 0,
        Iron = 1,
        Fire = 2,
        Explosive = 3
    }
}
