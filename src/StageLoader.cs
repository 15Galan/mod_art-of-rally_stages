using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Metadata = SerializationHelper.ModMetadata;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Busca las localizaciones y sus tramos y se los da al juego. El juego conserva su cargador de tramos
    /// propios (CustomWorldSerializer), pero ya no los busca en el disco: los toma de _availableMods.
    /// </summary>
    internal static class StageLoader
    {
        /// <summary>Tramo de punto a punto, en los dos sentidos; con menos, saldría en conducción libre.</summary>
        private const int StageOnly = 2;
        /// <summary>El juego identifica los tramos por una huella de este largo.</summary>
        private const int HashLength = 35;

        /// <summary>Lee todas las localizaciones. Las que tienen algún fallo, o sus tramos, se saltan.</summary>
        public static List<StageLocation> ReadAll(string root)
        {
            var locations = new List<StageLocation>();
            var stageNames = new HashSet<string>();
            Directory.CreateDirectory(root);
            ForEachFolder(root, "Location", folder =>
            {
                LocationSheet sheet = LocationSheet.Read(folder);
                if (locations.Any(l => l.Name == sheet.name)) throw new InvalidDataException($"there is another location named '{sheet.name}'");
                var stages = new List<Metadata>();
                ForEachFolder(folder, "Stage", stageFolder =>
                {
                    Metadata stage = ReadStage(stageFolder);
                    if (!stageNames.Add(stage._stageName)) throw new InvalidDataException($"there is another stage named '{stage._stageName}'");
                    stages.Add(stage);
                });
                if (stages.Count == 0) throw new InvalidDataException("it has no stages");
                locations.Add(new StageLocation(sheet.name, sheet.Weathers, stages));
                Plugin.Log.LogInfo($"Location '{sheet.name}': {string.Join(", ", stages.Select(s => s._stageName).ToArray())}.");
            });
            return locations;
        }

        /// <summary>Recorre las subcarpetas por orden alfabético; si una falla, lo anota y sigue.</summary>
        private static void ForEachFolder(string root, string what, Action<string> read)
        {
            foreach (string folder in Directory.GetDirectories(root).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try { read(folder); }
                catch (Exception ex) { Plugin.Log.LogError($"{what} in '{Path.GetFileName(folder)}' skipped: {ex.Message}"); }
            }
        }

        private static Metadata ReadStage(string folder)
        {
            StageSheet sheet = StageSheet.Read(folder);
            return new Metadata
            {
                _stageName = sheet.name,
                _shortDescription = sheet.description,
                _author = sheet.author,
                _path = folder,
                _isValidMod = true,
                _trackLength = sheet.length,
                _roadSurfacePrimary = (int)sheet.Surface,
                _roadSurfaceSecondary = -1,
                _mapType = StageOnly,
                _hash = Hash(sheet.name, Path.Combine(folder, "data.fun"), Path.Combine(folder, "MeshBlob.fun")),
                _polaroidSprite = ReadImage(folder, sheet.image),
                // Sin clasificaciones, el juego no sube los tiempos.
                _isUsingLeaderboards = false,
                _isUsingCollectables = false
            };
        }

        /// <summary>
        /// Huella del nombre y del contenido: dos tramos nunca comparten la suya. De paso, comprueba que
        /// los ficheros existen y se pueden leer.
        /// </summary>
        private static string Hash(string name, params string[] files)
        {
            using (var sha = SHA256.Create())
            {
                byte[] parts = files.SelectMany(f => sha.ComputeHash(File.ReadAllBytes(f))).Concat(Encoding.UTF8.GetBytes(name)).ToArray();
                return BitConverter.ToString(sha.ComputeHash(parts)).Replace("-", "").ToLowerInvariant().Substring(0, HashLength);
            }
        }

        /// <summary>La imagen es un adorno: si falla, el tramo se puede correr igual.</summary>
        private static Sprite ReadImage(string folder, string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            try
            {
                var texture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(folder, file)))) throw new InvalidDataException("not a PNG or JPG image");
                Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                sprite.hideFlags = HideFlags.HideAndDontSave;
                return sprite;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Image '{file}' not loaded: {ex.Message}");
                return null;
            }
        }
    }
}
