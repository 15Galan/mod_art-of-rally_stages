using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Weather = ConditionTypes.Weather;

namespace ArtOfRallyStages
{
    /// <summary>Ficha de una localización: el fichero location.json de su carpeta.</summary>
    [Serializable]
    internal sealed class LocationSheet
    {
        public const string FileName = "location.json";

        /// <summary>Los climas que tiene la escena de los tramos propios. No hay nieve.</summary>
        private static readonly Dictionary<string, Weather> KnownWeathers = new Dictionary<string, Weather>
        {
            { "morning", Weather.Morning }, { "afternoon", Weather.Afternoon }, { "sunset", Weather.Sunset },
            { "rain", Weather.Rain }, { "night", Weather.Night }, { "fog", Weather.Fog }
        };

        // Los nombres son los de las claves del fichero; los rellena el lector.
#pragma warning disable CS0649
        public string name;
        /// <summary>Climas que admite (opcional: por defecto, todos).</summary>
        public string[] weathers;
        /// <summary>Retoques a la luz (opcionales): en todos los climas y en cada uno.</summary>
        public Ambience ambience;
        public WeatherAmbiences ambienceByWeather;
#pragma warning restore CS0649

        public List<Weather> Weathers { get; private set; }

        /// <summary>Lee y comprueba la ficha. Si algo está mal, la excepción dice qué.</summary>
        public static LocationSheet Read(string folder)
        {
            var sheet = Sheet.Read<LocationSheet>(folder, FileName);
            sheet.name = Sheet.CleanName(sheet.name, FileName);
            sheet.Weathers = sheet.weathers == null || sheet.weathers.Length == 0
                ? KnownWeathers.Values.ToList()
                : sheet.weathers.Select(ParseWeather).Distinct().ToList();
            sheet.ambience?.Check(FileName);
            sheet.ambienceByWeather?.Check(FileName);
            return sheet;
        }

        private static Weather ParseWeather(string value)
        {
            if (value != null && KnownWeathers.TryGetValue(value, out Weather weather)) return weather;
            throw new InvalidDataException($"{FileName}: weather \"{value}\" is unknown; use {string.Join(", ", KnownWeathers.Keys.ToArray())}");
        }
    }
}
