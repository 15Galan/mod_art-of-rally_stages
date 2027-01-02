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
  --grass, --earth, --rock <color>
                         colores del terreno, de llano a escarpado, como #7F944D";

        private static readonly string[] Surfaces = { "gravel", "dirt", "snow", "tarmac_dry", "tarmac_wet" };
        private static readonly string[] SheetKeys = { "name", "description", "author", "surface" };
        private static readonly string[] Keys = SheetKeys.Concat(new[] { "width", "from", "to", "height", "relief", "grass", "earth", "rock" }).ToArray();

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
                Relief = relief, BranchGap = 2f * half + 8f,
                Ground = new GroundTexture(Color(options, "grass", snow ? "#E4EBF2" : "#7F944D"), Color(options, "earth", snow ? "#C9D3DE" : "#A08A5C"), Color(options, "rock", snow ? "#8C929C" : "#8F877A"))
            };
            // La hierba asoma un poco sobre el borde de la calzada y acaba justo en el terreno, con sus mismos
            // colores, para que no se note la unión. Por debajo sigue una falda que tapa los huecos; va
            // aparte porque, en la misma banda, cambiaría la luz del borde.
            MeshData shoulders = new MeshData(), skirts = new MeshData();
            // Miden 3,7 m, o menos si se plegarían por dentro de las curvas más cerradas.
            float outer = MathF.Min(half + 3.7f, RouteShaper.MinRadius - 1.7f);
            foreach (float side in new[] { -1f, 1f })
            {
                (float, float, bool)[] Across(params (float, float, bool)[] profile) => side > 0f ? profile : profile.Reverse().ToArray();
                int first = shoulders.Vertices.Count;
                shoulders.Strip(line, Across((side * (half - 0.2f), -0.05f, false), (side * (half + 0.8f), 0.08f, false), (side * outer, 0f, false)));
                for (int i = first + (side > 0f ? 2 : 0); i < shoulders.Vertices.Count; i += 3)
                {
                    Vector3 v = shoulders.Vertices[i];
                    shoulders.Vertices[i] = new Vector3(v.X, relief.HeightAt(v.X, v.Z) + 0.03f, v.Z);
                }
                skirts.Strip(line, Across((side * outer, -0.45f, false), (side * (outer + 1f), -4f, false)));
            }
            Paint(shoulders, 3, new[] { outer, half + 0.8f, half - 0.2f });
            Paint(skirts, 2, new[] { outer + 1f, outer });
            stage.Terrains.Add((shoulders, null));
            stage.Terrains.Add((skirts, null));
            stage.Terrains.Add((stage.Relief.ToMesh(), null));
            return stage;

            // Cada fila de la banda izquierda va de fuera adentro; la de la derecha, al revés.
            void Paint(MeshData mesh, int columns, float[] distances)
            {
                // También la luz del terreno: la hierba de la banda tiene otra inclinación, y se notaría.
                Vector3[] normals = mesh.Light = mesh.Vertices.Select(v => relief.NormalAt(v.X, v.Z)).ToArray();
                for (int i = 0; i < normals.Length; i++)
                {
                    int column = i % columns;
                    float distance = distances[i < normals.Length / 2 ? column : columns - 1 - column];
                    mesh.Uvs[i] = relief.TextureAt(mesh.Vertices[i], normals[i], distance);
                }
            }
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
