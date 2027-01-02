using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;

namespace StageBuilder
{
    /// <summary>
    /// Paleta del terreno, en una imagen pequeña: de izquierda a derecha, de llano a escarpado (hierba,
    /// tierra y roca); de abajo arriba, del borde de la carretera al campo. El juego funde los colores
    /// entre los vértices.
    /// </summary>
    internal sealed class GroundTexture
    {
        public const string Name = "ground";
        private const int Size = 64;
        /// <summary>Pendientes en las que acaba la hierba, y empieza y acaba la mezcla de tierra y roca.</summary>
        private const float GrassEnd = 0.3f, EarthAt = 0.55f, RockAt = 0.85f, Steepest = 1f;
        /// <summary>Parte baja de la imagen, para el borde de la calzada.</summary>
        private const float Verge = 0.25f;

        private readonly Vector3 grass, earth, rock;

        public GroundTexture(Vector3 grass, Vector3 earth, Vector3 rock)
        {
            this.grass = grass;
            this.earth = earth;
            this.rock = rock;
        }

        /// <summary>Coordenadas de un punto según su pendiente, sus manchas (de -1 a 1) y los metros hasta la calzada.</summary>
        public static Vector2 At(float slope, float patches, float fromRoad)
        {
            float field = Math.Clamp(0.5f + patches * 0.8f, 0f, 1f), near = Math.Clamp(fromRoad / 2f, 0f, 1f);
            return new Vector2(Edge(slope + patches * 0.12f), Edge(near * (Verge + (1f - Verge) * field)));
        }

        /// <summary>El centro del primer o del último píxel, como mucho.</summary>
        private static float Edge(float value) => Math.Clamp(value, 0.5f / Size, 1f - 0.5f / Size);

        private Vector3 Color(float u, float v)
        {
            float slope = u * Steepest;
            Vector3 color = slope < EarthAt
                ? Vector3.Lerp(grass, earth, Smooth((slope - GrassEnd) / (EarthAt - GrassEnd)))
                : Vector3.Lerp(earth, rock, Smooth((slope - EarthAt) / (RockAt - EarthAt)));
            // Las manchas del campo: más oscuras o más claras.
            color *= 0.88f + 0.24f * Math.Clamp((v - Verge) / (1f - Verge), 0f, 1f);
            return Vector3.Lerp(Vector3.Lerp(grass, earth, 0.3f), color, Smooth(v / Verge));
        }

        private static float Smooth(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        public byte[] ToPng()
        {
            using var pixels = new MemoryStream();
            using (var zip = new ZLibStream(pixels, CompressionLevel.Optimal, leaveOpen: true))
            {
                for (int row = 0; row < Size; row++)
                {
                    zip.WriteByte(0); // Fila sin filtro.
                    for (int column = 0; column < Size; column++)
                    {
                        // En un PNG la primera fila es la de arriba; en las coordenadas del juego, la de abajo.
                        Vector3 color = Vector3.Clamp(Color((column + 0.5f) / Size, 1f - (row + 0.5f) / Size), Vector3.Zero, Vector3.One) * 255f;
                        zip.Write(new[] { (byte)MathF.Round(color.X), (byte)MathF.Round(color.Y), (byte)MathF.Round(color.Z) });
                    }
                }
            }
            var header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header, Size);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Size);
            header[8] = 8; // Bits por canal.
            header[9] = 2; // RGB.
            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A });
            Chunk(png, "IHDR", header);
            Chunk(png, "IDAT", pixels.ToArray());
            Chunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }

        private static void Chunk(Stream png, string type, byte[] data)
        {
            byte[] body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            uint crc = uint.MaxValue;
            foreach (byte b in body)
            {
                crc ^= b;
                for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
            }
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            png.Write(number);
        }
    }
}
