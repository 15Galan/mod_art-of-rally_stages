using System.Collections.Generic;
using System.Numerics;

namespace StageBuilder
{
    /// <summary>Malla con sus normales y coordenadas de textura.</summary>
    internal sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>
        /// Añade una banda a lo largo de la línea central. El perfil va de izquierda a derecha: a qué
        /// distancia del eje está cada punto y a qué altura (sobre la calzada o, si es absoluta, del suelo).
        /// </summary>
        public MeshData Strip(Centerline line, params (float Offset, float Height, bool Absolute)[] profile)
        {
            int first = Vertices.Count, columns = profile.Length;
            float left = profile[0].Offset, width = profile[columns - 1].Offset - left;
            for (int row = 0; row < line.Points.Count; row++)
            {
                Vector3 center = line.Points[row], right = Centerline.Right(line.Headings[row]);
                foreach (var (offset, height, absolute) in profile)
                {
                    Vector3 v = center + right * offset;
                    v.Y = absolute ? height : center.Y + height;
                    Vertices.Add(v);
                    Uvs.Add(new Vector2((offset - left) / width, row * Centerline.Step / width));
                }
            }
            for (int row = 0; row < line.Points.Count - 1; row++)
            {
                for (int column = 0; column < columns - 1; column++)
                {
                    int a = first + row * columns + column, b = a + columns;
                    Triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            return this;
        }

        /// <summary>Añade un rectángulo horizontal.</summary>
        public MeshData Plane(Vector2 min, Vector2 max, float height)
        {
            int a = Vertices.Count;
            foreach (var (u, v) in new[] { (0, 0), (0, 1), (1, 0), (1, 1) })
            {
                Vertices.Add(new Vector3(u == 0 ? min.X : max.X, height, v == 0 ? min.Y : max.Y));
                Uvs.Add(new Vector2(u, v));
            }
            Triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            return this;
        }

        public Vector3 FaceNormal(int triangle)
        {
            Vector3 a = Vertices[Triangles[triangle]], b = Vertices[Triangles[triangle + 1]], c = Vertices[Triangles[triangle + 2]];
            return Vector3.Cross(b - a, c - a);
        }

        /// <summary>Normales que se usan en lugar de las de sus caras, si las hay.</summary>
        public Vector3[] Light;

        /// <summary>Normal de cada vértice: la media de sus caras, según su tamaño.</summary>
        public Vector3[] Normals()
        {
            if (Light != null) return Light;
            var normals = new Vector3[Vertices.Count];
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                Vector3 face = FaceNormal(t);
                for (int i = 0; i < 3; i++) normals[Triangles[t + i]] += face;
            }
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.Normalize(normals[i]);
            return normals;
        }
    }
}
