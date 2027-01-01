using System;
using System.Linq;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>Tramo mínimo, sin decorado, para probar el cargador en el juego.</summary>
    internal static class TestStage
    {
        /// <summary>Las carreteras del juego miden entre 8 y 13 m; lo más habitual es 11,5.</summary>
        private const float RoadHalfWidth = 5.75f;
        /// <summary>Distancias al eje a las que empieza a caer el talud y a las que llega al llano.</summary>
        private const float SlopeStart = RoadHalfWidth + 3f, SlopeEnd = 30f;
        /// <summary>Altura del llano. Por encima de 0: sin agua, el juego da por hundido al coche que baje de ahí.</summary>
        private const float Ground = 2f;

        public static Stage Create() => Create("tramo de prueba", "Carretera sin decorado para probar el mod.", "gravel",
            new Vector3(0.42f, 0.52f, 0.25f), new Vector3(0.50f, 0.58f, 0.30f));

        /// <summary>El mismo trazado, con otro nombre, otro firme y otros colores de terreno.</summary>
        public static Stage Create(string name, string description, string surface, Vector3 slopeColor, Vector3 groundColor)
        {
            var line = new Centerline()
                .Straight(220).Turn(60, -90).Straight(120).Turn(50, 120).Straight(100)
                .Turn(90, -70).Straight(150).Turn(45, 90).Straight(220)
                .Heights(s => Ground + 4f - 2.5f * MathF.Cos(s * 2f * MathF.PI / 300f));

            var stage = new Stage
            {
                Name = name, Description = description, Author = "Galán",
                Surface = surface, Line = line,
                Road = new MeshData().Strip(line,
                    (-RoadHalfWidth, 0f, false), (0f, 0.05f, false), (RoadHalfWidth, 0f, false))
            };
            // Los bordes del terreno se meten bajo la calzada y bajo el llano, para que no queden rendijas.
            var slopes = new MeshData()
                .Strip(line, (-SlopeEnd, Ground - 0.5f, true), (-SlopeStart, -0.3f, false), (-RoadHalfWidth + 0.2f, -0.05f, false))
                .Strip(line, (RoadHalfWidth - 0.2f, -0.05f, false), (SlopeStart, -0.3f, false), (SlopeEnd, Ground - 0.5f, true));
            stage.Terrains.Add((slopes, slopeColor));

            const float margin = 300f;
            var min = new Vector2(line.Points.Min(p => p.X) - margin, line.Points.Min(p => p.Z) - margin);
            var max = new Vector2(line.Points.Max(p => p.X) + margin, line.Points.Max(p => p.Z) + margin);
            stage.Terrains.Add((new MeshData().Plane(min, max, Ground), groundColor));
            return stage;
        }
    }
}
