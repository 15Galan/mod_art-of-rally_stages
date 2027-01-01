using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using Metadata = SerializationHelper.ModMetadata;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Busca las carpetas de los tramos y se las da al juego. El juego conserva su cargador de tramos
    /// propios (CustomWorldSerializer), pero ya no los busca en el disco: los toma de _availableMods.
    /// </summary>
    internal static class StageLoader
    {
        /// <summary>Tramo de punto a punto, en los dos sentidos; con menos, saldría en conducción libre.</summary>
        private const int StageOnly = 2;
        /// <summary>El juego identifica los tramos por una huella de este largo.</summary>
        private const int HashLength = 35;

        /// <summary>Lee todos los tramos de la carpeta. Los que tienen algún fallo se saltan.</summary>
        public static List<Metadata> ReadAll(string root)
        {
            var stages = new List<Metadata>();
            Directory.CreateDirectory(root);
            foreach (string folder in Directory.GetDirectories(root).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string folderName = Path.GetFileName(folder);
                try
                {
                    Metadata stage = Read(folder);
                    Metadata twin = stages.Find(s => s._hash == stage._hash || s._stageName == stage._stageName);
                    if (twin != null) throw new InvalidDataException($"same name or data as the stage in '{Path.GetFileName(twin._path)}'");
                    stages.Add(stage);
                    Plugin.Log.LogInfo($"Stage '{stage._stageName}' found in '{folderName}'.");
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"Stage in '{folderName}' skipped: {ex.Message}");
                }
            }
            return stages;
        }

        /// <summary>Se llama al arrancar: el juego lee la lista al crear sus países, ya en el menú.</summary>
        public static void Register(List<Metadata> stages)
        {
            CustomWorldSerializer._availableMods = CustomWorldSerializer._availableMods.Concat(stages).ToArray();
        }

        private static Metadata Read(string folder)
        {
            StageSheet sheet = StageSheet.Read(folder);
            return new Metadata
            {
                _stageName = sheet.name.Trim().ToLowerInvariant(),   // como los del juego
                _shortDescription = sheet.description,
                _author = sheet.author,
                _path = folder,
                _isValidMod = true,
                _trackLength = sheet.length,
                _roadSurfacePrimary = (int)sheet.Surface,
                _roadSurfaceSecondary = -1,
                _mapType = StageOnly,
                _hash = Hash(Path.Combine(folder, "data.fun"), Path.Combine(folder, "MeshBlob.fun")),
                _polaroidSprite = ReadImage(folder, sheet.image),
                // Sin clasificaciones, el juego no sube los tiempos.
                _isUsingLeaderboards = false,
                _isUsingCollectables = false
            };
        }

        /// <summary>Huella del contenido. De paso, comprueba que los ficheros existen y se pueden leer.</summary>
        private static string Hash(params string[] files)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hashes = files.SelectMany(f => sha.ComputeHash(File.ReadAllBytes(f))).ToArray();
                return BitConverter.ToString(sha.ComputeHash(hashes)).Replace("-", "").ToLowerInvariant().Substring(0, HashLength);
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
