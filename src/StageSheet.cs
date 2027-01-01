using System;
using System.IO;
using UnityEngine;
using RoadSurface = SerializationHelper.CustomStageData.ROAD_SURFACE;

namespace ArtOfRallyStages
{
    /// <summary>Ficha de un tramo: el fichero stage.json de su carpeta.</summary>
    [Serializable]
    internal sealed class StageSheet
    {
        public const string FileName = "stage.json";

        // Los nombres son los de las claves del fichero; los rellena JsonUtility.
#pragma warning disable CS0649
        public string name;
        public string description;
        public string author;
        /// <summary>Longitud entre las dos puertas, en kilómetros.</summary>
        public float length;
        public string surface;
        /// <summary>Imagen del tramo en los menús (opcional).</summary>
        public string image;
#pragma warning restore CS0649

        public RoadSurface Surface { get; private set; }

        /// <summary>Lee y comprueba la ficha. Si algo está mal, la excepción dice qué.</summary>
        public static StageSheet Read(string folder)
        {
            StageSheet sheet;
            try { sheet = JsonUtility.FromJson<StageSheet>(File.ReadAllText(Path.Combine(folder, FileName))); }
            catch (ArgumentException ex) { throw new InvalidDataException($"{FileName} is not valid JSON: {ex.Message}"); }
            if (sheet == null) throw new InvalidDataException($"{FileName} is empty");

            if (string.IsNullOrWhiteSpace(sheet.name)) throw new InvalidDataException($"{FileName} has no \"name\"");
            if (!(sheet.length > 0f)) throw new InvalidDataException($"{FileName}: \"length\" must be the length in km");
            sheet.Surface = ParseSurface(sheet.surface);
            sheet.description = sheet.description ?? "";
            sheet.author = sheet.author ?? "";
            return sheet;
        }

        private static RoadSurface ParseSurface(string value)
        {
            switch (value)
            {
                case "gravel": return RoadSurface.GRAVEL;
                case "dirt": return RoadSurface.DIRT;
                case "snow": return RoadSurface.SNOW;
                case "tarmac_dry": return RoadSurface.TARMAC_DRY;
                case "tarmac_wet": return RoadSurface.TARMAC_WET;
                default: throw new InvalidDataException($"{FileName}: \"surface\" is \"{value}\"; use gravel, dirt, snow, tarmac_dry or tarmac_wet");
            }
        }
    }
}
