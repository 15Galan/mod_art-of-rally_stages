using System;
using System.Collections.Generic;

namespace StageBuilder
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length != 2 || args[0] != "test")
            {
                Console.Error.WriteLine("Uso: dotnet run --project tools/StageBuilder -- test <carpeta del tramo>");
                return 2;
            }
            Stage stage = TestStage.Create();
            List<string> problems = StageChecks.Find(stage);
            foreach (string problem in problems) Console.Error.WriteLine("Error: " + problem);
            if (problems.Count > 0) return 1;

            StageFolder.Write(stage, args[1]);
            var (meshes, vertices) = StageFolder.Read(args[1]);
            Console.WriteLine($"«{stage.Name}»: {stage.Kilometers:F1} km, {meshes} mallas, {vertices} vértices, en {args[1]}");
            return 0;
        }
    }
}
