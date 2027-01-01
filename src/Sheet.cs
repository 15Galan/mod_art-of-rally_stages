using System;
using System.IO;
using UnityEngine;

namespace ArtOfRallyStages
{
    /// <summary>Lectura de las fichas (.json) de las localizaciones y de los tramos.</summary>
    internal static class Sheet
    {
        public static T Read<T>(string folder, string fileName) where T : class
        {
            string file = Path.Combine(folder, fileName);
            if (!File.Exists(file)) throw new InvalidDataException($"it has no {fileName}");
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(file)) ?? throw new InvalidDataException($"{fileName} is empty");
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"{fileName} is not valid JSON: {ex.Message}");
            }
        }

        /// <summary>Nombre para los menús: en minúsculas, como los del juego.</summary>
        public static string CleanName(string name, string fileName)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new InvalidDataException($"{fileName} has no \"name\"");
            return name.Trim().ToLowerInvariant();
        }
    }
}
