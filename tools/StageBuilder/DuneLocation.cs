using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace StageBuilder
{
    /// <summary>
    /// Localización de prueba: el mismo trazado en tres planetas, para comparar sus ambientes. Solo salen
    /// planetas de las películas.
    /// </summary>
    internal static class DuneLocation
    {
        public static IEnumerable<(string Folder, Stage Stage)> Stages()
        {
            Stage arrakis = TestStage.Create("arrakis", "El desierto, entre el polvo.", "dirt",
                new Vector3(0.78f, 0.55f, 0.32f), new Vector3(0.85f, 0.63f, 0.38f));
            arrakis.Ambience = new
            {
                sky = "#E0A060", horizon = "#F2CE94", clouds = "#F0C890", sun = "#FFC880", sunIntensity = 2.0,
                ambient = "#A87850", fog = "#E2B070", fogDensity = 0.004, filter = "#FFEBCF"
            };
            arrakis.AmbienceByWeather = new
            {
                night = new { sky = "#140F28", horizon = "#3A2640", clouds = "#2A2038", sun = "#8C9CD0", sunIntensity = 0.5, ambient = "#2A2438", fog = "#1C1626" }
            };

            Stage caladan = TestStage.Create("caladan", "El planeta del océano, frío y húmedo.", "gravel",
                new Vector3(0.20f, 0.36f, 0.24f), new Vector3(0.24f, 0.42f, 0.28f));
            caladan.Ambience = new
            {
                sky = "#5E7F9C", horizon = "#A9BFCC", clouds = "#8FA3B2", sun = "#B8D0E6", sunIntensity = 0.9,
                ambient = "#56707F", fog = "#93ABBA", fogDensity = 0.006, filter = "#E0F0FF", saturation = 0.85
            };
            caladan.AmbienceByWeather = new
            {
                night = new { sky = "#08121E", horizon = "#18283A", clouds = "#142030", sun = "#90B0E0", sunIntensity = 0.4, ambient = "#1A2836", fog = "#0E1822" }
            };

            Stage giediPrime = TestStage.Create("giedi prime", "Blanco y negro, bajo un sol negro.", "tarmac_dry",
                new Vector3(0.20f, 0.20f, 0.20f), new Vector3(0.45f, 0.45f, 0.45f));
            giediPrime.Ambience = new
            {
                sky = "#9A9A9A", horizon = "#F0F0F0", clouds = "#D8D8D8", sun = "#FFFFFF", sunIntensity = 1.8,
                ambient = "#484848", fog = "#DADADA", fogDensity = 0.002, saturation = 0.0
            };
            giediPrime.AmbienceByWeather = new
            {
                night = new { sky = "#050505", horizon = "#303030", clouds = "#1C1C1C", sunIntensity = 0.5, ambient = "#1E1E1E", fog = "#101010" }
            };
            return new[] { ("arrakis", arrakis), ("caladan", caladan), ("giedi-prime", giediPrime) };
        }

        public static void WriteSheet(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "location.json"), JsonSerializer.Serialize(
                new { name = "Dune", weathers = new[] { "morning", "afternoon", "sunset", "night" } }, StageFolder.Json) + "\n");
        }
    }
}
