using HarmonyLib;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Al cargar un rally guardado, el juego actualiza los datos de sus tramos, pero no los de los propios.
    /// Si un tramo ha cambiado desde entonces, su huella ya no es la guardada y no lo encontraría.
    /// </summary>
    [HarmonyPatch(typeof(Stage), nameof(Stage.ResetStageInfo))]
    internal static class SavedStagePatch
    {
        private static bool Prefix(Stage __instance, Season currentSeason)
        {
            Stage stage = StageLocation.FindStage(__instance);
            if (stage == null) return true;
            __instance.LeaderboardStagePrefixString = stage.LeaderboardStagePrefixString;
            __instance.Distance = stage.Distance;
            __instance.LeaderboardString = LeaderboardStringBuilder.BuildLeaderboardString(__instance.Area, __instance.LeaderboardStagePrefixString,
                __instance.IsForwardStage, __instance.Weather, null, currentSeason.CarClass);
            return false;
        }
    }

    /// <summary>El juego busca el firme por la escena del tramo. Todos los propios comparten la misma.</summary>
    [HarmonyPatch(typeof(Location), nameof(Location.ResetRoadSurface))]
    internal static class SavedSurfacePatch
    {
        private static bool Prefix(Location __instance)
        {
            Stage stage = StageLocation.FindStage(__instance);
            if (stage == null) return true;
            __instance.RoadSurfacePrimary = stage.RoadSurfacePrimary;
            __instance.RoadSurfaceSecondary = stage.RoadSurfaceSecondary;
            return false;
        }
    }
}
