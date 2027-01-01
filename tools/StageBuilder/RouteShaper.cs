using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>
    /// Convierte un recorrido en una línea central que se puede correr. Trabaja con cuánto gira y cuánto
    /// sube la carretera en cada paso, no con posiciones: así puede abrir una horquilla repartiendo su
    /// giro. A cambio, el tramo se separa poco a poco del mapa; conserva la forma, no las coordenadas.
    /// </summary>
    internal static class RouteShaper
    {
        /// <summary>En el juego, las curvas más cerradas tienen entre 8 y 17 m de radio.</summary>
        public const float MinRadius = 14f;
        /// <summary>En el juego, solo el 1 % más empinado de un tramo pasa de un 10-26 %.</summary>
        public const float MaxSlope = 0.18f;
        /// <summary>Altura del punto más bajo: por debajo de 0, el juego da por hundido al coche.</summary>
        private const float LowestRoad = 5f;
        /// <summary>Cuánto se suavizan, en metros, el trazado, los giros, las alturas y las rampas.</summary>
        private const float PathBlur = 6f, TurnBlur = 4f, HeightBlur = 60f, SlopeBlur = 10f;

        public static Centerline Shape(Gpx gpx, float fromKm, float toKm, float heightScale, List<string> notes)
        {
            List<Vector3> path = Resample(Crop(gpx.Points, fromKm * 1000f, toKm * 1000f));
            float[] x = Blur(path.Select(p => p.X).ToArray(), PathBlur), z = Blur(path.Select(p => p.Z).ToArray(), PathBlur);
            path = Resample(path.Select((p, i) => new Vector3(x[i], p.Y, z[i])).ToList());

            var headings = new float[path.Count - 1];
            for (int i = 0; i < headings.Length; i++) headings[i] = MathF.Atan2(path[i + 1].X - path[i].X, path[i + 1].Z - path[i].Z);
            var turns = new float[headings.Length];
            for (int i = 1; i < turns.Length; i++) turns[i] = MathF.IEEERemainder(headings[i] - headings[i - 1], 2f * MathF.PI);
            turns = Blur(turns, TurnBlur);
            Limit(turns, Centerline.Step / MinRadius, "curva abierta a " + MinRadius + " m de radio", "gira demasiado", notes);

            float[] heights = Blur(path.Select(p => p.Y * heightScale).ToArray(), HeightBlur);
            var climbs = new float[heights.Length - 1];
            for (int i = 0; i < climbs.Length; i++) climbs[i] = heights[i + 1] - heights[i];
            climbs = Blur(climbs, SlopeBlur);
            Limit(climbs, Centerline.Step * MaxSlope, $"rampa rebajada al {MaxSlope * 100f:F0} %", "sube o baja demasiado (prueba con --height)", notes);

            var road = new float[climbs.Length + 1];
            for (int i = 0; i < climbs.Length; i++) road[i + 1] = road[i] + climbs[i];
            float lowest = road.Min();
            return new Centerline().Path(headings[0], turns).Heights(s => road[Math.Min((int)MathF.Round(s / Centerline.Step), road.Length - 1)] - lowest + LowestRoad);
        }

        private static List<Vector3> Crop(List<Vector3> points, float from, float to)
        {
            var result = new List<Vector3>();
            float distance = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) distance += Gpx.Flat(points[i - 1], points[i]);
                if (distance >= from && distance <= to) result.Add(points[i]);
            }
            if (result.Count < 2) throw new RouteException($"no queda recorrido: el GPX mide {distance / 1000f:F1} km");
            return result;
        }

        /// <summary>Reparte los puntos a la distancia de la línea central.</summary>
        private static List<Vector3> Resample(List<Vector3> points)
        {
            var result = new List<Vector3> { points[0] };
            float next = Centerline.Step, distance = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                float length = Gpx.Flat(points[i - 1], points[i]);
                for (; next <= distance + length; next += Centerline.Step) result.Add(Vector3.Lerp(points[i - 1], points[i], (next - distance) / length));
                distance += length;
            }
            return result;
        }

        /// <summary>Media ponderada con los vecinos (campana de Gauss).</summary>
        private static float[] Blur(float[] values, float meters)
        {
            float sigma = meters / Centerline.Step;
            int reach = (int)MathF.Ceiling(sigma * 3f);
            var result = new float[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                // En los extremos, una ventana más corta pero igual por los dos lados: no los desplaza.
                int near = Math.Min(reach, Math.Min(i, values.Length - 1 - i));
                float sum = 0f, weights = 0f;
                for (int j = -near; j <= near; j++)
                {
                    float weight = MathF.Exp(-j * j / (2f * sigma * sigma));
                    sum += values[i + j] * weight;
                    weights += weight;
                }
                result[i] = sum / weights;
            }
            return result;
        }

        /// <summary>Ningún valor pasa del límite: lo que sobra se reparte entre los vecinos, y la suma no cambia.</summary>
        private static void Limit(float[] values, float limit, string change, string impossible, List<string> notes)
        {
            const int join = 15;
            for (int i = 0, last = -join; i < values.Length; i++)
            {
                if (MathF.Abs(values[i]) <= limit) continue;
                if (i - last >= join) notes.Add($"km {i * Centerline.Step / 1000f:F2}: {change}");
                last = i;
            }
            for (int pass = 0; pass < 20000; pass++)
            {
                bool changed = false;
                for (int i = 0; i < values.Length; i++)
                {
                    float extra = values[i] - Math.Clamp(values[i], -limit, limit);
                    if (MathF.Abs(extra) < limit * 0.001f) continue;
                    values[i] -= extra;
                    values[Math.Max(i - 1, 0)] += extra / 2f;
                    values[Math.Min(i + 1, values.Length - 1)] += extra / 2f;
                    changed = true;
                }
                if (!changed) return;
            }
            int worst = Enumerable.Range(0, values.Length).OrderByDescending(i => MathF.Abs(values[i])).First();
            throw new RouteException($"cerca del km {worst * Centerline.Step / 1000f:F1} la carretera {impossible}");
        }
    }
}
