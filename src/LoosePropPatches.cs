using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace ArtOfRallyStages
{
    /// <summary>
    /// Las piezas sueltas y ligeras de un tramo (las señales) se portan como los banderines del juego: quietas
    /// hasta que el coche las golpea, suenan y no lo dañan. El resto lo hace el juego: apartarlas del coche
    /// tras el golpe y devolverlas a su sitio al reiniciar.
    /// </summary>
    [HarmonyPatch(typeof(ModPropPhysics))]
    internal static class LoosePropPatches
    {
        /// <summary>En kilos. Las más pesadas chocan de verdad.</summary>
        private const float Light = 10f;

        [HarmonyPatch(nameof(ModPropPhysics.Init)), HarmonyPostfix]
        private static void AfterInit(ModPropPhysics __instance, Rigidbody rigidbody)
        {
            // Las piezas del propio juego ya llevan su etiqueta.
            if (rigidbody.mass > Light || !__instance.CompareTag(Tags.UNTAGGED)) return;
            __instance.gameObject.tag = Tags.METALPINGSFX;
            rigidbody.isKinematic = true;
            __instance.StartCoroutine(SleepWhenReady(rigidbody));
        }

        /// <summary>Dormida, una pieza no se cae ni en cuesta; la despierta el golpe.</summary>
        private static IEnumerator SleepWhenReady(Rigidbody body)
        {
            yield return new WaitForFixedUpdate();
            body.isKinematic = false;
            body.Sleep();
        }

        [HarmonyPatch("OnResetEnd"), HarmonyPostfix]
        private static void AfterReset(ModPropPhysics __instance, Rigidbody ___rb)
        {
            if (___rb.mass > Light || !__instance.CompareTag(Tags.METALPINGSFX)) return;
            // Sin esto, la física aún no sabe que ha vuelto a su sitio y, dormida, no se entera.
            Physics.SyncTransforms();
            ___rb.Sleep();
        }
    }
}
