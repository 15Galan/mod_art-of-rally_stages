using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ArtOfRallyStages
{
    /// <summary>Los selectores de país añaden un solo nombre, «custom»: se cambia por los de las localizaciones.</summary>
    [HarmonyPatch]
    internal static class LocationNamesPatch
    {
        private static readonly MethodInfo Add = AccessTools.Method(typeof(List<string>), nameof(List<string>.Add));

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CustomButtonEvents_TimeChaser), "Refresh");
            yield return AccessTools.Method(typeof(CustomButtonEvents), "Init");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> code = instructions.ToList();
            int custom = code.FindIndex(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "custom");
            if (custom < 0 || !code[custom + 1].Calls(Add)) throw new InvalidOperationException($"{original.DeclaringType}.{original.Name} does not add \"custom\"");
            code[custom + 1].opcode = OpCodes.Call;
            code[custom + 1].operand = AccessTools.Method(typeof(LocationNamesPatch), nameof(AddLocations));
            return code;
        }

        private static void AddLocations(List<string> names, string custom) => names.AddRange(StageLocation.All.Select(l => l.Name));
    }

    /// <summary>
    /// Los menús eligen el país por su posición en la lista. Detrás de los del juego van las
    /// localizaciones, y los del juego son uno menos sin el DLC de Australia. Se cambian las llamadas de
    /// los menús, no RallyData.SetArea, porque el resto del juego le pasa el país de verdad.
    /// </summary>
    [HarmonyPatch]
    internal static class LocationChoicePatch
    {
        private static readonly MethodInfo SetArea = AccessTools.Method(typeof(RallyData), nameof(RallyData.SetArea));

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TimeChaserModeSetup), "Init");
            yield return AccessTools.Method(typeof(CustomButtonEvents_TimeChaser), "Refresh");
            yield return AccessTools.Method(typeof(CustomButtonEvents_TimeChaser), "DoLeftSelectedEvent");
            yield return AccessTools.Method(typeof(CustomButtonEvents_TimeChaser), "DoRightSelectedEvent");
            yield return AccessTools.Method(typeof(CustomButtonEvents), "Save");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> code = instructions.ToList();
            if (!code.Any(i => i.Calls(SetArea))) throw new InvalidOperationException($"{original.DeclaringType}.{original.Name} does not call SetArea");
            return code.MethodReplacer(SetArea, AccessTools.Method(typeof(LocationChoicePatch), nameof(SetAreaByPosition)));
        }

        private static void SetAreaByPosition(RallyData rally, int position)
        {
            int gameAreas = AreaManager.GetActiveAreas().Length;
            if (position < gameAreas || StageLocation.All.Count == 0)
            {
                rally.CurrentArea = (AreaManager.Areas)position;
                return;
            }
            StageLocation.Select(position - gameAreas);
            rally.CurrentArea = AreaManager.Areas.CUSTOM;
        }
    }

    [HarmonyPatch(typeof(AreaManager), nameof(AreaManager.GetAreaStringLocalized))]
    internal static class LocationNamePatch
    {
        private static void Postfix(AreaManager.Areas area, ref string __result)
        {
            if (area == AreaManager.Areas.CUSTOM) __result = StageLocation.Active?.Name ?? __result;
        }
    }

    /// <summary>
    /// El menú de rally personalizado tiene 12 casillas y las recorre contando los tramos: con más de 12
    /// (6, con sus inversos) se saldría de la lista.
    /// </summary>
    [HarmonyPatch(typeof(CustomButtonEvents_stageutility), "RefillStages")]
    internal static class RallySlotsPatch
    {
        private static bool Prefix(List<CustomButtonStages> ___customButtonStages, ref List<int> ___AllStagesInLocation)
        {
            if (GameModeManager.GetRallyDataCurrentGameMode().CurrentArea != AreaManager.Areas.CUSTOM) return true;
            int stages = AreaManager.AreaDictionary[AreaManager.Areas.CUSTOM].stageList.Count, slots = ___customButtonStages.Count;
            if (stages <= slots) return true;
            ___AllStagesInLocation = Enumerable.Range(0, stages).ToList();
            for (int i = 0; i < slots; i++) ___customButtonStages[i].SetupNavigation(i, slots - 1, ___customButtonStages);
            return false;
        }
    }
}
