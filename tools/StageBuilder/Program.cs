using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace StageBuilder
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                switch (args.Length > 0 ? args[0] : null)
                {
                    case "test" when args.Length == 2:
                        return Write(TestStage.Create(), args[1]) ? 0 : 1;
                    case "dune" when args.Length == 2:
                        DuneLocation.WriteSheet(args[1]);
                        return DuneLocation.Stages().All(s => Write(s.Stage, Path.Combine(args[1], s.Folder))) ? 0 : 1;
                    case "gpx" when args.Length >= 3:
                        var notes = new List<string>();
                        Stage stage = GpxStage.Create(args[1], args[2], args.Skip(3).ToArray(), notes);
                        foreach (string note in notes) Console.WriteLine("  " + note);
                        // La ficha puede tener ya sus colores, su imagen…
                        return Write(stage, args[2], keepSheet: true) ? 0 : 1;
                }
            }
            catch (RouteException ex)
            {
                Console.Error.WriteLine("Error: " + ex.Message);
                return 1;
            }
            Console.Error.WriteLine("Uso: dotnet run --project tools/StageBuilder -- gpx <fichero.gpx> <carpeta del tramo> [opciones]");
            Console.Error.WriteLine("     dotnet run --project tools/StageBuilder -- test <carpeta del tramo>");
            Console.Error.WriteLine("     dotnet run --project tools/StageBuilder -- dune <carpeta de la localización>");
            Console.Error.WriteLine(GpxStage.Help);
            return 2;
        }

        private static bool Write(Stage stage, string folder, bool keepSheet = false)
        {
            List<string> problems = StageChecks.Find(stage);
            foreach (string problem in problems) Console.Error.WriteLine($"Error en «{stage.Name}»: {problem}");
            if (problems.Count > 0) return false;

            StageFolder.Write(stage, folder, keepSheet);
            var (meshes, vertices) = StageFolder.Read(folder);
            float climb = stage.Line.Points.Max(p => p.Y) - stage.Line.Points.Min(p => p.Y);
            Console.WriteLine($"«{stage.Name}»: {stage.Kilometers:F1} km, {climb:F0} m de desnivel, {stage.Scenery.Count} piezas de decorado, {meshes} mallas, {vertices} vértices, en {folder}");
            if (stage.Scenery.Count > 0)
                Console.WriteLine("  " + string.Join(", ", stage.Scenery.GroupBy(p => p.Piece.Name.TrimEnd('0', '1', '2')).Select(g => $"{g.Count()} {g.Key}")));
            return true;
        }
    }
}
