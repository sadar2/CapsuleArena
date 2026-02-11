public static class MatchConfigStore
{
    public static bool HasConfig { get; private set; }
    public static MatchConfig Current { get; private set; }

    public static void Set(MatchConfig cfg)
    {
        Current = cfg;
        HasConfig = true;
    }

    public static void Clear()
    {
        Current = null;
        HasConfig = false;
    }
}
