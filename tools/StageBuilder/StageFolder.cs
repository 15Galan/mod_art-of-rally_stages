using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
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
        /// <summary>Hasta dónde se ve el decorado, y los números de las cajas y las cápsulas en el cargador del juego.</summary>
        private const float FarUntil = 700f;
        private const int Box = 1, Capsule = 3;
        /// <summary>En kilos. El mod trata como banderines las piezas de hasta 10.</summary>
        private const float LooseMass = 5f;

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static void Write(Stage stage, string folder, bool keepSheet = false)
        {
            Directory.CreateDirectory(folder);
            Piece[] pieces = stage.Scenery.Select(p => p.Piece).Distinct().ToArray();
            MeshData[] meshes = stage.Terrains.Select(t => t.Mesh).Prepend(stage.Road)
                .Concat(pieces.Select(p => p.Near)).Concat(pieces.Where(p => p.Far != null).Select(p => p.Far)).ToArray();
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

            var all = meshes.Take(1 + stage.Terrains.Count).SelectMany(m => m.Vertices).ToArray();
            var min = all.Aggregate(System.Numerics.Vector3.Min);
            var max = all.Aggregate(System.Numerics.Vector3.Max);

            var data = new Data(new[] { road }, terrains, null, new UTransform[0])
            {
                _vegetationObjects = Scenery(stage, meshes),
                _uniqueMeshIds = Enumerable.Range(1, meshes.Length).ToArray(),
                boundCenter = Convert((min + max) / 2f), boundSize = Convert(max - min),
                _waypointSystem = new SerializationHelper.WaypointSystem(
                    // Radio 1: la distancia normal antes de recolocar el coche.
                    stage.Waypoints().Select(p => new SerializationHelper.WaypointSystem.Waypoint(Convert(p), 1f)).ToArray()),
                _carStartTransform = Convert(stage.Start), _carEndTransform = Convert(stage.End),
                _timingGateStart = Convert(stage.StartGate), _timingGateEnd = Convert(stage.EndGate),
                _dollyCams = stage.Cameras().Select(c => Camera(c.Name, c.Pose)).ToArray(),
                _props = Loose(stage, meshes)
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
            if (stage.Scenery.Count > 0) File.WriteAllBytes(Path.Combine(folder, Swatches.Name + ".png"), stage.Colors.ToPng());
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

        private static SerializationHelper.GameFullObjectSerializable[] Scenery(Stage stage, MeshData[] meshes)
        {
            // El juego agrupa las copias por malla, distancia y material: cada pieza comparte los suyos.
            var paint = Paint();
            Placement[] still = stage.Scenery.Where(p => p.Piece.Loose == null).ToArray();
            var looks = still.Select(p => p.Piece).Distinct().ToDictionary(p => p, p =>
            {
                var list = new List<(SerializationHelper.CustomStageMesh Mesh, SerializationHelper.GameLODInfo Lod)> { Look(p.Near, 0f, p.NearUntil) };
                if (p.Far != null) list.Add(Look(p.Far, p.NearUntil, FarUntil));
                return list;
            });
            return still.SelectMany(p => looks[p.Piece].Select((look, i) =>
            {
                Vector3 center = p.Position + new Vector3(0f, p.Piece.Height * p.Scale / 2f, 0f);
                var turn = System.Numerics.Quaternion.CreateFromYawPitchRoll(p.Heading, p.Pitch, 0f);
                float solid = p.Piece.SolidRadius * p.Scale, tall = MathF.Max(p.Piece.SolidHeight * p.Scale, 2f * solid), wide = 2f * p.Piece.Radius * p.Scale;
                return new SerializationHelper.GameFullObjectSerializable
                {
                    mesh = new SerializationHelper.GameMeshSerializable
                    {
                        _mesh = look.Mesh, _materialData = paint,
                        _meshTransform = new SerializationHelper.LTransform(Convert(p.Position), Convert(turn), new UVector3(p.Scale, p.Scale, p.Scale))
                    },
                    lodInfo = look.Lod, boundCenter = Convert(center), boundSize = new UVector3(wide, p.Piece.Height * p.Scale, wide),
                    colliders = !p.Solid || i > 0 ? null : new[]
                    {
                        p.Piece.SolidBox is Vector3 box
                        ? new SerializationHelper.GameColliderSerializable { type = Box, transform = Convert(new Pose(p.Position, turn)), offset = new UVector3(0f, 0f, 0f), scale = Convert(box * new Vector3(1f, 2f, 1f) * p.Scale) }
                        : new SerializationHelper.GameColliderSerializable
                        {
                            // Con dirección 1 es vertical.
                            type = Capsule, direction = 1, radius = solid, height = tall,
                            transform = Convert(new Pose(p.Position + new Vector3(0f, tall / 2f - solid * 0.5f, 0f), System.Numerics.Quaternion.Identity)),
                            offset = new UVector3(0f, 0f, 0f), scale = new UVector3(1f, 1f, 1f)
                        }
                    }
                };
            })).ToArray();

            (SerializationHelper.CustomStageMesh, SerializationHelper.GameLODInfo) Look(MeshData mesh, float from, float until) =>
                (new SerializationHelper.CustomStageMesh(Array.IndexOf(meshes, mesh) + 1), new SerializationHelper.GameLODInfo { minRenderDist = from, maxRenderDist = until, blendRenderDist = 8f });
        }

        private static SerializationHelper.MaterialObjectSerializable Paint() => new SerializationHelper.MaterialObjectSerializable
        {
            _textureName = Swatches.Name, _useCustomTexture = true, wrapMode = 1, wrapModeU = 1, wrapModeV = 1, _color = UColor.white
        };

        /// <summary>Las piezas que el coche se lleva por delante. Nunca es null: el cargador no lo comprueba.</summary>
        private static SerializationHelper.PropObjectSerializable[] Loose(Stage stage, MeshData[] meshes)
        {
            var paint = Paint();
            return stage.Scenery.Where(p => p.Piece.Loose != null).Select(p => new SerializationHelper.PropObjectSerializable
            {
                // Solo las «recursivas» pueden llevar física.
                recursive = true,
                _mesh = new SerializationHelper.CustomStageMesh(Array.IndexOf(meshes, p.Piece.Near) + 1), _materialData = paint,
                _transform = new SerializationHelper.LTransform(Convert(p.Position), Convert(System.Numerics.Quaternion.CreateFromYawPitchRoll(p.Heading, p.Pitch, 0f)), new UVector3(p.Scale, p.Scale, p.Scale)),
                // oneshot: tras el golpe, deja de estorbar al coche.
                rigidbodyData = new SerializationHelper.GameRigidbodySerializable { mass = LooseMass, drag = 0.2f, angularDrag = 0.5f, oneshot = true },
                _colliders = p.Piece.Loose.Select(b => new SerializationHelper.GameColliderSerializable { type = Box, offset = Convert(b.Center), scale = Convert(b.Size) }).ToArray()
            }).ToArray();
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
