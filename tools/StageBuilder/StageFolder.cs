using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Data = SerializationHelper.CustomStageData;
using UColor = UnityEngine.Color;
using UQuaternion = UnityEngine.Quaternion;
using UTransform = UnityEngine.Transform;
using UVector2 = UnityEngine.Vector2;
using UVector3 = UnityEngine.Vector3;

namespace StageBuilder
{
    /// <summary>
    /// Escribe la carpeta de un tramo: la ficha (stage.json), los datos (data.fun) y las mallas
    /// (MeshBlob.fun), estos dos con las clases y el formato del cargador del juego, y la textura del terreno.
    /// </summary>
    internal static class StageFolder
    {
        private const string SheetName = "stage.json";

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static void Write(Stage stage, string folder, bool keepSheet = false)
        {
            Directory.CreateDirectory(folder);
            MeshData[] meshes = stage.Terrains.Select(t => t.Mesh).Prepend(stage.Road).ToArray();
            int surface = (int)Enum.Parse<Data.ROAD_SURFACE>(stage.Surface, ignoreCase: true);

            var road = new SerializationHelper.RoadObject.RoadObjectSerializable
            {
                _mesh = new SerializationHelper.CustomStageMesh(1), _meshTransform = Identity(),
                // Los firmes de PHYSICS_SURFACE llevan los mismos números que los de ROAD_SURFACE.
                _roadSurface = surface, _physicsMaterial = surface
            };
            var terrains = stage.Terrains.Select((t, i) => new SerializationHelper.TerrainObjectSerializable
            {
                _mesh = new SerializationHelper.CustomStageMesh(i + 2), _meshTransform = Identity(),
                _terrainSurface = (int)(t.Color.HasValue ? Data.TerrainTextureType.COLOR : Data.TerrainTextureType.CUSTOM),
                _terrainSurfacePhysics = (int)Data.PHYSICS_SURFACE_Terrain.GRASS,
                _materialData = t.Color is System.Numerics.Vector3 color
                    ? new SerializationHelper.MaterialObjectSerializable { _color = new UColor(color.X, color.Y, color.Z, 1f) }
                    // Sin color: con él, el juego quita la textura.
                    : new SerializationHelper.MaterialObjectSerializable { _textureName = GroundTexture.Name, _useCustomTexture = true, wrapMode = 1, wrapModeU = 1, wrapModeV = 1 }
            }).ToArray();

            var all = meshes.SelectMany(m => m.Vertices).ToArray();
            var min = all.Aggregate(System.Numerics.Vector3.Min);
            var max = all.Aggregate(System.Numerics.Vector3.Max);

            var data = new Data(new[] { road }, terrains, null, new UTransform[0])
            {
                _uniqueMeshIds = Enumerable.Range(1, meshes.Length).ToArray(),
                boundCenter = Convert((min + max) / 2f), boundSize = Convert(max - min),
                _waypointSystem = new SerializationHelper.WaypointSystem(
                    // Radio 1: la distancia normal antes de recolocar el coche.
                    stage.Waypoints().Select(p => new SerializationHelper.WaypointSystem.Waypoint(Convert(p), 1f)).ToArray()),
                _carStartTransform = Convert(stage.Start), _carEndTransform = Convert(stage.End),
                _timingGateStart = Convert(stage.StartGate), _timingGateEnd = Convert(stage.EndGate),
                _dollyCams = stage.Cameras().Select(c => Camera(c.Name, c.Pose)).ToArray(),
                // El cargador recorre esta lista sin comprobar si existe.
                _props = new SerializationHelper.PropObjectSerializable[0]
            };
            var blob = new SerializationHelper.MeshBlobSerializable
            {
                _meshData = meshes.Select((m, i) => new SerializationHelper.CustomStageMesh(i + 1)
                {
                    vertices = m.Vertices.Select(v => new SerializationHelper.LVector3(Convert(v))).ToArray(),
                    normals = m.Normals().Select(v => new SerializationHelper.LVector3(Convert(v))).ToArray(),
                    uvs = m.Uvs.Select(v => new SerializationHelper.LVector2(new UVector2(v.X, v.Y))).ToArray(),
                    triangles = m.Triangles.ToArray()
                }).ToArray()
            };

            Save(Path.Combine(folder, "data.fun"), data);
            Save(Path.Combine(folder, "MeshBlob.fun"), blob);
            if (stage.Ground != null) File.WriteAllBytes(Path.Combine(folder, GroundTexture.Name + ".png"), stage.Ground.ToPng());
            var sheet = (JsonObject)JsonSerializer.SerializeToNode(new
            {
                name = stage.Name, description = stage.Description, author = stage.Author,
                length = Math.Round(stage.Kilometers, 1), surface = stage.Surface,
                ambience = stage.Ambience, ambienceByWeather = stage.AmbienceByWeather
            }, Json);
            if (keepSheet && ReadSheet(folder) is JsonObject old)
            {
                foreach (string key in sheet.Select(p => p.Key).ToArray()) old[key] = sheet[key].DeepClone();
                sheet = old;
            }
            File.WriteAllText(Path.Combine(folder, SheetName), sheet.ToJsonString(Json) + "\n");
        }

        /// <summary>La ficha que ya hay en la carpeta, o null si no hay.</summary>
        public static JsonObject ReadSheet(string folder)
        {
            string file = Path.Combine(folder, SheetName);
            if (!File.Exists(file)) return null;
            try { return JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new JsonException("está vacía"); }
            catch (JsonException ex) { throw new RouteException($"la ficha {file} no es válida: {ex.Message}"); }
        }

        /// <summary>Vuelve a leer la carpeta como lo hace el juego y devuelve sus mallas y vértices.</summary>
        public static (int Meshes, int Vertices) Read(string folder)
        {
            var data = (Data)Load(Path.Combine(folder, "data.fun"));
            var blob = (SerializationHelper.MeshBlobSerializable)Load(Path.Combine(folder, "MeshBlob.fun"));
            if (blob._meshData.Length != data._uniqueMeshIds.Length) throw new InvalidDataException("faltan mallas");
            if (blob._meshData.Any(m => m.triangles.Any(t => t < 0 || t >= m.vertices.Length))) throw new InvalidDataException("triángulos sin vértices");
            return (blob._meshData.Length, blob._meshData.Sum(m => m.vertices.Length));
        }

        private static void Save(string file, object value)
        {
            using FileStream stream = File.Create(file);
            new BinaryFormatter().Serialize(stream, value);
        }

        private static object Load(string file)
        {
            using FileStream stream = File.OpenRead(file);
            return new BinaryFormatter { Binder = new GameBinder() }.Deserialize(stream);
        }

        /// <summary>Como el del juego: busca todos los tipos en su ensamblado, sea cual sea la versión.</summary>
        private sealed class GameBinder : SerializationBinder
        {
            public override Type BindToType(string assemblyName, string typeName) => typeof(SerializationHelper).Assembly.GetType(typeName);
        }

        private static UVector3 Convert(System.Numerics.Vector3 v) => new UVector3(v.X, v.Y, v.Z);
        private static UQuaternion Convert(System.Numerics.Quaternion q) => new UQuaternion(q.X, q.Y, q.Z, q.W);
        private static SerializationHelper.LTransform Convert(Pose p) =>
            new SerializationHelper.LTransform(Convert(p.Position), Convert(p.Rotation), new UVector3(1f, 1f, 1f));
        private static SerializationHelper.LTransform Identity() =>
            Convert(new Pose(System.Numerics.Vector3.Zero, System.Numerics.Quaternion.Identity));

        /// <summary>LDolly solo tiene un constructor que necesita un objeto de Unity: se rellena a mano.</summary>
        private static SerializationHelper.LDolly Camera(string name, Pose pose)
        {
            var dolly = (SerializationHelper.LDolly)FormatterServices.GetUninitializedObject(typeof(SerializationHelper.LDolly));
            SerializationHelper.LTransform t = Convert(pose);
            dolly.dollyName = name; dolly.position = t.position; dolly.rotation = t.rotation; dolly.scale = t.scale;
            return dolly;
        }
    }
}
