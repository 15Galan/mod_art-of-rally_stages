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
            switch (args.Length == 2 ? args[0] : null)
            {
                case "test":
                    return Write(TestStage.Create(), args[1]) ? 0 : 1;
                case "dune":
                    DuneLocation.WriteSheet(args[1]);
                    return DuneLocation.Stages().All(s => Write(s.Stage, Path.Combine(args[1], s.Folder))) ? 0 : 1;
                default:
                    Console.Error.WriteLine("Uso: dotnet run --project tools/StageBuilder -- test <carpeta del tramo>");
                    Console.Error.WriteLine("     dotnet run --project tools/StageBuilder -- dune <carpeta de la localización>");
                    return 2;
            }
        }

        private static bool Write(Stage stage, string folder)
        {
            List<string> problems = StageChecks.Find(stage);
            foreach (string problem in problems) Console.Error.WriteLine($"Error en «{stage.Name}»: {problem}");
            if (problems.Count > 0) return false;

            StageFolder.Write(stage, folder);
            var (meshes, vertices) = StageFolder.Read(folder);
            Console.WriteLine($"«{stage.Name}»: {stage.Kilometers:F1} km, {meshes} mallas, {vertices} vértices, en {folder}");
            return true;
        }
    }
}
