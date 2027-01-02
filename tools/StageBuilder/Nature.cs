using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace StageBuilder
{
    /// <summary>Árboles, arbustos, matas y rocas, repartidos según el terreno y la distancia a la carretera.</summary>
    internal sealed class Nature
    {
        public static readonly string[] Trees = { "pine", "oak", "olive", "cypress" };

        /// <summary>Del borde de la calzada al tronco; en el exterior de las curvas, algo más.</summary>
        private const float TreeGap = 3f, OutsideGap = 1.5f;
        /// <summary>El juego recoloca el coche a 17 m del eje: más allá de esto no hace falta que nada sea sólido.</summary>
        private const float SolidUntil = 30f;
        private const float Forest = 380f, NearForest = 130f, Undergrowth = 45f;

        private readonly Relief relief;
        private readonly Noise noise;
        private readonly float roadHalfWidth;
        private readonly (float Trees, float Bushes, float Rocks) density;
        private readonly Dictionary<string, Piece[]> trees;
        private readonly Piece[] bushes, tufts, rocks, stones;

        /// <param name="species">Las que se usan, de <see cref="Trees"/>.</param>
        /// <param name="density">Cantidad de árboles, de matorral y de rocas: 1 es lo normal; 0, nada.</param>
        public Nature(Relief relief, Swatches colors, float roadHalfWidth, string seed, string[] species, (float Trees, float Bushes, float Rocks) density, bool snow)
        {
            this.relief = relief;
            this.roadHalfWidth = roadHalfWidth;
            this.density = density;
            noise = new Noise(seed + " nature");

            int bark = colors.Add("6B4F3A"), barkDark = colors.Add("523C2D"), barkPale = colors.Add("8C8272");
            (int, int)[] Leaves(params string[] hex) => hex.Select(h => (colors.Add(Snowy(h, snow, 0.55f)), colors.Add(Shade(Snowy(h, snow, 0.15f))))).ToArray();
            (int, int)[] pine = Leaves("4F7A45", "5B8747"), oak = Leaves("5F7F3C", "6E8C42"), olive = Leaves("8A9A68", "97A572"), cypress = Leaves("41673F", "4B7042"),
                bush = Leaves("6F8E45", "8A9450"), tuft = Leaves("93A552", "B0A55C"), rock = Leaves("9A9184", "A89C88");

            trees = new Dictionary<string, Piece[]>
            {
                ["pine"] = Variants(pine, "pine", (name, c) => new Piece
                {
                    Near = new Shape(name).Cone(Vector3.Zero, 0.28f, 0.18f, 2f, 5, bark, barkDark)
                        .Cone(new Vector3(0f, 1.6f, 0f), 2.1f, 0.5f, 2.6f, 7, c.Light, c.Dark, 0.12f, true)
                        .Cone(new Vector3(0f, 3.5f, 0f), 1.65f, 0.35f, 2.3f, 7, c.Light, c.Dark, 0.12f, true)
                        .Cone(new Vector3(0f, 5.2f, 0f), 1.15f, 0f, 2.6f, 6, c.Light, c.Dark, 0.12f, true).Mesh,
                    Far = new Shape(name).Cone(new Vector3(0f, 1.3f, 0f), 2f, 0f, 6.4f, 5, c.Light, c.Dark).Mesh,
                    Radius = 2.3f, Height = 7.8f, SolidRadius = 0.35f, SolidHeight = 5f
                }),
                ["oak"] = Variants(oak, "oak", (name, c) => new Piece
                {
                    Near = new Shape(name).Cone(Vector3.Zero, 0.38f, 0.24f, 2.2f, 5, bark, barkDark)
                        .Blob(new Vector3(0f, 3.5f, 0f), new Vector3(2.3f, 1.7f, 2.3f), c.Light, c.Dark, 0.14f)
                        .Blob(new Vector3(0.9f, 4.3f, 0.5f), new Vector3(1.4f, 1.1f, 1.4f), c.Light, c.Dark, 0.14f).Mesh,
                    Far = new Shape(name).Cone(new Vector3(0f, 1.9f, 0f), 1.5f, 2.2f, 1.5f, 5, c.Dark, c.Dark).Cone(new Vector3(0f, 3.4f, 0f), 2.2f, 0f, 2f, 5, c.Light, c.Dark).Mesh,
                    Radius = 2.7f, Height = 5.6f, SolidRadius = 0.45f, SolidHeight = 4f
                }),
                ["olive"] = Variants(olive, "olive", (name, c) => new Piece
                {
                    Near = new Shape(name).Cone(Vector3.Zero, 0.42f, 0.25f, 1.3f, 5, barkPale, bark, 0.1f)
                        .Blob(new Vector3(-0.6f, 2.2f, 0.2f), new Vector3(1.4f, 1.1f, 1.4f), c.Light, c.Dark, 0.16f)
                        .Blob(new Vector3(0.7f, 2.4f, -0.3f), new Vector3(1.3f, 1f, 1.3f), c.Light, c.Dark, 0.16f).Mesh,
                    Far = new Shape(name).Cone(new Vector3(0f, 1.1f, 0f), 1.2f, 1.9f, 1f, 5, c.Dark, c.Dark).Cone(new Vector3(0f, 2.1f, 0f), 1.9f, 0f, 1.3f, 5, c.Light, c.Dark).Mesh,
                    Radius = 2.1f, Height = 3.6f, SolidRadius = 0.5f, SolidHeight = 2.5f
                }),
                ["cypress"] = Variants(cypress, "cypress", (name, c) => new Piece
                {
                    Near = new Shape(name).Cone(Vector3.Zero, 0.22f, 0.2f, 0.8f, 5, bark, barkDark)
                        .Cone(new Vector3(0f, 0.6f, 0f), 0.6f, 0.95f, 2f, 7, c.Light, c.Dark, 0.1f, true)
                        .Cone(new Vector3(0f, 2.6f, 0f), 0.95f, 0f, 6.2f, 7, c.Light, c.Dark).Mesh,
                    Far = new Shape(name).Cone(new Vector3(0f, 0.5f, 0f), 0.9f, 0f, 8.2f, 4, c.Light, c.Dark).Mesh,
                    Radius = 1.1f, Height = 8.8f, SolidRadius = 0.4f, SolidHeight = 6f
                })
            }.Where(t => species.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value);
            bushes = Variants(bush, "bush", (name, c) => new Piece
            {
                Near = new Shape(name).Blob(new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.7f, 0.9f), c.Light, c.Dark, 0.2f)
                    .Blob(new Vector3(0.7f, 0.3f, 0.3f), new Vector3(0.6f, 0.5f, 0.6f), c.Light, c.Dark, 0.2f).Mesh,
                NearUntil = 220f, Radius = 1.5f, Height = 1.3f
            });
            tufts = Variants(tuft, "tuft", (name, c) =>
            {
                var shape = new Shape(name);
                for (int i = 0; i < 4; i++)
                    shape.Cone(new Vector3(0.28f * MathF.Sin(i * 2.4f), 0f, 0.28f * MathF.Cos(i * 2.4f)), 0.13f, 0f, 0.45f + 0.1f * i, 3, c.Light, c.Dark, 0.3f);
                return new Piece { Near = shape.Mesh, NearUntil = 90f, Radius = 0.5f, Height = 0.8f };
            });
            rocks = Variants(rock, "rock", (name, c) => new Piece
            {
                Near = new Shape(name).Blob(new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.9f, 1f), c.Light, c.Dark, 0.22f).Mesh,
                NearUntil = 260f, Radius = 1.5f, Height = 1.5f, SolidRadius = 0.95f, SolidHeight = 1.9f
            });
            stones = Variants(rock, "stone", (name, c) => new Piece
            {
                Near = new Shape(name).Blob(new Vector3(0f, 0.08f, 0f), new Vector3(0.35f, 0.24f, 0.3f), c.Light, c.Dark, 0.25f).Mesh,
                NearUntil = 90f, Radius = 0.45f, Height = 0.35f
            });
        }

        private static Piece[] Variants((int Light, int Dark)[] colors, string name, Func<string, (int Light, int Dark), Piece> make) => colors.Select((c, i) =>
        {
            Piece piece = make(name + i, c);
            piece.Name = name + i;
            return piece;
        }).ToArray();

        private static string Snowy(string hex, bool snow, float amount) => snow ? Mix(hex, 0xF2, amount) : hex;
        private static string Shade(string hex) => Mix(hex, 0x18, 0.3f);
        private static string Mix(string hex, int with, float amount) => string.Concat(Enumerable.Range(0, 3)
            .Select(i => ((int)MathF.Round(Convert.ToInt32(hex.Substring(2 * i, 2), 16) * (1f - amount) + with * amount)).ToString("X2")));

        /// <param name="built">Lo que ya está colocado: nada lo atraviesa.</param>
        public List<Placement> Scatter(List<Placement> built)
        {
            var all = new List<Placement>();
            if (trees.Count > 0 && density.Trees > 0f)
            {
                all.AddRange(Grid(7f, NearForest, 0, Tree));
                // De lejos basta con menos árboles, más grandes.
                all.AddRange(Grid(15f, Forest, 1, (spot, random) => spot.Distance < NearForest ? null : Tree(spot, random) is Placement tree ? tree with { Scale = tree.Scale * 1.35f } : null));
            }
            all.AddRange(Grid(5f, Undergrowth, 2, Undergrowths));
            all.AddRange(Grid(6f, NearForest, 3, Rock));
            return all.Where(p => !built.Any(b => Vector3.Distance(b.Position, p.Position) < b.Piece.Radius * b.Scale + p.Piece.Radius * p.Scale)).ToList();
        }

        /// <summary>Un sitio posible por celda, al azar dentro de ella.</summary>
        private IEnumerable<Placement> Grid(float cell, float until, int layer, Func<Spot, Func<int, float>, Placement?> choose)
        {
            (Vector2 min, Vector2 max) = relief.Around(until);
            int columns = (int)((max.X - min.X) / cell), rows = (int)((max.Y - min.Y) / cell);
            var found = new Placement?[columns * rows];
            Parallel.For(0, found.Length, i =>
            {
                int column = i % columns, row = i / columns;
                float Random(int what) => noise.Random(column, row, layer * 16 + what);
                Vector2 at = min + new Vector2(column + Random(0), row + Random(1)) * cell;
                if (relief.SpotAt(at, until) is Spot spot) found[i] = choose(spot, Random);
            });
            return found.Where(p => p.HasValue).Select(p => p.Value);
        }

        private Placement? Tree(Spot spot, Func<int, float> random)
        {
            Vector3 p = spot.Position;
            if (spot.Slope > 0.6f || spot.Distance < roadHalfWidth + TreeGap + spot.Outside * OutsideGap) return null;
            // Bosquetes y claros; en los claros queda algún árbol suelto.
            float wood = Math.Clamp(0.35f + 2.2f * noise.At(p.X / 130f, p.Z / 130f, 100), 0.05f, 0.85f) * (1f - spot.Slope);
            if (random(2) > wood * density.Trees) return null;
            // Cada bosquete, sobre todo de una especie; los cipreses, más escasos.
            Piece[] kind = trees.OrderByDescending(t => noise.At(p.X / 170f, p.Z / 170f, 110 + Array.IndexOf(Trees, t.Key))
                + 0.35f * random(8 + Array.IndexOf(Trees, t.Key)) - (t.Key == "cypress" ? 0.3f : 0f)).First().Value;
            return Place(kind, spot, random, 0.8f + 0.5f * random(6));
        }

        private Placement? Undergrowths(Spot spot, Func<int, float> random)
        {
            float fromRoad = spot.Distance - roadHalfWidth, chance = random(2) / density.Bushes;
            if (spot.Slope > 0.7f) return null;
            if (chance < 0.10f) return fromRoad > 2.5f ? Place(bushes, spot, random, 0.7f + 0.6f * random(6)) : null;
            return chance < 0.5f && fromRoad > 0.9f ? Place(tufts, spot, random, 0.7f + 0.7f * random(6)) : null;
        }

        private Placement? Rock(Spot spot, Func<int, float> random)
        {
            float fromRoad = spot.Distance - roadHalfWidth, chance = random(2) / density.Rocks;
            float steep = Math.Clamp((spot.Slope - 0.3f) / 0.4f, 0f, 1f);
            if (chance < 0.006f + 0.07f * steep) return fromRoad > 3.5f ? Place(rocks, spot, random, 0.6f + 0.9f * random(6) * random(7)) : null;
            return chance < 0.03f + 0.25f * steep && fromRoad > 1.2f && spot.Distance < 70f ? Place(stones, spot, random, 0.6f + random(6)) : null;
        }

        private Placement? Place(Piece[] variants, Spot spot, Func<int, float> random, float scale)
        {
            Piece piece = variants[(int)(random(4) * 0.999f * variants.Length)];
            // Ni las copas asoman por encima de la calzada.
            if (spot.Distance < roadHalfWidth + piece.Radius * scale + 0.1f) return null;
            // En cuesta, algo hundido, para que no asome la base por abajo.
            Vector3 position = spot.Position - new Vector3(0f, 0.05f + spot.Slope * MathF.Max(piece.SolidRadius, 0.2f) * scale, 0f);
            return new Placement(piece, position, random(5) * 2f * MathF.PI, scale, piece.SolidRadius > 0f && spot.Distance < SolidUntil);
        }
    }
}
