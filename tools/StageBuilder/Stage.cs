using System;
using System.Collections.Generic;
using System.Numerics;

namespace StageBuilder
{
    internal readonly record struct Pose(Vector3 Position, Quaternion Rotation);

    /// <summary>Un tramo completo, listo para escribirlo con <see cref="StageFolder"/>.</summary>
    internal sealed class Stage
    {
        /// <summary>Distancia de cada extremo de la carretera al coche y a la puerta de salida.</summary>
        private const float SpawnAt = 75f, GateAt = 90f;
        /// <summary>El juego recoloca el coche a 17 m del punto de paso más cercano.</summary>
        private const float WaypointSpacing = 10f;
        /// <summary>Cámaras de la presentación: el juego las busca por estos nombres.</summary>
        private static readonly string[] CameraNames =
            { "InitialCinematicCamera", "DollyCamera1", "DollyCamera2", "DollyCamera3", "DollyCamera4", "DollyCamera5" };

        public string Name, Description, Author, Surface;
        /// <summary>Claves "ambience" y "ambienceByWeather" de la ficha (opcionales).</summary>
        public object Ambience, AmbienceByWeather;
        public Centerline Line;
        public MeshData Road;
        public float RoadHalfWidth;
        /// <summary>Terrenos, cada uno de un color o, sin él, con los de <see cref="Ground"/>.</summary>
        public readonly List<(MeshData Mesh, Vector3? Color)> Terrains = new List<(MeshData, Vector3?)>();
        public GroundTexture Ground;
        /// <summary>Decorado, con los colores de <see cref="Colors"/>.</summary>
        public readonly List<Placement> Scenery = new List<Placement>();
        public Swatches Colors;
        /// <summary>Terreno en rejilla, si lo tiene: se comprueba que no tape la carretera.</summary>
        public Relief Relief;
        /// <summary>Lo que se pueden acercar dos partes de la carretera.</summary>
        public float BranchGap = 60f;

        public float Kilometers => (Line.Length - 2 * GateAt) / 1000f;

        public Pose Start => At(SpawnAt, 0.3f);
        public Pose End => At(Line.Length - SpawnAt, 0.3f, MathF.PI);
        public Pose StartGate => At(GateAt, 0f);
        public Pose EndGate => At(Line.Length - GateAt, 0f);

        public IEnumerable<Vector3> Waypoints()
        {
            int count = (int)MathF.Ceiling(Line.Length / WaypointSpacing);
            for (int i = 0; i <= count; i++) yield return Line.Points[Line.IndexAt(Line.Length * i / count)];
        }

        public IEnumerable<(string Name, Pose Pose)> Cameras()
        {
            for (int i = 0; i < CameraNames.Length; i++)
            {
                float distance = SpawnAt + (Line.Length - 2 * SpawnAt) * i / CameraNames.Length;
                int near = Line.IndexAt(distance), far = Line.IndexAt(distance + 50f);
                Vector3 position = Line.Points[near] + Centerline.Right(Line.Headings[near]) * 16f + new Vector3(0f, 12f, 0f);
                Vector3 look = Line.Points[far] - position;
                float heading = MathF.Atan2(look.X, look.Z);
                float pitch = -MathF.Atan2(look.Y, MathF.Sqrt(look.X * look.X + look.Z * look.Z));
                yield return (CameraNames[i], new Pose(position, Quaternion.CreateFromYawPitchRoll(heading, pitch, 0f)));
            }
        }

        private Pose At(float distance, float above, float turn = 0f)
        {
            int i = Line.IndexAt(distance);
            return new Pose(Line.Points[i] + new Vector3(0f, above, 0f), Quaternion.CreateFromYawPitchRoll(Line.Headings[i] + turn, 0f, 0f));
        }
    }
}
