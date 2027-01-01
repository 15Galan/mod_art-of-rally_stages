using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using Weather = ConditionTypes.Weather;

namespace ArtOfRallyStages
{
    /// <summary>Retoca la luz justo después de que el juego ponga la del clima.</summary>
    [HarmonyPatch(typeof(SceneryManager), "InitWeather")]
    internal static class AmbiencePatch
    {
        /// <summary>Copia del cielo del juego: el suyo es un recurso compartido que no hay que cambiar.</summary>
        private static Material sky;
        /// <summary>El sol de la escena y sus valores, para partir siempre de los del juego.</summary>
        private static Light sun;
        private static Color sunColor;
        private static float sunIntensity;

        private static void Postfix(SceneryManager __instance, Weather savedWeather, AreaManager.Areas area)
        {
            if (area != AreaManager.Areas.CUSTOM) return;
            Ambience ambience;
            try
            {
                ambience = Read(savedWeather);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"Ambience skipped: {ex.Message}");
                ambience = new Ambience();
            }
            GameObject weather = ActiveWeather(__instance, savedWeather);
            ApplySky(ambience);
            ApplySun(ambience, weather);
            if (Ambience.TryColor(ambience.ambient, out Color ambient))
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = ambient;
            }
            if (Ambience.TryColor(ambience.fog, out Color fog)) RenderSettings.fogColor = fog;
            if (ambience.fogDensity != Ambience.Unset) RenderSettings.fogDensity = ambience.fogDensity;
            ApplyFilter(ambience, weather);
        }

        /// <summary>
        /// Lee las fichas en cada carga y en cada reinicio, para poder ajustar los colores sin cerrar el
        /// juego. La del tramo va encima de la de su localización.
        /// </summary>
        private static Ambience Read(Weather weather)
        {
            Stage stage = GameModeManager.GetRallyDataCurrentGameMode().GetCurrentStage();
            string folder = CustomWorldSerializer.GetMetadataFromHash(stage.LeaderboardStagePrefixString)?._path;
            var result = new Ambience();
            if (folder == null) return result;
            LocationSheet location = LocationSheet.Read(Path.GetDirectoryName(folder));
            StageSheet own = StageSheet.Read(folder);
            result.Add(location.ambience);
            result.Add(location.ambienceByWeather?.For(weather));
            result.Add(own.ambience);
            result.Add(own.ambienceByWeather?.For(weather));
            return result;
        }

        /// <summary>Como SceneryManager.GetWeatherGameObject, que además vuelve a poner el sonido ambiente.</summary>
        private static GameObject ActiveWeather(SceneryManager scenery, Weather weather)
        {
            switch (weather)
            {
                case Weather.Morning: return scenery.GeneralMorning;
                case Weather.Afternoon: return scenery.GeneralAfternoon;
                case Weather.Sunset: return scenery.GeneralSunset;
                case Weather.Rain: return scenery.GeneralRain;
                case Weather.Night: return scenery.GeneralNight;
                default: return scenery.GeneralFog;
            }
        }

        private static void ApplySky(Ambience ambience)
        {
            if (sky != null) UnityEngine.Object.Destroy(sky);
            sky = new Material(RenderSettings.skybox);
            SetColor(ambience.sky, "_GradientSkyUpperColor");
            SetColor(ambience.horizon, "_GradientSkyMiddleColor", "_GradientSkyLowerColor", "_HorizonFogColor");
            SetColor(ambience.clouds, "_CloudColor1", "_CloudColor2");
            // El juego pinta la parte de abajo del cielo del color de la niebla.
            SetColor(ambience.fog, "_GroundColor");
            RenderSettings.skybox = sky;
        }

        private static void SetColor(string value, params string[] properties)
        {
            if (!Ambience.TryColor(value, out Color color)) return;
            foreach (string property in properties) sky.SetColor(property, color);
        }

        private static void ApplySun(Ambience ambience, GameObject weather)
        {
            // La única luz activa de cada clima; las demás son restos que el juego tiene apagados.
            Light light = weather.GetComponentInChildren<Light>();
            if (light == null) return;
            if (light != sun)
            {
                sun = light;
                sunColor = light.color;
                sunIntensity = light.intensity;
            }
            light.color = Ambience.TryColor(ambience.sun, out Color color) ? color : sunColor;
            light.intensity = ambience.sunIntensity != Ambience.Unset ? ambience.sunIntensity : sunIntensity;
        }

        /// <summary>
        /// El filtro y la saturación van juntos en el mezclador de canales, que el juego no usa. El modo
        /// foto escribe en la saturación normal, y así no se pisan.
        /// </summary>
        private static void ApplyFilter(Ambience ambience, GameObject weather)
        {
            PostProcessVolume volume = weather.GetComponentInChildren<PostProcessVolume>();
            if (volume == null || !volume.profile.TryGetSettings(out ColorGrading grading)) return;
            Color tint = Ambience.TryColor(ambience.filter, out Color filter) ? filter.linear : Color.white;
            float saturation = ambience.saturation != Ambience.Unset ? ambience.saturation : 1f;
            // Lo que aporta cada canal a la luminosidad, en el espacio de color del mezclador (ACEScg).
            Vector3 gray = new Vector3(0.272f, 0.674f, 0.054f) * (1f - saturation);
            Mix(grading.mixerRedOutRedIn, grading.mixerRedOutGreenIn, grading.mixerRedOutBlueIn, (gray + Vector3.right * saturation) * tint.r);
            Mix(grading.mixerGreenOutRedIn, grading.mixerGreenOutGreenIn, grading.mixerGreenOutBlueIn, (gray + Vector3.up * saturation) * tint.g);
            Mix(grading.mixerBlueOutRedIn, grading.mixerBlueOutGreenIn, grading.mixerBlueOutBlueIn, (gray + Vector3.forward * saturation) * tint.b);
            // Estos tintes del juego van detrás del mezclador: sin esto, el blanco y negro saldría azulado.
            ColorGrading original = volume.sharedProfile.GetSetting<ColorGrading>();
            Fade(grading.lift, original.lift, saturation);
            Fade(grading.gamma, original.gamma, saturation);
            Fade(grading.gain, original.gain, saturation);
        }

        /// <summary>Quita color a un tinte del juego en la misma medida que a la imagen; su brillo no cambia.</summary>
        private static void Fade(Vector4Parameter tint, Vector4Parameter original, float saturation)
        {
            if (!original.overrideState) return;
            Vector4 value = original.value;
            float gray = (value.x + value.y + value.z) / 3f, amount = Mathf.Min(saturation, 1f);
            tint.Override(new Vector4(Mathf.Lerp(gray, value.x, amount), Mathf.Lerp(gray, value.y, amount), Mathf.Lerp(gray, value.z, amount), value.w));
        }

        private static void Mix(FloatParameter red, FloatParameter green, FloatParameter blue, Vector3 amounts)
        {
            red.Override(amounts.x * 100f);
            green.Override(amounts.y * 100f);
            blue.Override(amounts.z * 100f);
        }
    }

    /// <summary>Al reiniciar, el juego no vuelve a cargar el tramo: se repone la luz para releer las fichas.</summary>
    [HarmonyPatch(typeof(StageSceneManager), nameof(StageSceneManager.SetRestartStage))]
    internal static class RestartAmbiencePatch
    {
        private static void Postfix(StageSceneManager __instance)
        {
            if (GameModeManager.GetRallyDataCurrentGameMode().CurrentArea == AreaManager.Areas.CUSTOM) __instance.sceneryManager.ReinitializeWeather();
        }
    }
}
