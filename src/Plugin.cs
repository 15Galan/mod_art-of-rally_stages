using BepInEx;
using BepInEx.Logging;

namespace ArtOfRallyStages
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInProcess("artofrally.exe")]
    [BepInProcess("artofrally.x64")]
    [BepInProcess("artofrally")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "es.srgalan.artofrally.stages";
        public const string Name = "Stages";
        /// <summary>Versión del mod: la de &lt;Version&gt; en ArtOfRallyStages.csproj.</summary>
        public const string Version = BuildVersion.Version;

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Logger.LogInfo($"Stages {Version} loaded.");
        }
    }
}
