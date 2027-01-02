using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>Lo construido junto a la carretera: quitamiedos, señales de curva y casas.</summary>
    internal sealed class Roadside
    {
        /// <summary>Una curva se señala si gira bastante con este radio, en metros, o menos.</summary>
        private const float SignedRadius = 60f, SignedTurn = 0.6f;
        /// <summary>Hay quitamiedos si, además, el terreno cae todo esto a unos metros de la calzada.</summary>
        private const float Drop = 2.2f, DropAt = 9f;
        private const float RailGap = 0.7f, RailLength = 4f, WarnBefore = 55f;

        /// <summary>El poste de las señales, sin tocar el suelo para que no las empuje.</summary>
        private static readonly (Vector3, Vector3) Post = (new Vector3(0f, 0.6f, 0f), new Vector3(0.1f, 0.9f, 0.1f));

        private readonly record struct Curve(int From, int To, float Side);

        private readonly Relief relief;
        private readonly Centerline line;
        private readonly Noise noise;
        private readonly float roadHalfWidth;
        private readonly Piece rail, chevron, warning;
        private readonly Piece[] houses;
        private readonly List<Curve> curves;

        public Roadside(Relief relief, Centerline line, Swatches colors, float roadHalfWidth, string seed)
        {
            this.relief = relief;
            this.line = line;
            this.roadHalfWidth = roadHalfWidth;
            noise = new Noise(seed + " roadside");
            curves = Curves();

            int metal = colors.Add("B4B8BA"), metalDark = colors.Add("7C8286"), white = colors.Add("F2F0EA"), blue = colors.Add("2F5F9E"), red = colors.Add("C23B32"), black = colors.Add("33312F");
            rail = new Piece
            {
                Name = "rail", NearUntil = 320f, Radius = 0.3f, Height = 0.9f, SolidBox = new Vector3(0.25f, 1.1f, RailLength),
                Near = new Shape("rail").Box(new Vector3(0f, 0.62f, 0f), new Vector3(0.1f, 0.32f, RailLength), metal, metalDark)
                    .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.14f, 1f, 0.14f), metalDark, metalDark).Mesh
            };
            chevron = new Piece { Name = "chevron", NearUntil = 320f, Radius = 0.75f, Height = 1.9f, Near = Chevron(metalDark, blue, white),
                Loose = new[] { Post, (new Vector3(0f, 1.35f, 0f), new Vector3(1.3f, 1f, 0.1f)) } };
            warning = new Piece { Name = "warning", NearUntil = 320f, Radius = 0.6f, Height = 2.6f, Near = Warning(metalDark, white, red, black),
                Loose = new[] { Post, (new Vector3(0f, 2f, 0f), new Vector3(0.9f, 0.8f, 0.1f)) } };

            int wall = colors.Add("F3EEE2"), wallDark = colors.Add("D8CFBE"), ochre = colors.Add("E6D3A8"), ochreDark = colors.Add("C7B286"),
                tiles = colors.Add("B9653F"), tilesDark = colors.Add("94502F"), wood = colors.Add("6A4A33"), glass = colors.Add("4B5C66");
            houses = new[]
            {
                House("house0", new Vector3(9f, 3.2f, 6f), false, wall, wallDark),
                House("house1", new Vector3(8f, 5.6f, 6.5f), true, wall, wallDark),
                House("house2", new Vector3(11f, 3.2f, 6f), true, ochre, ochreDark)
            };

            Piece House(string name, Vector3 size, bool annex, int color, int shade)
            {
                MeshData near = Build(true), far = Build(false);
                float radius = MathF.Sqrt(size.X * size.X + size.Z * size.Z) / 2f + (annex ? 2f : 0.5f);
                return new Piece { Name = name, Near = near, Far = far, NearUntil = 200f, Radius = radius, Height = size.Y + 2f, SolidBox = size };

                MeshData Build(bool detail)
                {
                    // Los cimientos bajan para que no quede en el aire por el lado de la cuesta.
                    const float foot = 1.2f;
                    var shape = new Shape(name);
                    shape.Box(new Vector3(0f, (size.Y - foot) / 2f, 0f), new Vector3(size.X, size.Y + foot, size.Z), color, shade)
                        .Roof(new Vector3(0f, size.Y, 0f), new Vector3(size.X + 0.8f, 1.7f, size.Z + 0.9f), tiles, tilesDark, color);
                    if (annex)
                        shape.Box(new Vector3(size.X / 2f + 1.4f, (2.4f - foot) / 2f, 0.4f), new Vector3(2.8f, 2.4f + foot, size.Z * 0.6f), color, shade)
                            .Box(new Vector3(size.X / 2f + 1.4f, 2.5f, 0.4f), new Vector3(3.1f, 0.2f, size.Z * 0.6f + 0.4f), tiles, tilesDark);
                    if (!detail) return shape.Mesh;
                    float front = size.Z / 2f;
                    shape.Box(new Vector3(-size.X * 0.28f, size.Y + 1.3f, -0.8f), new Vector3(0.7f, 1.5f, 0.7f), color, shade)
                        .Box(new Vector3(0f, 1.05f, front), new Vector3(1.1f, 2.1f, 0.12f), wood, wood);
                    for (float y = 1.7f; y < size.Y; y += 2.6f)
                        foreach (float x in new[] { -0.32f, 0.32f })
                            foreach (float z in new[] { front, -front })
                                shape.Box(new Vector3(size.X * x, y, z), new Vector3(1f, 1.1f, 0.12f), glass, glass);
                    return shape.Mesh;
                }
            }
        }

        /// <summary>Panel de curva: la flecha apunta a la derecha de quien lo ve de frente (+Z) y, por detrás, al mismo sitio.</summary>
        private static MeshData Chevron(int post, int back, int arrow)
        {
            var shape = new Shape("chevron").Box(new Vector3(0f, 0.4f, 0f), new Vector3(0.1f, 1.4f, 0.08f), post, post)
                .Box(new Vector3(0f, 1.35f, 0f), new Vector3(1.3f, 1f, 0.06f), back, back);
            foreach (float z in new[] { -0.04f, 0.04f })
            {
                Vector3 P(float x, float y) => new Vector3(-x, 1.35f + y, z);
                var outward = new Vector3(0f, 0f, z);
                shape.Quad(P(-0.35f, 0.4f), P(-0.05f, 0.4f), P(0.35f, 0f), P(0.05f, 0f), outward, arrow)
                    .Quad(P(-0.35f, -0.4f), P(-0.05f, -0.4f), P(0.35f, 0f), P(0.05f, 0f), outward, arrow);
            }
            return shape.Mesh;
        }

        /// <summary>Triángulo de peligro, que se ve desde +Z.</summary>
        private static MeshData Warning(int post, int white, int red, int black)
        {
            var shape = new Shape("warning").Box(new Vector3(0f, 0.8f, -0.06f), new Vector3(0.1f, 2.2f, 0.08f), post, post);
            void Triangle(float size, float z, int color)
            {
                Vector3 a = new Vector3(-size, 2f - size * 0.58f, z), b = new Vector3(size, 2f - size * 0.58f, z), c = new Vector3(0f, 2f + size * 1.15f, z);
                shape.Quad(a, b, c, c, new Vector3(0f, 0f, z), color);
            }
            Triangle(0.62f, 0.02f, red);
            Triangle(0.42f, 0.03f, white);
            Triangle(0.62f, -0.01f, post);
            return shape.Box(new Vector3(0f, 2.06f, 0.035f), new Vector3(0.1f, 0.3f, 0.02f), black, black).Box(new Vector3(0f, 1.84f, 0.035f), new Vector3(0.1f, 0.09f, 0.02f), black, black).Mesh;
        }

        /// <summary>Curvas que merecen señal. El lado es el de fuera: 1, a la derecha de la marcha.</summary>
        private List<Curve> Curves()
        {
            var found = new List<Curve>();
            const int reach = 5;
            int count = line.Points.Count, from = -1;
            float side = 0f;
            for (int i = reach; i <= count - reach; i++)
            {
                float turn = i < count - reach ? MathF.IEEERemainder(line.Headings[i + reach] - line.Headings[i - reach], 2f * MathF.PI) / (2 * reach * Centerline.Step) : 0f;
                float now = MathF.Abs(turn) > 1f / SignedRadius ? -MathF.Sign(turn) : 0f;
                if (now == side) continue;
                if (side != 0f && MathF.Abs(Enumerable.Range(from, i - from).Sum(k => MathF.IEEERemainder(line.Headings[k + 1] - line.Headings[k], 2f * MathF.PI))) > SignedTurn)
                    found.Add(new Curve(from, i, side));
                from = i;
                side = now;
            }
            return found;
        }

        public List<Placement> Rails()
        {
            var all = new List<Placement>();
            foreach (Curve curve in curves)
            {
                // Desde un poco antes de la curva hasta un poco después, y solo donde cae.
                int from = Math.Max(curve.From - 6, 1), to = Math.Min(curve.To + 6, line.Points.Count - 2);
                int first = -1, last = -1;
                for (int i = from; i <= to; i++)
                {
                    if (line.Points[i].Y - relief.GroundAt(Beside(i, curve.Side, DropAt)) < Drop) continue;
                    if (first < 0) first = i;
                    last = i;
                }
                if (first < 0 || last - first < 5) continue;
                first = Math.Max(first - 4, 1);
                last = Math.Min(last + 4, line.Points.Count - 2);
                // Piezas seguidas a lo largo del borde, algo montadas unas sobre otras para que no queden huecos.
                Vector3 start = OnGround(first, curve.Side, RailGap);
                for (int i = first + 1; i <= last; i++)
                {
                    Vector3 next = OnGround(i, curve.Side, RailGap);
                    while (Vector3.Distance(start, next) >= RailLength - 0.15f)
                    {
                        Vector3 step = Vector3.Normalize(next - start), end = start + step * (RailLength - 0.15f);
                        all.Add(new Placement(rail, (start + end) / 2f, MathF.Atan2(step.X, step.Z), 1f, true, -MathF.Asin(step.Y)));
                        start = end;
                    }
                }
            }
            return all;
        }

        public List<Placement> Signs()
        {
            var all = new List<Placement>();
            foreach (Curve curve in curves)
            {
                int panels = Math.Clamp((curve.To - curve.From) / 7, 2, 5);
                for (int k = 0; k < panels; k++)
                {
                    int i = curve.From + (curve.To - curve.From) * (k + 1) / (panels + 1);
                    // Los ve de frente quien llega: miran hacia atrás, y la flecha, hacia dentro de la curva.
                    float heading = line.Headings[i] + (curve.Side < 0f ? MathF.PI : 0f);
                    all.Add(new Placement(chevron, OnGround(i, curve.Side, 1.7f), heading, 1f, false));
                }
                int ahead = (int)(WarnBefore / Centerline.Step);
                Warn(curve.From - ahead, 1f);
                Warn(curve.To + ahead, -1f);
            }
            return all;

            // Cada sentido de la marcha tiene la suya, a su derecha.
            void Warn(int i, float way)
            {
                if (i < 50 || i > line.Points.Count - 50 || curves.Any(c => i > c.From - 4 && i < c.To + 4)) return;
                all.Add(new Placement(warning, OnGround(i, way, 1.4f), line.Headings[i] + (way > 0f ? MathF.PI : 0f), 1f, false));
            }
        }

        /// <summary>Pocas, sueltas, en sitios llanos y mirando a la carretera.</summary>
        public List<Placement> Houses()
        {
            var all = new List<Placement>();
            const float far = 75f;
            (Vector2 min, Vector2 max) = relief.Around(far);
            const float cell = 32f;
            for (int row = 0; min.Y + row * cell < max.Y; row++)
            {
                for (int column = 0; min.X + column * cell < max.X; column++)
                {
                    float Random(int what) => noise.Random(column, row, what);
                    if (Random(0) > 0.3f) continue;
                    Vector2 at = min + new Vector2(column + 0.2f + 0.6f * Random(1), row + 0.2f + 0.6f * Random(2)) * cell;
                    Piece piece = houses[(int)(Random(3) * 0.999f * houses.Length)];
                    if (!(relief.SpotAt(at, far) is Spot spot) || spot.Slope > 0.16f || spot.Distance < roadHalfWidth + piece.Radius + 5f) continue;
                    // Llano también en las esquinas.
                    if (Enumerable.Range(0, 4).Any(k => MathF.Abs(relief.GroundAt(at + 5f * new Vector2(k % 2 * 2 - 1, k / 2 * 2 - 1)) - spot.Position.Y) > 0.9f)) continue;
                    Vector2 road = relief.NearestRoad(at) - at;
                    all.Add(new Placement(piece, spot.Position, MathF.Atan2(road.X, road.Y) + 0.3f * (Random(4) - 0.5f), 1f, spot.Distance < 40f));
                }
            }
            return all;
        }

        private Vector2 Beside(int i, float side, float gap)
        {
            Vector3 p = line.Points[i] + Centerline.Right(line.Headings[i]) * (side * (roadHalfWidth + gap));
            return new Vector2(p.X, p.Z);
        }

        private Vector3 OnGround(int i, float side, float gap)
        {
            Vector2 at = Beside(i, side, gap);
            return new Vector3(at.X, relief.GroundAt(at), at.Y);
        }
    }
}
