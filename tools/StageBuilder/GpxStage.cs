using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

namespace StageBuilder
{
    /// <summary>Tramo a partir de un GPX y de las opciones de la orden.</summary>
    internal static class GpxStage
    {
        public const string Help =
@"Opciones de gpx (todas opcionales):
  --name <nombre>        por defecto, el del GPX
  --surface <firme>      gravel (por defecto), dirt, snow, tarmac_dry o tarmac_wet
  --description <texto>, --author <nombre>
  --width <metros>       ancho de la carretera (por defecto, 11.5)
  --from <km>, --to <km> usa solo ese trozo del GPX
  --height <factor>      multiplica las alturas (1 = las reales)
  --flat                 no usa alturas: carretera llana";

        private static readonly string[] Surfaces = { "gravel", "dirt", "snow", "tarmac_dry", "tarmac_wet" };
        private static readonly string[] SheetKeys = { "name", "description", "author", "surface" };
        private static readonly string[] Keys = SheetKeys.Concat(new[] { "width", "from", "to", "height" }).ToArray();

        public static Stage Create(string file, string folder, string[] args, List<string> notes)
        {
            Dictionary<string, string> options = Parse(args);
            bool flat = options.ContainsKey("flat");
            JsonObject sheet = StageFolder.ReadSheet(folder);
            string Value(string key, string fallback) => options.TryGetValue(key, out string value) ? value : (string)sheet?[key] ?? fallback;

            Gpx gpx = Gpx.Read(file);
            if (!gpx.HasHeights && !flat)
                throw new RouteException("el GPX no trae alturas. Añádelas con un editor como gpx.studio, o usa --flat para una carretera llana");
            string surface = Value("surface", "gravel");
            if (!Surfaces.Contains(surface)) throw new RouteException($"el firme «{surface}» no existe; usa {string.Join(", ", Surfaces)}");

            float half = Number(options, "width", 11.5f, 6f, 16f) / 2f;
            Centerline line = RouteShaper.Shape(gpx, Number(options, "from", 0f, 0f, 10000f), Number(options, "to", 10000f, 0f, 10000f),
                flat ? 0f : Number(options, "height", 1f, 0f, 5f), notes);
            if (line.Length < 500f) throw new RouteException($"el recorrido mide {line.Length:F0} m; hacen falta al menos 500");

            var stage = new Stage
            {
                Name = Value("name", string.IsNullOrEmpty(gpx.Name) ? Path.GetFileNameWithoutExtension(file) : gpx.Name),
                Description = Value("description", ""), Author = Value("author", ""), Surface = surface, Line = line,
                Road = new MeshData().Strip(line, (-half, 0f, false), (0f, 0.05f, false), (half, 0f, false)),
                Relief = new Relief(line, half), BranchGap = 2f * half + 8f
            };
            // Los arcenes se hunden bajo el terreno, y tapan el hueco cuando dos ramas quedan a distinta altura.
            var shoulders = new MeshData()
                .Strip(line, (-half - 4f, -4f, false), (-half - 2.5f, -0.6f, false), (-half + 0.2f, -0.05f, false))
                .Strip(line, (half - 0.2f, -0.05f, false), (half + 2.5f, -0.6f, false), (half + 4f, -4f, false));
            stage.Terrains.Add((shoulders, new Vector3(0.42f, 0.52f, 0.25f)));
            stage.Terrains.Add((stage.Relief.ToMesh(), new Vector3(0.50f, 0.58f, 0.30f)));
            return stage;
        }

        private static Dictionary<string, string> Parse(string[] args)
        {
            var options = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i++)
            {
                string key = args[i].StartsWith("--") ? args[i].Substring(2) : "";
                if (key == "flat") options[key] = "";
                else if (!Keys.Contains(key)) throw new RouteException($"no conozco la opción «{args[i]}»");
                else if (++i == args.Length) throw new RouteException($"falta el valor de --{key}");
                else options[key] = args[i];
            }
            return options;
        }

        private static float Number(Dictionary<string, string> options, string key, float fallback, float min, float max)
        {
            if (!options.TryGetValue(key, out string text)) return fallback;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= min && value <= max) return value;
            throw new RouteException($"--{key} tiene que ser un número entre {min} y {max}, con punto decimal");
        }
    }
}
