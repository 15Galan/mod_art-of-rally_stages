using System;
using System.IO;
using RoadSurface = SerializationHelper.CustomStageData.ROAD_SURFACE;

namespace ArtOfRallyStages
{
    /// <summary>Ficha de un tramo: el fichero stage.json de su carpeta.</summary>
    [Serializable]
    internal sealed class StageSheet
    {
        public const string FileName = "stage.json";

        // Los nombres son los de las claves del fichero; los rellena el lector.
#pragma warning disable CS0649
        public string name;
        public string description;
        public string author;
        /// <summary>Longitud entre las dos puertas, en kilómetros.</summary>
        public float length;
        public string surface;
        /// <summary>Imagen del tramo en los menús (opcional).</summary>
        public string image;
        /// <summary>Retoques a la luz (opcionales): en todos los climas y en cada uno.</summary>
        public Ambience ambience;
        public WeatherAmbiences ambienceByWeather;
#pragma warning restore CS0649

        public RoadSurface Surface { get; private set; }

        /// <summary>Lee y comprueba la ficha. Si algo está mal, la excepción dice qué.</summary>
        public static StageSheet Read(string folder)
        {
            var sheet = Sheet.Read<StageSheet>(folder, FileName);
            sheet.name = Sheet.CleanName(sheet.name, FileName);
            // El juego llama así a los inversos y, al buscar un tramo guardado, le quita el final al nombre.
            if (sheet.name.Contains(" - r")) throw new InvalidDataException($"{FileName}: \"name\" cannot contain \" - r\"; the game uses it for reversed stages");
            if (!(sheet.length > 0f)) throw new InvalidDataException($"{FileName}: \"length\" must be the length in km");
            sheet.Surface = ParseSurface(sheet.surface);
            sheet.description = sheet.description ?? "";
            sheet.author = sheet.author ?? "";
            sheet.ambience?.Check(FileName);
            sheet.ambienceByWeather?.Check(FileName);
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
