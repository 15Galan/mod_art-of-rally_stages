using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Los menús eligen el país por su posición en la lista. Sin el DLC de Australia la lista tiene uno
    /// menos, y la posición de los tramos propios es la de Australia, que no está: el menú fallaría.
    /// Se cambian las llamadas de los menús, no RallyData.SetArea, porque el resto del juego le pasa el
    /// país de verdad.
    /// </summary>
    [HarmonyPatch]
    internal static class AreaIndexPatch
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
            return code.MethodReplacer(SetArea, AccessTools.Method(typeof(AreaIndexPatch), nameof(SetAreaByPosition)));
        }

        private static void SetAreaByPosition(RallyData rally, int position)
        {
            var area = (AreaManager.Areas)position;
            bool missing = area == AreaManager.Areas.AUSTRALIA && !AreaManager.AreaDictionary.ContainsKey(area);
            rally.CurrentArea = missing ? AreaManager.Areas.CUSTOM : area;
        }
    }
}
