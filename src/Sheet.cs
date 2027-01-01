using System.IO;
using Newtonsoft.Json;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Lectura de las fichas (.json) de las localizaciones y de los tramos. Con la biblioteca que trae el
    /// juego: JsonUtility, la de Unity, deja vacías las clases anidadas de un plugin.
    /// </summary>
    internal static class Sheet
    {
        /// <summary>Una clave desconocida es un error: suele ser una errata, y sin aviso no se notaría.</summary>
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error };

        public static T Read<T>(string folder, string fileName) where T : class
        {
            string file = Path.Combine(folder, fileName);
            if (!File.Exists(file)) throw new InvalidDataException($"it has no {fileName}");
            try
            {
                return JsonConvert.DeserializeObject<T>(File.ReadAllText(file), Settings) ?? throw new InvalidDataException($"{fileName} is empty");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"{fileName} is not valid: {ex.Message}");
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
