using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;

namespace StageBuilder
{
    /// <summary>Imágenes PNG cuadradas, sin transparencia.</summary>
    internal static class Png
    {
        /// <summary>El color de cada punto sale de sus coordenadas de textura: de 0 a 1, desde abajo a la izquierda.</summary>
        public static byte[] Write(int size, Func<float, float, Vector3> colorAt)
        {
            using var pixels = new MemoryStream();
            using (var zip = new ZLibStream(pixels, CompressionLevel.Optimal, leaveOpen: true))
            {
                for (int row = 0; row < size; row++)
                {
                    zip.WriteByte(0); // Fila sin filtro.
                    for (int column = 0; column < size; column++)
                    {
                        // En un PNG la primera fila es la de arriba; en las coordenadas del juego, la de abajo.
                        Vector3 color = Vector3.Clamp(colorAt((column + 0.5f) / size, 1f - (row + 0.5f) / size), Vector3.Zero, Vector3.One) * 255f;
                        zip.Write(new[] { (byte)MathF.Round(color.X), (byte)MathF.Round(color.Y), (byte)MathF.Round(color.Z) });
                    }
                }
            }
            var header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header, size);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), size);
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
