using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace StageBuilder
{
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
        /// <summary>Cuánto queda el terreno por debajo de la calzada, y lo que suben y bajan sus taludes por metro.</summary>
        private const float UnderRoad = 0.4f, Cutting = 1f, Embankment = 0.7f;
        /// <summary>Metros en los que los taludes toman su pendiente, y en los que se funden con las lomas.</summary>
        private const float BankFoot = 3f, BankTop = 5f;
        private const float Lowest = 5f;

        private readonly List<Vector3> road;
        private readonly Noise noise;
        private readonly float steepness, roadHalfWidth;
        /// <summary>Distancia al eje hasta la que el terreno va pegado a la carretera.</summary>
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
            this.roadHalfWidth = roadHalfWidth;
            // Las celdas que toca la calzada tienen sus cuatro esquinas dentro de esta distancia.
            flat = roadHalfWidth + Cell * 1.5f;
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
                    heights[row * columns + column] = Height(line, origin + new Vector2(column, row) * Cell);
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

        private float Height(Centerline line, Vector2 at)
        {
            int nearest = Nearest(at, out float distance);
            float beside = HeightBeside(line, nearest, at) - UnderRoad, bank = Bank(distance);
            float low = beside - bank * Embankment, high = beside + bank * Cutting;
            // Las demás ramas de una horquilla también tienen sus taludes. No tapar ninguna es lo primero.
            int sameBranch = (int)(4f * flat / Centerline.Step);
            float sum = 0f, weights = 0f;
            for (int i = 0; i < road.Count; i++)
            {
                float x = road[i].X - at.X, z = road[i].Z - at.Y, squared = x * x + z * z;
                if (i % 5 == 0)
                {
                    float near = squared + 900f, weight = 1f / (near * near);
                    sum += (road[i].Y - roadHills[i]) * weight;
                    weights += weight;
                }
                if (distance > Detailed * 2f || Math.Abs(i - nearest) <= sameBranch) continue;
                bank = Bank(MathF.Sqrt(squared));
                low = MathF.Max(low, road[i].Y - UnderRoad - bank * Embankment);
                high = MathF.Min(high, road[i].Y - UnderRoad + bank * Cutting);
            }
            float natural = Hills(at, distance) + sum / weights + Mountains(at, distance);
            float soft = -SoftMax(-SoftMax(natural, low), -high);
            return MathF.Min(MathF.Max(soft, low), high);
        }

        /// <summary>Cuánto puede separarse el terreno de la altura de la carretera, con una pendiente de 1.</summary>
        private float Bank(float distance)
        {
            float away = MathF.Max(distance - flat, 0f);
            return away * away / (away + BankFoot);
        }

        /// <summary>El mayor de los dos, sin arista donde se cruzan.</summary>
        private static float SoftMax(float a, float b)
        {
            float near = MathF.Max(BankTop - MathF.Abs(a - b), 0f);
            return MathF.Max(a, b) + near * near / (4f * BankTop);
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

        /// <summary>Altura de la malla en un punto cercano a la carretera: la del triángulo en el que cae.</summary>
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

        public Vector3 NormalAt(float x, float z) => Vector3.Normalize(new Vector3(
            HeightAt(x - Cell, z) - HeightAt(x + Cell, z), 2f * Cell, HeightAt(x, z - Cell) - HeightAt(x, z + Cell)));

        /// <summary>Coordenadas de <see cref="GroundTexture"/> de un punto del suelo, a cierta distancia del eje.</summary>
        public Vector2 TextureAt(Vector3 p, Vector3 normal, float distance)
        {
            float patches = noise.At(p.X / 70f, p.Z / 70f, 5) + 0.5f * noise.At(p.X / 22f, p.Z / 22f, 6);
            float slope = MathF.Sqrt(MathF.Max(1f - normal.Y * normal.Y, 0f)) / normal.Y;
            return GroundTexture.At(slope, patches, distance - roadHalfWidth);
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
                uvs[i] = TextureAt(p, normals[i], distance);
            });
            mesh.Uvs.AddRange(uvs);
            return mesh;
        }
    }
}
