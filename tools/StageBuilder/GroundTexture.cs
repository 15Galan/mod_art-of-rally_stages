using System;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>
    /// Paleta del terreno, en una imagen pequeña: de izquierda a derecha, de llano a escarpado (hierba,
    /// tierra y roca); de abajo arriba, de las manchas oscuras a las claras. El juego funde los colores
    /// entre los vértices.
    /// </summary>
    internal sealed class GroundTexture
    {
        public const string Name = "ground";
        private const int Size = 64;
        /// <summary>Pendientes en las que acaba la hierba, y empieza y acaba la mezcla de tierra y roca.</summary>
        private const float GrassEnd = 0.3f, EarthAt = 0.55f, RockAt = 0.85f, Steepest = 1f;

        private readonly Vector3 grass, earth, rock;

        public GroundTexture(Vector3 grass, Vector3 earth, Vector3 rock)
        {
            this.grass = grass;
            this.earth = earth;
            this.rock = rock;
        }

        /// <summary>Coordenadas de un punto según su pendiente y sus manchas (de -1 a 1).</summary>
        public static Vector2 At(float slope, float patches) =>
            new Vector2(Edge(slope + patches * 0.12f), Edge(0.5f + patches * 0.8f));

        /// <summary>El centro del primer o del último píxel, como mucho.</summary>
        private static float Edge(float value) => Math.Clamp(value, 0.5f / Size, 1f - 0.5f / Size);

        private Vector3 Color(float u, float v)
        {
            float slope = u * Steepest;
            Vector3 color = slope < EarthAt
                ? Vector3.Lerp(grass, earth, Smooth((slope - GrassEnd) / (EarthAt - GrassEnd)))
                : Vector3.Lerp(earth, rock, Smooth((slope - EarthAt) / (RockAt - EarthAt)));
            return color * (0.88f + 0.24f * v);
        }

        private static float Smooth(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        public byte[] ToPng() => Png.Write(Size, Color);
    }
}
