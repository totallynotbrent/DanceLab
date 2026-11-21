namespace DanceLab.Runtime
{
    /// <summary>
    /// Single owner of the local game-install path: honors DANCE_DATA_ROOT first, then
    /// the conventional Persistent data folder beside the executable.
    /// </summary>
    public static class GameStageLocator
    {
        public static string Resolve()
        {
            var overrideRoot = System.Environment.GetEnvironmentVariable("DANCE_DATA_ROOT");
            if (!string.IsNullOrEmpty(overrideRoot))
            {
                return overrideRoot;
            }
            return System.Environment.GetFolderPath(
                       System.Environment.SpecialFolder.UserProfile) +
                   "/Umamusume/umamusume_Data/Persistent";
        }
    }
}
