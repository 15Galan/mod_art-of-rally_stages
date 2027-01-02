using System;
using System.Collections.Generic;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>Lo que se puede colocar en un tramo: su malla, otra más simple para verla de lejos y con qué choca el coche.</summary>
    internal sealed class Piece
    {
        public string Name;
        public MeshData Near;
        /// <summary>Opcional: sin ella, la pieza desaparece a <see cref="NearUntil"/> metros.</summary>
        public MeshData Far;
        public float NearUntil = 140f;
        /// <summary>Lo que ocupa desde su centro, a tamaño 1, y su altura.</summary>
        public float Radius, Height;
        /// <summary>Choque: un cilindro vertical de punta redonda. Radio 0: se atraviesa.</summary>
        public float SolidRadius, SolidHeight;
        /// <summary>Otro choque posible: una caja, que también baja otro tanto bajo el suelo.</summary>
        public Vector3? SolidBox;
        /// <summary>Pieza suelta: sale despedida si la golpea el coche. Son las cajas con las que choca, desde su base.</summary>
        public (Vector3 Center, Vector3 Size)[] Loose;
    }

    /// <summary>Una pieza en su sitio.</summary>
    internal readonly record struct Placement(Piece Piece, Vector3 Position, float Heading, float Scale, bool Solid, float Pitch = 0f);

    /// <summary>Colores del decorado: una imagen de cuadros lisos, y cada cara de una malla usa uno.</summary>
    internal sealed class Swatches
    {
        public const string Name = "scenery";
        private const int Side = 8, Pixels = 8;
        private readonly List<Vector3> colors = new List<Vector3>();

        public int Add(string hex)
        {
            int rgb = Convert.ToInt32(hex, 16);
            colors.Add(new Vector3(rgb >> 16, rgb >> 8 & 255, rgb & 255) / 255f);
            if (colors.Count > Side * Side) throw new InvalidOperationException("no caben más colores");
            return colors.Count - 1;
        }

        public static Vector2 At(int color) => new Vector2((color % Side + 0.5f) / Side, (color / Side + 0.5f) / Side);

        public byte[] ToPng() => Png.Write(Side * Pixels, (u, v) =>
        {
            int color = (int)(v * Side) * Side + (int)(u * Side);
            return color < colors.Count ? colors[color] : Vector3.One;
        });
    }

    /// <summary>Construye mallas de pocos polígonos, con cada cara plana y de un color.</summary>
    internal sealed class Shape
    {
        private readonly Noise noise;
        private int shaken;
        public readonly MeshData Mesh = new MeshData();

        public Shape(string seed) => noise = new Noise(seed);

        private float Shake(float amount) => (noise.Random(shaken++, 0, 0) * 2f - 1f) * amount;

        /// <summary>Cara de un color; si mira hacia abajo, del otro.</summary>
        private void Face(Vector3 a, Vector3 b, Vector3 c, int color, int shade)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            Vector2 uv = Swatches.At(normal.Y >= 0f ? color : shade);
            int first = Mesh.Vertices.Count;
            Mesh.Vertices.AddRange(new[] { a, b, c });
            Mesh.Uvs.AddRange(new[] { uv, uv, uv });
            Mesh.Triangles.AddRange(new[] { first, first + 1, first + 2 });
        }

        /// <summary>Tronco de cono vertical, abierto por abajo; con radio 0 arriba, un cono.</summary>
        public Shape Cone(Vector3 bottom, float radius, float top, float height, int sides, int color, int shade, float shake = 0f, bool closed = false)
        {
            Vector3 up = bottom + new Vector3(0f, height, 0f);
            var low = new Vector3[sides];
            var high = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + Shake(shake)) * 2f * MathF.PI / sides;
                var out_ = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
                low[i] = bottom + out_ * radius * (1f + Shake(shake)) + new Vector3(0f, Shake(shake) * radius * 0.5f, 0f);
                high[i] = up + out_ * top;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(low[i], low[j], high[i], color, shade);
                if (top > 0f) Face(high[i], low[j], high[j], color, shade);
                if (closed) Face(bottom, low[j], low[i], shade, shade);
            }
            return this;
        }

        public Shape Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int color)
        {
            bool right = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
            Face(a, right ? b : c, right ? c : b, color, color);
            if (c != d) Face(a, right ? c : d, right ? d : c, color, color);
            return this;
        }

        /// <summary>Caja, con otro color en dos de sus lados.</summary>
        public Shape Box(Vector3 center, Vector3 size, int color, int shade)
        {
            Vector3 x = new Vector3(size.X / 2f, 0f, 0f), y = new Vector3(0f, size.Y / 2f, 0f), z = new Vector3(0f, 0f, size.Z / 2f);
            void Side(Vector3 out_, Vector3 u, Vector3 v, int paint) =>
                Quad(center + out_ - u - v, center + out_ + u - v, center + out_ + u + v, center + out_ - u + v, out_, paint);
            Side(y, x, z, color);
            Side(z, x, y, color);
            Side(-z, x, y, color);
            Side(x, z, y, shade);
            Side(-x, z, y, shade);
            return this;
        }

        /// <summary>Tejado a dos aguas, con la cumbrera a lo largo de X.</summary>
        public Shape Roof(Vector3 bottom, Vector3 size, int color, int shade, int gable)
        {
            float x = size.X / 2f, z = size.Z / 2f;
            Vector3 P(float a, float b, float c) => bottom + new Vector3(a, b, c);
            Quad(P(-x, 0f, z), P(x, 0f, z), P(x, size.Y, 0f), P(-x, size.Y, 0f), new Vector3(0f, 1f, 1f), color);
            Quad(P(-x, 0f, -z), P(x, 0f, -z), P(x, size.Y, 0f), P(-x, size.Y, 0f), new Vector3(0f, 1f, -1f), color);
            Quad(P(-x, 0f, -z), P(x, 0f, -z), P(x, 0f, z), P(-x, 0f, z), new Vector3(0f, -1f, 0f), shade);
            foreach (float side in new[] { -x, x }) Quad(P(side, 0f, -z), P(side, 0f, z), P(side, size.Y, 0f), P(side, size.Y, 0f), new Vector3(side, 0f, 0f), gable);
            return this;
        }

        /// <summary>Bola irregular de 20 caras.</summary>
        public Shape Blob(Vector3 center, Vector3 size, int color, int shade, float shake)
        {
            var points = new Vector3[12];
            points[0] = new Vector3(0f, 1f, 0f);
            points[11] = new Vector3(0f, -1f, 0f);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 2f * MathF.PI / 5f, half = angle + MathF.PI / 5f;
                points[1 + i] = new Vector3(0.894f * MathF.Sin(angle), 0.447f, 0.894f * MathF.Cos(angle));
                points[6 + i] = new Vector3(0.894f * MathF.Sin(half), -0.447f, 0.894f * MathF.Cos(half));
            }
            for (int i = 0; i < points.Length; i++) points[i] = center + points[i] * size * (1f + Shake(shake));
            for (int i = 0; i < 5; i++)
            {
                int j = (i + 1) % 5;
                Face(points[0], points[1 + i], points[1 + j], color, shade);
                Face(points[1 + i], points[6 + i], points[1 + j], color, shade);
                Face(points[1 + j], points[6 + i], points[6 + j], shade, shade);
                Face(points[11], points[6 + j], points[6 + i], shade, shade);
            }
            return this;
        }
    }
}
