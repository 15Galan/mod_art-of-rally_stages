using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;

namespace StageBuilder
{
    /// <summary>Un fallo que puede arreglar quien usa la herramienta: se enseña solo el mensaje.</summary>
    internal sealed class RouteException : Exception
    {
        public RouteException(string message) : base(message) { }
    }

    /// <summary>Recorrido de un GPX, en metros: X al este, Y la altura, Z al norte.</summary>
    internal sealed class Gpx
    {
        /// <summary>Los puntos más juntos son ruido de una grabación; los más separados, un corte.</summary>
        private const float MinGap = 3f, MaxGap = 1000f;
        private const double EarthRadius = 6371000;

        public string Name { get; private set; }
        public bool HasHeights { get; private set; }
        public readonly List<Vector3> Points = new List<Vector3>();

        public static Gpx Read(string file)
        {
            XDocument document;
            try { document = XDocument.Load(file); }
            catch (Exception ex) when (ex is IOException || ex is XmlException) { throw new RouteException($"no se puede leer {file}: {ex.Message}"); }

            // Una grabación trae un «track»; un recorrido planificado, a veces solo una «route».
            XElement route = Named(document, "trk").FirstOrDefault() ?? Named(document, "rte").FirstOrDefault();
            List<XElement> points = route == null ? new List<XElement>() : Named(route, route.Name.LocalName + "pt").ToList();
            if (points.Count < 2) throw new RouteException($"{file} no tiene ningún recorrido");

            var gpx = new Gpx
            {
                Name = route.Elements().FirstOrDefault(e => e.Name.LocalName == "name")?.Value.Trim(),
                HasHeights = points.All(p => Named(p, "ele").Any())
            };
            double latitude = Number(points[0].Attribute("lat")?.Value), longitude = Number(points[0].Attribute("lon")?.Value);
            double scale = Math.PI / 180 * EarthRadius, narrowing = Math.Cos(latitude * Math.PI / 180);
            foreach (XElement p in points)
            {
                var point = new Vector3(
                    (float)((Number(p.Attribute("lon")?.Value) - longitude) * scale * narrowing),
                    gpx.HasHeights ? (float)Number(Named(p, "ele").First().Value) : 0f,
                    (float)((Number(p.Attribute("lat")?.Value) - latitude) * scale));
                float gap = gpx.Points.Count == 0 ? MinGap : Flat(gpx.Points[^1], point);
                if (gap > MaxGap) throw new RouteException($"el recorrido tiene un corte de {gap:F0} m después del punto {gpx.Points.Count}");
                if (gap >= MinGap) gpx.Points.Add(point);
            }
            return gpx;
        }

        /// <summary>Distancia en el plano, sin contar las alturas.</summary>
        public static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

        private static IEnumerable<XElement> Named(XContainer parent, string name) => parent.Descendants().Where(e => e.Name.LocalName == name);

        private static double Number(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                ? number : throw new RouteException($"«{value}» no es un número válido en el GPX");
    }
}
