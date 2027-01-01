using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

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

        private const int MainMenuScene = 3;

        internal static ManualLogSource Log;

        private static List<StageLocation> locations;

        /// <summary>Fuera de la carpeta del mod, para que reinstalarlo no borre los tramos del jugador.</summary>
        private static string StagesFolder => Path.Combine(Paths.BepInExRootPath, "stages");

        private void Awake()
        {
            Log = Logger;
            try
            {
                locations = StageLoader.ReadAll(StagesFolder);
            }
            catch (Exception ex)
            {
                Logger.LogError($"Stages {Version} disabled: cannot read {StagesFolder}. {ex}");
                return;
            }
            // El juego lee esta lista al crear sus países, antes de llegar al menú.
            CustomWorldSerializer._availableMods = locations.SelectMany(l => l.Stages).ToArray();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Logger.LogInfo($"Stages {Version} loaded: {locations.Count} location(s), {locations.Sum(l => l.Stages.Count)} stage(s).");
        }

        /// <summary>Los parches esperan al menú: tocar antes AreaManager le haría leer los idiomas sin cargar.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.buildIndex != MainMenuScene) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            var harmony = new Harmony(Guid);
            try
            {
                harmony.PatchAll(typeof(Plugin).Assembly);
                StageLocation.Activate(locations);
                Log.LogInfo("Locations added to the menus.");
            }
            catch (Exception ex)
            {
                // Mejor sin tramos propios que con los menús a medias.
                harmony.UnpatchSelf();
                CustomWorldSerializer._availableMods = new SerializationHelper.ModMetadata[0];
                AreaManager.InitCustomArea();
                Log.LogError($"Stages {Version} disabled; the game is unchanged. {ex}");
            }
        }
    }
}
