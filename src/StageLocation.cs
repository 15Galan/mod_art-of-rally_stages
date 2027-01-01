using System.Collections.Generic;
using System.Linq;
using Metadata = SerializationHelper.ModMetadata;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Una localización con sus tramos. Para los jugadores es un país más, pero el juego solo tiene un
    /// hueco para tramos propios, el país CUSTOM: el mod pone en él los de la localización elegida.
    /// </summary>
    internal sealed class StageLocation
    {
        public static List<StageLocation> All { get; private set; } = new List<StageLocation>();
        private static StageLocation current;

        public readonly string Name;
        public readonly List<ConditionTypes.Weather> Weathers;
        public readonly List<Metadata> Stages;

        /// <summary>El país que ve el juego cuando se elige esta localización.</summary>
        private Area area;

        public StageLocation(string name, List<ConditionTypes.Weather> weathers, List<Metadata> stages)
        {
            Name = name;
            Weathers = weathers;
            Stages = stages;
        }

        /// <summary>Reparte entre las localizaciones los tramos que el juego ha juntado en CUSTOM.</summary>
        public static void Activate(List<StageLocation> locations)
        {
            List<Stage> all = AreaManager.AreaDictionary[AreaManager.Areas.CUSTOM].stageList;
            foreach (StageLocation location in locations)
            {
                var hashes = new HashSet<string>(location.Stages.Select(s => s._hash));
                location.area = new Area(location.Name, all.Where(s => hashes.Contains(s.LeaderboardStagePrefixString)).ToList(), location.Weathers);
            }
            All = locations;
            if (All.Count > 0) Select(0);
        }

        /// <summary>Pone en CUSTOM los tramos de una localización, por su posición en la lista.</summary>
        public static void Select(int index)
        {
            current = All[index < All.Count ? index : 0];
            AreaManager.AreaDictionary[AreaManager.Areas.CUSTOM] = current.area;
        }

        /// <summary>
        /// La localización del rally en curso. Se mira antes su tramo que la elegida en los menús, porque
        /// un rally guardado se reanuda sin pasar por ellos.
        /// </summary>
        public static StageLocation Active
        {
            get
            {
                RallyData rally = GameModeManager.GetRallyDataCurrentGameMode();
                if (rally?.StageList == null || rally.CurrentStageIndex < 0 || rally.CurrentStageIndex >= rally.StageList.Count) return current;
                Stage stage = rally.StageList[rally.CurrentStageIndex];
                return All.Find(l => l.area.stageList.Any(s => s.Name == stage?.Name)) ?? current;
            }
        }

        /// <summary>Busca un tramo por su nombre, que es único entre todas las localizaciones.</summary>
        public static Stage FindStage(Location saved)
        {
            if (saved.Area != AreaManager.Areas.CUSTOM) return null;
            return All.SelectMany(l => l.area.stageList).FirstOrDefault(s => s.Name == saved.Name);
        }
    }
}
