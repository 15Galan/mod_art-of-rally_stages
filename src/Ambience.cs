using System;
using System.IO;
using UnityEngine;
using Weather = ConditionTypes.Weather;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Retoques a la luz de un clima del juego: la clave "ambience" de las fichas. Lo que no se indica se
    /// queda como en el juego.
    /// </summary>
    [Serializable]
    internal sealed class Ambience
    {
        /// <summary>Valor de los números que no están en la ficha.</summary>
        public const float Unset = -1f;

        // Los nombres son los de las claves del fichero; los rellena el lector. Los colores, "#RRGGBB".
        public string sky, horizon, clouds, sun, ambient, fog, filter;
        public float sunIntensity = Unset, fogDensity = Unset, saturation = Unset;

        /// <summary>Comprueba los valores. Si algo está mal, la excepción dice qué.</summary>
        public void Check(string where)
        {
            foreach (string color in new[] { sky, horizon, clouds, sun, ambient, fog, filter })
                if (!string.IsNullOrEmpty(color) && !ColorUtility.TryParseHtmlString(color, out _))
                    throw new InvalidDataException($"{where}: \"{color}\" is not a color like \"#E8A050\"");
            CheckRange(where, nameof(sunIntensity), sunIntensity, 8f);
            CheckRange(where, nameof(fogDensity), fogDensity, 0.1f);
            CheckRange(where, nameof(saturation), saturation, 2f);
        }

        private static void CheckRange(string where, string key, float value, float max)
        {
            if (value != Unset && !(value >= 0f && value <= max)) throw new InvalidDataException($"{where}: \"{key}\" must be between 0 and {max}");
        }

        /// <summary>Pone encima los valores de otro ambiente.</summary>
        public void Add(Ambience other)
        {
            if (other == null) return;
            Replace(ref sky, other.sky);
            Replace(ref horizon, other.horizon);
            Replace(ref clouds, other.clouds);
            Replace(ref sun, other.sun);
            Replace(ref ambient, other.ambient);
            Replace(ref fog, other.fog);
            Replace(ref filter, other.filter);
            Replace(ref sunIntensity, other.sunIntensity);
            Replace(ref fogDensity, other.fogDensity);
            Replace(ref saturation, other.saturation);
        }

        private static void Replace(ref string value, string other)
        {
            if (!string.IsNullOrEmpty(other)) value = other;
        }

        private static void Replace(ref float value, float other)
        {
            if (other != Unset) value = other;
        }

        public static bool TryColor(string value, out Color color)
        {
            color = default;
            return !string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out color);
        }
    }

    /// <summary>Los retoques de cada clima: la clave "ambienceByWeather" de las fichas.</summary>
    [Serializable]
    internal sealed class WeatherAmbiences
    {
#pragma warning disable CS0649 // Los rellena el lector.
        public Ambience morning, afternoon, sunset, rain, night, fog;
#pragma warning restore CS0649

        public Ambience For(Weather weather)
        {
            switch (weather)
            {
                case Weather.Morning: return morning;
                case Weather.Afternoon: return afternoon;
                case Weather.Sunset: return sunset;
                case Weather.Rain: return rain;
                case Weather.Night: return night;
                case Weather.Fog: return fog;
                default: return null;
            }
        }

        public void Check(string where)
        {
            foreach (Ambience ambience in new[] { morning, afternoon, sunset, rain, night, fog }) ambience?.Check(where);
        }
    }
}
