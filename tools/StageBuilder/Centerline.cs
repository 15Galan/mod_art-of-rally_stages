using System;
using System.Collections.Generic;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>
    /// Línea central de la carretera, con un punto cada <see cref="Step"/> metros. Usa los ejes de
    /// Unity: X a la derecha, Y hacia arriba, Z hacia delante; el rumbo crece al girar a la derecha.
    /// </summary>
    internal sealed class Centerline
    {
        public const float Step = 2f;

        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<float> Headings = new List<float>();

        public float Length => (Points.Count - 1) * Step;

        /// <summary>Recta de <paramref name="length"/> metros.</summary>
        public Centerline Straight(float length) => Add(length, 0f);

        /// <summary>Curva de <paramref name="radius"/> metros; grados positivos, a la derecha.</summary>
        public Centerline Turn(float radius, float degrees)
        {
            float angle = degrees * MathF.PI / 180f;
            return Add(radius * MathF.Abs(angle), angle);
        }

        /// <summary>Sigue una lista de giros, uno por paso, en radianes.</summary>
        public Centerline Path(float heading, IEnumerable<float> turns)
        {
            Points.Add(Vector3.Zero);
            Headings.Add(heading);
            foreach (float turn in turns) Add(Step, turn);
            return this;
        }

        private Centerline Add(float length, float angle)
        {
            if (Points.Count == 0) { Points.Add(Vector3.Zero); Headings.Add(0f); }
            int steps = Math.Max(1, (int)MathF.Round(length / Step));
            for (int i = 0; i < steps; i++)
            {
                float heading = Headings[^1], next = heading + angle / steps;
                Points.Add(Points[^1] + Forward((heading + next) / 2f) * Step);
                Headings.Add(next);
            }
            return this;
        }

        /// <summary>Pone las alturas según la distancia recorrida.</summary>
        public Centerline Heights(Func<float, float> height)
        {
            for (int i = 0; i < Points.Count; i++)
                Points[i] = new Vector3(Points[i].X, height(i * Step), Points[i].Z);
            return this;
        }

        public int IndexAt(float distance) => Math.Clamp((int)MathF.Round(distance / Step), 0, Points.Count - 1);

        public static Vector3 Forward(float heading) => new Vector3(MathF.Sin(heading), 0f, MathF.Cos(heading));
        public static Vector3 Right(float heading) => new Vector3(MathF.Cos(heading), 0f, -MathF.Sin(heading));
    }
}
