using System;

namespace StageBuilder
{
    /// <summary>Ruido de Perlin: ondas suaves e irregulares, siempre las mismas para la misma semilla.</summary>
    internal sealed class Noise
    {
        private readonly uint seed;

        /// <summary>La semilla sale de un texto: string.GetHashCode cambia en cada ejecución.</summary>
        public Noise(string text)
        {
            seed = 2166136261;
            foreach (char c in text) seed = (seed ^ c) * 16777619;
        }

        /// <summary>Entre -1 y 1 (casi siempre, entre -0,5 y 0,5); cada capa es un ruido distinto.</summary>
        public float At(float x, float y, int layer)
        {
            int column = (int)MathF.Floor(x), row = (int)MathF.Floor(y);
            float u = x - column, v = y - row, s = Fade(u), t = Fade(v);
            float low = Lerp(Corner(column, row, u, v, layer), Corner(column + 1, row, u - 1f, v, layer), s);
            float high = Lerp(Corner(column, row + 1, u, v - 1f, layer), Corner(column + 1, row + 1, u - 1f, v - 1f, layer), s);
            return Lerp(low, high, t) * 1.4f;
        }

        /// <summary>Número al azar entre 0 y 1, siempre el mismo para las mismas coordenadas y capa.</summary>
        public float Random(int column, int row, int layer) => Hash(column, row, layer) / 4294967296f;

        private float Corner(int column, int row, float x, float y, int layer)
        {
            float angle = Hash(column, row, layer) * (2f * MathF.PI / uint.MaxValue);
            return MathF.Cos(angle) * x + MathF.Sin(angle) * y;
        }

        private uint Hash(int column, int row, int layer)
        {
            uint hash = seed ^ (uint)column * 374761393 ^ (uint)row * 668265263 ^ (uint)layer * 2246822519;
            hash = (hash ^ hash >> 15) * 2246822519;
            hash = (hash ^ hash >> 13) * 3266489917;
            return hash ^ hash >> 16;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
