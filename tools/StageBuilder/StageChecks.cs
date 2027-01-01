using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>Comprobaciones de un tramo antes de escribirlo: lo que en el juego costaría ver o lo rompería.</summary>
    internal static class StageChecks
    {
        private const float MaxWaypointGap = 15f, MinBranchGap = 60f;

        public static List<string> Find(Stage stage)
        {
            var problems = new List<string>();
            var meshes = stage.Terrains.Select((t, i) => ("terreno " + (i + 1), t.Mesh)).Prepend(("carretera", stage.Road));
            foreach (var (name, mesh) in meshes)
            {
                int down = Enumerable.Range(0, mesh.Triangles.Count / 3).Count(t => !(mesh.FaceNormal(t * 3).Y > 0f));
                if (down > 0) problems.Add($"{name}: {down} caras no miran hacia arriba");
                if (mesh.Vertices.Any(v => !float.IsFinite(v.X + v.Y + v.Z))) problems.Add($"{name}: vértices sin posición válida");
                if (mesh.Vertices.Any(v => v.Y <= 0f)) problems.Add($"{name}: baja de la altura 0, donde el juego supone que hay agua");
            }

            Vector3[] waypoints = stage.Waypoints().ToArray();
            float gap = waypoints.Zip(waypoints.Skip(1), Vector3.Distance).Max();
            if (gap > MaxWaypointGap) problems.Add($"puntos de paso a {gap:F1} m: el juego recolocaría el coche entre ellos");

            // Dos partes de la carretera demasiado juntas: se pisarían sus taludes.
            var points = stage.Line.Points;
            int apart = (int)(MinBranchGap * MathF.PI / Centerline.Step);
            for (int i = 0; i < points.Count; i += 5)
                for (int j = i + apart; j < points.Count; j += 5)
                    if (Vector3.Distance(points[i], points[j]) < MinBranchGap)
                    {
                        problems.Add($"la carretera se acerca a sí misma en los metros {i * Centerline.Step:F0} y {j * Centerline.Step:F0}");
                        return problems;
                    }
            return problems;
        }
    }
}
