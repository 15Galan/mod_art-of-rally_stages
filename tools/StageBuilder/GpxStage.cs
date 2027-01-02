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
  --flat                 no usa alturas: carretera llana
  --relief <factor>      lo abrupto que es el terreno (1, lo normal; 0, sin lomas; hasta 3)
  --trees <factor>       cantidad de árboles (1, lo normal; 0, ninguno; hasta 2)
  --bushes <factor>, --rocks <factor>
                         lo mismo, con el matorral y con las rocas
  --species <lista>      qué árboles, separados por comas: pine, oak, olive, cypress
  --no-houses, --no-rails, --no-signs
                         sin casas, sin quitamiedos o sin señales de curva
  --grass, --earth, --rock <color>
                         colores del terreno, de llano a escarpado, como #7F944D";

        private static readonly string[] Surfaces = { "gravel", "dirt", "snow", "tarmac_dry", "tarmac_wet" };
        private static readonly string[] Flags = { "flat", "no-houses", "no-rails", "no-signs" };
        private static readonly string[] SheetKeys = { "name", "description", "author", "surface" };
        private static readonly string[] Keys = SheetKeys.Concat(new[] { "width", "from", "to", "height", "relief", "trees", "bushes", "rocks", "species", "grass", "earth", "rock" }).ToArray();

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
            string name = Value("name", string.IsNullOrEmpty(gpx.Name) ? Path.GetFileNameWithoutExtension(file) : gpx.Name);

            var relief = new Relief(line, half, Number(options, "relief", 1f, 0f, 3f), name);
            line.Heights(s => line.Points[line.IndexAt(s)].Y + relief.Lift);
            bool snow = surface == "snow";
            var stage = new Stage
            {
                Name = name,
                Description = Value("description", ""), Author = Value("author", ""), Surface = surface, Line = line,
                Road = new MeshData().Strip(line, (-half, 0f, false), (0f, 0.05f, false), (half, 0f, false)),
                RoadHalfWidth = half, Relief = relief, BranchGap = 2f * half + 8f,
                Ground = new GroundTexture(Color(options, "grass", snow ? "#E4EBF2" : "#7F944D"), Color(options, "earth", snow ? "#C9D3DE" : "#A08A5C"), Color(options, "rock", snow ? "#8C929C" : "#8F877A"))
            };
            stage.Terrains.Add((relief.ToVerges(), null));
            stage.Terrains.Add((relief.ToMesh(), null));

            string[] species = options.TryGetValue("species", out string list) ? list.Split(',', StringSplitOptions.TrimEntries) : Nature.Trees;
            string unknown = species.FirstOrDefault(s => !Nature.Trees.Contains(s));
            if (unknown != null) throw new RouteException($"el árbol «{unknown}» no existe; usa {string.Join(", ", Nature.Trees)}");
            stage.Colors = new Swatches();
            var roadside = new Roadside(relief, line, stage.Colors, half, name);
            if (!options.ContainsKey("no-rails")) stage.Scenery.AddRange(roadside.Rails());
            if (!options.ContainsKey("no-signs")) stage.Scenery.AddRange(roadside.Signs());
            if (!options.ContainsKey("no-houses")) stage.Scenery.AddRange(roadside.Houses());
            var density = (Number(options, "trees", 1f, 0f, 2f), Number(options, "bushes", 1f, 0f, 2f), Number(options, "rocks", 1f, 0f, 2f));
            stage.Scenery.AddRange(new Nature(relief, stage.Colors, half, name, species, density, snow).Scatter(stage.Scenery.ToList()));
            return stage;
        }

        private static Dictionary<string, string> Parse(string[] args)
        {
            var options = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i++)
            {
                string key = args[i].StartsWith("--") ? args[i].Substring(2) : "";
                if (Flags.Contains(key)) options[key] = "";
                else if (!Keys.Contains(key)) throw new RouteException($"no conozco la opción «{args[i]}»");
                else if (++i == args.Length) throw new RouteException($"falta el valor de --{key}");
                else options[key] = args[i];
            }
            return options;
        }

        private static Vector3 Color(Dictionary<string, string> options, string key, string fallback)
        {
            string text = (options.TryGetValue(key, out string value) ? value : fallback).TrimStart('#');
            if (text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
                return new Vector3(rgb >> 16, rgb >> 8 & 255, rgb & 255) / 255f;
            throw new RouteException($"--{key} tiene que ser un color como #7F944D");
        }

        private static float Number(Dictionary<string, string> options, string key, float fallback, float min, float max)
        {
            if (!options.TryGetValue(key, out string text)) return fallback;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= min && value <= max) return value;
            throw new RouteException($"--{key} tiene que ser un número entre {min} y {max}, con punto decimal");
        }
    }
}
