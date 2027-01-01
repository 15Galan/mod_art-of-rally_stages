using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace StageBuilder
{
    /// <summary>
    /// Terreno provisional: una rejilla que pasa justo por debajo de la carretera y, al alejarse, tiende a
    /// la altura media de la que tiene alrededor.
    /// </summary>
    internal sealed class Relief
    {
        private const float Cell = 6f, Margin = 300f;
        /// <summary>Cuánto queda por debajo de la calzada, y en cuántos metros llega a la altura media.</summary>
        private const float UnderRoad = 0.3f, Blend = 70f;

        private readonly Vector2 origin;
        private readonly int columns, rows;
        private readonly float[] heights;
        private readonly bool[] used;

        public Relief(Centerline line, float roadHalfWidth)
        {
            List<Vector3> road = line.Points;
            origin = new Vector2(road.Min(p => p.X) - Margin, road.Min(p => p.Z) - Margin);
            columns = (int)((road.Max(p => p.X) + Margin - origin.X) / Cell) + 2;
            rows = (int)((road.Max(p => p.Z) + Margin - origin.Y) / Cell) + 2;
            heights = new float[columns * rows];
            used = new bool[columns * rows];

            // Las celdas que toca la calzada tienen sus cuatro esquinas dentro de esta distancia.
            float flat = roadHalfWidth + Cell * 1.5f;
            int otherBranch = (int)(4f * flat / Centerline.Step);
            Parallel.For(0, rows, row =>
            {
                for (int column = 0; column < columns; column++)
                {
                    Vector2 at = origin + new Vector2(column, row) * Cell;
                    int nearest = Nearest(road, at, 0, road.Count, out float distance);
                    if (distance > Margin) continue;
                    used[row * columns + column] = true;
                    float close = HeightBeside(line, nearest, at);
                    if (distance < flat)
                    {
                        // Entre dos ramas de una horquilla manda la más baja, para no taparla.
                        foreach (var (from, to) in new[] { (0, nearest - otherBranch), (nearest + otherBranch, road.Count) })
                        {
                            int other = Nearest(road, at, from, to, out float otherDistance);
                            if (otherDistance < flat) close = MathF.Min(close, HeightBeside(line, other, at));
                        }
                    }
                    float t = Math.Clamp((distance - flat) / Blend, 0f, 1f);
                    t = t * t * (3f - 2f * t);
                    heights[row * columns + column] = close - UnderRoad + (t > 0f ? (Average(road, at) - close) * t : 0f);
                }
            });
        }

        /// <summary>Altura de la carretera a la altura de un punto cercano, entre dos puntos de la línea.</summary>
        private static float HeightBeside(Centerline line, int index, Vector2 at)
        {
            Vector3 p = line.Points[index];
            float along = Vector3.Dot(new Vector3(at.X - p.X, 0f, at.Y - p.Z), Centerline.Forward(line.Headings[index])) / Centerline.Step;
            int next = Math.Clamp(index + Math.Sign(along), 0, line.Points.Count - 1);
            return p.Y + (line.Points[next].Y - p.Y) * Math.Clamp(MathF.Abs(along), 0f, 1f);
        }

        private static int Nearest(List<Vector3> road, Vector2 at, int from, int to, out float distance)
        {
            int best = -1;
            float bestSquared = float.MaxValue;
            for (int i = Math.Max(from, 0); i < to; i++)
            {
                float x = road[i].X - at.X, z = road[i].Z - at.Y, squared = x * x + z * z;
                if (squared < bestSquared) { bestSquared = squared; best = i; }
            }
            distance = MathF.Sqrt(bestSquared);
            return best;
        }

        private static float Average(List<Vector3> road, Vector2 at)
        {
            float sum = 0f, weights = 0f;
            for (int i = 0; i < road.Count; i += 10)
            {
                float x = road[i].X - at.X, z = road[i].Z - at.Y, near = x * x + z * z + 1600f, weight = 1f / (near * near);
                sum += road[i].Y * weight;
                weights += weight;
            }
            return sum / weights;
        }

        /// <summary>Altura de la malla en un punto: la del triángulo en el que cae.</summary>
        public float HeightAt(float x, float z)
        {
            float u = (x - origin.X) / Cell, v = (z - origin.Y) / Cell;
            int column = (int)u, row = (int)v, a = row * columns + column;
            u -= column;
            v -= row;
            return u + v <= 1f
                ? heights[a] + (heights[a + 1] - heights[a]) * u + (heights[a + columns] - heights[a]) * v
                : heights[a + columns + 1] + (heights[a + columns] - heights[a + columns + 1]) * (1f - u) + (heights[a + 1] - heights[a + columns + 1]) * (1f - v);
        }

        public MeshData ToMesh()
        {
            var mesh = new MeshData();
            var index = new int[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                if (!used[i]) { index[i] = -1; continue; }
                index[i] = mesh.Vertices.Count;
                int column = i % columns, row = i / columns;
                mesh.Vertices.Add(new Vector3(origin.X + column * Cell, heights[i], origin.Y + row * Cell));
                mesh.Uvs.Add(new Vector2(column, row));
            }
            for (int row = 0; row < rows - 1; row++)
            {
                for (int column = 0; column < columns - 1; column++)
                {
                    int i = row * columns + column, a = index[i], b = index[i + columns], c = index[i + 1], d = index[i + columns + 1];
                    if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                    mesh.Triangles.AddRange(new[] { a, b, c, c, b, d });
                }
            }
            return mesh;
        }
    }
}
