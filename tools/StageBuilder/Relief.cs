using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace StageBuilder
{
    /// <summary>Un punto del suelo: su pendiente, los metros al eje de la carretera y si está en el exterior de una curva (de 0 a 1).</summary>
    internal readonly record struct Spot(Vector3 Position, float Slope, float Distance, float Outside);

    /// <summary>
    /// Terreno inventado alrededor de la carretera. Son lomas de ruido, subidas o bajadas para que pasen
    /// por ella: así, lo normal es que la ladera suba por un lado y caiga por el otro. Donde no coinciden,
    /// un desmonte o un terraplén las une con la carretera. A lo lejos, montañas.
    /// </summary>
    internal sealed class Relief
    {
        private const float Cell = 3f;
        /// <summary>Lejos de la carretera, las celdas se juntan en bloques de tantas por lado.</summary>
        private const int Block = 4;
        private const float Detailed = 90f, Margin = 600f;
        /// <summary>Lo que suben y bajan los taludes por metro.</summary>
        private const float Cutting = 1f, Embankment = 0.7f;
        /// <summary>La rejilla es demasiado basta para llegar a la calzada sin taparla: cerca, se hunde esto y la cubre la orilla.</summary>
        private const float Sunk = 0.4f, VergeWidth = 9f;
        private const int VergeColumns = 9;
        /// <summary>Metros en los que los taludes toman su pendiente, y en los que se funden con las lomas.</summary>
        private const float BankFoot = 8f, BankTop = 5f;
        private const float Lowest = 5f;

        private readonly Centerline line;
        private readonly List<Vector3> road;
        private readonly Noise noise;
        private readonly float steepness, roadHalfWidth;
        /// <summary>Distancia al eje hasta la que el terreno va a la altura de la carretera.</summary>
        private readonly float flat;
        private readonly float[] roadHills;
        private readonly Vector2 origin;
        private readonly int columns, rows;
        private readonly float[] heights;
        private readonly bool[] used;
        /// <summary>De cada bloque: 0, sin terreno; 1, una sola celda; 2, con todas.</summary>
        private readonly byte[] blocks;

        /// <summary>Cuánto ha subido el terreno, para no bajar de la altura del agua: la carretera tiene que subir igual.</summary>
        public float Lift { get; }

        /// <param name="steepness">1 es lo normal; 0, sin lomas ni montañas.</param>
        public Relief(Centerline line, float roadHalfWidth, float steepness, string seed)
        {
            road = line.Points;
            noise = new Noise(seed);
            this.steepness = steepness;
            this.line = line;
            this.roadHalfWidth = roadHalfWidth;
            flat = roadHalfWidth + 1f;
            // Las celdas que toca la calzada tienen sus cuatro esquinas dentro de esta distancia.
            float sunk = roadHalfWidth + Cell * 1.45f;
            roadHills = road.Select(p => Hills(new Vector2(p.X, p.Z))).ToArray();

            const float size = Cell * Block;
            origin = new Vector2(road.Min(p => p.X) - Margin, road.Min(p => p.Z) - Margin);
            int blockColumns = (int)((road.Max(p => p.X) + Margin - origin.X) / size) + 1, blockRows = (int)((road.Max(p => p.Z) + Margin - origin.Y) / size) + 1;
            columns = blockColumns * Block + 1;
            rows = blockRows * Block + 1;
            heights = new float[columns * rows];
            used = new bool[columns * rows];
            blocks = new byte[(columns / Block) * (rows / Block)];
            Parallel.For(0, blocks.Length, i =>
            {
                Nearest(origin + new Vector2(i % blockColumns + 0.5f, i / blockColumns + 0.5f) * size, out float distance);
                blocks[i] = (byte)(distance < Detailed ? 2 : distance < Margin ? 1 : 0);
            });

            Parallel.For(0, rows, row =>
            {
                for (int column = 0; column < columns; column++)
                {
                    int around = BlocksAround(column, row, out _);
                    if (around == 0 || around == 1 && (column % Block != 0 || row % Block != 0)) continue;
                    used[row * columns + column] = true;
                    Vector2 at = origin + new Vector2(column, row) * Cell;
                    Nearest(at, out float distance);
                    heights[row * columns + column] = Height(at) - (distance < sunk ? Sunk : 0f);
                }
            });
            CloseSeams();

            Lift = MathF.Max(0f, Lowest - Enumerable.Range(0, heights.Length).Where(i => used[i]).Min(i => heights[i]));
            for (int i = 0; i < heights.Length; i++) heights[i] += Lift;
        }

        /// <summary>El mayor y el menor detalle de los bloques que tocan un vértice.</summary>
        private int BlocksAround(int column, int row, out int least)
        {
            int most = 0, width = columns / Block;
            least = 2;
            for (int r = (row + Block - 1) / Block - 1; r <= row / Block; r++)
            {
                for (int c = (column + Block - 1) / Block - 1; c <= column / Block; c++)
                {
                    if (r < 0 || c < 0 || c >= width || r >= rows / Block) continue;
                    most = Math.Max(most, blocks[r * width + c]);
                    least = Math.Min(least, blocks[r * width + c]);
                }
            }
            return most;
        }

        /// <summary>Entre un bloque con detalle y otro sin él, los vértices del primero siguen el borde del segundo.</summary>
        private void CloseSeams()
        {
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int i = row * columns + column, u = column % Block, v = row % Block;
                    if (!used[i] || (u == 0) == (v == 0)) continue;
                    BlocksAround(column, row, out int least);
                    if (least == 2) continue;
                    int step = u > 0 ? 1 : columns, before = u + v;
                    float from = heights[i - before * step], to = heights[i + (Block - before) * step];
                    heights[i] = from + (to - from) * before / Block;
                }
            }
        }

        /// <summary>Altura del terreno, antes de llevarlo a la rejilla. Sigue a la carretera si sube entera.</summary>
        private float Height(Vector2 at)
        {
            int nearest = Nearest(at, out float distance);
            float beside = HeightBeside(line, nearest, at), bank = Bank(distance);
            float low = beside - bank * Embankment, high = beside + bank * Cutting;
            // Las demás ramas de una horquilla también tienen sus taludes. No tapar ninguna es lo primero.
            int sameBranch = (int)(4f * flat / Centerline.Step);
            float sum = 0f, weights = 0f;
            for (int i = 0; i < road.Count; i++)
            {
                float x = road[i].X - at.X, z = road[i].Z - at.Y, squared = x * x + z * z;
                if (i % 3 == 0)
                {
                    float near = squared + 150f, weight = 1f / (near * near);
                    sum += (road[i].Y - roadHills[i]) * weight;
                    weights += weight;
                }
                if (distance > Detailed * 2f || Math.Abs(i - nearest) <= sameBranch) continue;
                bank = Bank(MathF.Sqrt(squared));
                low = MathF.Max(low, road[i].Y - bank * Embankment);
                high = MathF.Min(high, road[i].Y + bank * Cutting);
            }
            float natural = Hills(at, distance) + sum / weights + Mountains(at, distance);
            // Junto a la calzada apenas hay talud que fundir: con más, el suelo se ondularía.
            float blend = MathF.Min(Bank(distance) * Embankment, BankTop);
            float soft = -SoftMax(-SoftMax(natural, low, blend), -high, blend);
            return MathF.Min(MathF.Max(soft, low), high);
        }

        /// <summary>Cuánto puede separarse el terreno de la altura de la carretera, con una pendiente de 1.</summary>
        private float Bank(float distance)
        {
            float away = MathF.Max(distance - flat, 0f);
            return away * away / (away + BankFoot);
        }

        /// <summary>El mayor de los dos, sin arista donde se cruzan.</summary>
        private static float SoftMax(float a, float b, float blend)
        {
            float near = MathF.Max(blend - MathF.Abs(a - b), 0f);
            return blend > 0f ? MathF.Max(a, b) + near * near / (4f * blend) : MathF.Max(a, b);
        }

        /// <summary>Las ondas más pequeñas desaparecen antes de que el terreno pierda detalle.</summary>
        private float Hills(Vector2 at, float distance = 0f) => steepness * (130f * noise.At(at.X / 450f, at.Y / 450f, 0) + 16f * noise.At(at.X / 130f, at.Y / 130f, 1)
            + 3f * noise.At(at.X / 40f, at.Y / 40f, 2) * Math.Clamp((Detailed - distance) / 60f, 0f, 1f));

        /// <summary>Crecen al alejarse de la carretera, y dejan huecos por los que se ve más lejos.</summary>
        private float Mountains(Vector2 at, float distance)
        {
            float t = Math.Clamp((distance - 150f) / 350f, 0f, 1f);
            float size = Math.Clamp(0.5f + 1.5f * noise.At(at.X / 900f, at.Y / 900f, 3), 0f, 1f);
            float ridge = 1f - MathF.Min(MathF.Abs(noise.At(at.X / 260f, at.Y / 260f, 4)) * 2f, 1f);
            return steepness * t * t * (3f - 2f * t) * size * (60f + 110f * ridge);
        }

        /// <summary>Altura de la carretera a la altura de un punto cercano, entre dos puntos de la línea.</summary>
        private static float HeightBeside(Centerline line, int index, Vector2 at)
        {
            Vector3 p = line.Points[index];
            float along = Vector3.Dot(new Vector3(at.X - p.X, 0f, at.Y - p.Z), Centerline.Forward(line.Headings[index])) / Centerline.Step;
            int next = Math.Clamp(index + Math.Sign(along), 0, line.Points.Count - 1);
            return p.Y + (line.Points[next].Y - p.Y) * Math.Clamp(MathF.Abs(along), 0f, 1f);
        }

        private int Nearest(Vector2 at, out float distance)
        {
            int best = -1;
            float bestSquared = float.MaxValue;
            for (int i = 0; i < road.Count; i++)
            {
                float x = road[i].X - at.X, z = road[i].Z - at.Y, squared = x * x + z * z;
                if (squared < bestSquared) { bestSquared = squared; best = i; }
            }
            distance = MathF.Sqrt(bestSquared);
            return best;
        }

        /// <summary>El rectángulo que rodea a la carretera a esa distancia.</summary>
        public (Vector2 Min, Vector2 Max) Around(float distance) =>
            (new Vector2(road.Min(p => p.X) - distance, road.Min(p => p.Z) - distance), new Vector2(road.Max(p => p.X) + distance, road.Max(p => p.Z) + distance));

        /// <summary>El suelo en un punto, tal como se ve: la orilla o la rejilla. Null si está más lejos de la carretera de lo pedido.</summary>
        public Spot? SpotAt(Vector2 at, float until)
        {
            int nearest = Nearest(at, out float distance);
            if (distance > until) return null;
            float Surface(Vector2 p, float away) => away < roadHalfWidth + VergeWidth ? Height(p) : GridAt(p);
            const float step = 2f;
            float height = Surface(at, distance);
            float x = Surface(at + new Vector2(step, 0f), distance) - height, z = Surface(at + new Vector2(0f, step), distance) - height;

            // Cuánto se cierra la curva hacia el otro lado: 1, con 40 m de radio o menos.
            int before = Math.Max(nearest - 8, 0), after = Math.Min(nearest + 8, road.Count - 1);
            float turn = MathF.IEEERemainder(line.Headings[after] - line.Headings[before], 2f * MathF.PI) / ((after - before) * Centerline.Step);
            Vector3 right = Centerline.Right(line.Headings[nearest]);
            float side = MathF.Sign(right.X * (at.X - road[nearest].X) + right.Z * (at.Y - road[nearest].Z));
            return new Spot(new Vector3(at.X, height, at.Y), MathF.Sqrt(x * x + z * z) / step, distance, Math.Clamp(-side * turn * 40f, 0f, 1f));
        }

        public float GroundAt(Vector2 at)
        {
            Nearest(at, out float distance);
            return distance < roadHalfWidth + VergeWidth ? Height(at) : GridAt(at);
        }

        public Vector2 NearestRoad(Vector2 at)
        {
            Vector3 p = road[Nearest(at, out _)];
            return new Vector2(p.X, p.Z);
        }

        /// <summary>Altura de la rejilla, con el detalle que tenga en ese bloque.</summary>
        private float GridAt(Vector2 at)
        {
            float u = (at.X - origin.X) / Cell, v = (at.Y - origin.Y) / Cell;
            int width = columns / Block, step = blocks[(int)v / Block * width + (int)u / Block] == 2 ? 1 : Block;
            return HeightAt(at.X, at.Y, step);
        }

        /// <summary>Altura de la malla en un punto: la del triángulo en el que cae, de tantas celdas de lado.</summary>
        public float HeightAt(float x, float z, int step = 1)
        {
            float u = (x - origin.X) / (Cell * step), v = (z - origin.Y) / (Cell * step);
            int a = ((int)v * columns + (int)u) * step, b = a + step * columns, c = a + step, d = b + step;
            u -= (int)u;
            v -= (int)v;
            return u + v <= 1f
                ? heights[a] + (heights[c] - heights[a]) * u + (heights[b] - heights[a]) * v
                : heights[d] + (heights[b] - heights[d]) * (1f - u) + (heights[c] - heights[d]) * (1f - v);
        }

        private Vector3 Normal(Vector2 at)
        {
            const float step = 1.5f;
            Vector2 x = new Vector2(step, 0f), z = new Vector2(0f, step);
            return Vector3.Normalize(new Vector3(Height(at - x) - Height(at + x), 2f * step, Height(at - z) - Height(at + z)));
        }

        /// <summary>Coordenadas de <see cref="GroundTexture"/> de un punto del suelo.</summary>
        private Vector2 TextureAt(Vector3 p, Vector3 normal)
        {
            float patches = noise.At(p.X / 70f, p.Z / 70f, 5) + 0.5f * noise.At(p.X / 22f, p.Z / 22f, 6);
            float slope = MathF.Sqrt(MathF.Max(1f - normal.Y * normal.Y, 0f)) / normal.Y;
            return GroundTexture.At(slope, patches);
        }

        /// <summary>
        /// La orilla: una banda a cada lado, con más detalle que la rejilla, que sale del borde de la calzada a
        /// su misma altura y acaba metiéndose bajo la rejilla.
        /// </summary>
        public MeshData ToVerges()
        {
            var verges = new MeshData();
            var light = new List<Vector3>();
            foreach (float side in new[] { -1f, 1f })
            {
                float[] widths = VergeWidths(side);
                var points = new Vector3[road.Count * VergeColumns];
                var normals = new Vector3[points.Length];
                var uvs = new Vector2[points.Length];
                Parallel.For(0, points.Length, i =>
                {
                    int row = i / VergeColumns, column = i % VergeColumns;
                    // Empieza un poco por dentro de la calzada y por debajo, para que no quede una rendija.
                    float offset = column == 0 ? roadHalfWidth - 1f : roadHalfWidth + 0.2f + (widths[row] - roadHalfWidth - 0.2f) * (column - 1) / (VergeColumns - 2);
                    Vector3 p = road[row] + Centerline.Right(line.Headings[row]) * (side * offset);
                    var at = new Vector2(p.X, p.Z);
                    float grid = HeightAt(p.X, p.Z);
                    p.Y = column == 0 ? p.Y - 0.02f : column == VergeColumns - 1 ? grid - 0.03f : column == 1 ? Height(at) : MathF.Max(Height(at), grid + 0.1f);
                    points[i] = p;
                    normals[i] = Normal(at);
                    uvs[i] = TextureAt(p, normals[i]);
                });
                light.AddRange(normals);
                Weave(verges, points, uvs, VergeColumns, side);
            }
            verges.Light = light.ToArray();
            return verges;
        }

        /// <summary>Hasta dónde llega la orilla en cada punto: menos donde se plegaría, en las curvas cerradas, o pisaría otra rama.</summary>
        private float[] VergeWidths(float side)
        {
            float most = roadHalfWidth + VergeWidth, least = roadHalfWidth + 1f;
            var widths = new float[road.Count];
            Parallel.For(0, widths.Length, row =>
            {
                Vector3 right = Centerline.Right(line.Headings[row]) * side;
                float width = least;
                for (; width < most; width += 0.5f)
                {
                    Vector3 p = road[row] + right * (width + 2f);
                    Nearest(new Vector2(p.X, p.Z), out float distance);
                    if (distance < width + 1.8f) break;
                }
                widths[row] = width;
            });
            // Se estrecha y se ensancha poco a poco.
            for (int i = 1; i < widths.Length; i++) widths[i] = MathF.Min(widths[i], widths[i - 1] + 0.3f);
            for (int i = widths.Length - 2; i >= 0; i--) widths[i] = MathF.Min(widths[i], widths[i + 1] + 0.3f);
            return widths;
        }

        /// <summary>Une las filas de una banda; las columnas van de la calzada hacia fuera.</summary>
        private static void Weave(MeshData mesh, Vector3[] points, Vector2[] uvs, int width, float side)
        {
            int first = mesh.Vertices.Count;
            mesh.Vertices.AddRange(points);
            mesh.Uvs.AddRange(uvs);
            for (int i = 0; i < points.Length - width; i++)
            {
                if (i % width == width - 1) continue;
                int a = first + i, b = a + width;
                mesh.Triangles.AddRange(side > 0f ? new[] { a, b, a + 1, a + 1, b, b + 1 } : new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        }

        /// <summary>La malla, con las coordenadas de textura de <see cref="GroundTexture"/>.</summary>
        public MeshData ToMesh()
        {
            var mesh = new MeshData();
            var index = new int[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                if (!used[i]) continue;
                index[i] = mesh.Vertices.Count;
                mesh.Vertices.Add(new Vector3(origin.X + i % columns * Cell, heights[i], origin.Y + i / columns * Cell));
            }
            int width = columns / Block;
            for (int block = 0; block < blocks.Length; block++)
            {
                if (blocks[block] == 0) continue;
                int step = blocks[block] == 2 ? 1 : Block, corner = block / width * Block * columns + block % width * Block;
                for (int row = 0; row < Block; row += step)
                {
                    for (int column = 0; column < Block; column += step)
                    {
                        int i = corner + row * columns + column, a = index[i], b = index[i + step * columns], c = index[i + step], d = index[i + step * columns + step];
                        mesh.Triangles.AddRange(new[] { a, b, c, c, b, d });
                    }
                }
            }

            Vector3[] normals = mesh.Normals();
            var uvs = new Vector2[normals.Length];
            Parallel.For(0, uvs.Length, i =>
            {
                Vector3 p = mesh.Vertices[i];
                Nearest(new Vector2(p.X, p.Z), out float distance);
                // Cerca, la luz de la rejilla es la de la orilla, para que no se note dónde se juntan.
                if (distance < Detailed) normals[i] = Normal(new Vector2(p.X, p.Z));
                uvs[i] = TextureAt(p, normals[i]);
            });
            mesh.Light = normals;
            mesh.Uvs.AddRange(uvs);
            return mesh;
        }
    }
}
