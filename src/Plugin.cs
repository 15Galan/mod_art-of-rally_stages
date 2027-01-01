using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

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

        /// <summary>Fuera de la carpeta del mod, para que reinstalarlo no borre los tramos del jugador.</summary>
        private static string StagesFolder => Path.Combine(Paths.BepInExRootPath, "stages");

        private void Awake()
        {
            Log = Logger;
            var harmony = new Harmony(Guid);
            try
            {
                // Primero los parches: sin ellos, los tramos romperían los menús.
                harmony.PatchAll(typeof(Plugin).Assembly);
                var stages = StageLoader.ReadAll(StagesFolder);
                StageLoader.Register(stages);
                Logger.LogInfo($"Stages {Version} loaded: {stages.Count} stage(s).");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Logger.LogError($"Stages {Version} disabled; the game is unchanged. {ex}");
            }
        }
    }
}
