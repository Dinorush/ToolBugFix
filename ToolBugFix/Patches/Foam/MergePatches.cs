using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using LevelGeneration;
using SNetwork;
using System;
using System.Collections;
using UnityEngine;

namespace ToolBugFix.Patches.Foam
{
    internal static class MergePatches
    {
        [HarmonyPatch(typeof(GlueGunProjectile), nameof(GlueGunProjectile.SyncMergeToNothing))]
        [HarmonyPrefix]
        private static bool Pre_MergeToNothing(GlueGunProjectile __instance)
        {
            __instance.m_collider.enabled = false;
            __instance.m_expanding = false;
            __instance.StartCoroutine(DecayBlob(__instance).WrapToIl2Cpp());
            return false;
        }

        [HarmonyPatch(typeof(GlueGunProjectile), nameof(GlueGunProjectile.RemoveFromVolume))]
        [HarmonyPrefix]
        private static bool Pre_RemoveFromVolume(GlueGunProjectile __instance, float volRem, ref float __result)
        {
            if (!SNet.IsMaster) return true;

            var volumeDesc = __instance.m_volumeDesc;
            float totalVolume = volumeDesc.expandVolume + volumeDesc.volume;
            if (volRem < totalVolume) return true;

            __result = volRem - totalVolume;
            volumeDesc.expandVolume = 0;
            volumeDesc.volume = 0;
            __instance.m_volumeDesc = volumeDesc;
            ProjectileManager.WantToMergeGlueToNothing(__instance.SyncID);
            return false;
        }

        [HarmonyPatch(typeof(LG_WeakDoor_Destruction), nameof(LG_WeakDoor_Destruction.AddGlue))]
        [HarmonyPostfix]
        private static void Post_DoorAddGlue(LG_WeakDoor_Destruction __instance, bool isNewProjectile)
        {
            if (!isNewProjectile) return;

            float num = __instance.CalcAttachedGlueVolume();
            __instance.OnGlueLevelUpdate.Invoke(Mathf.Min(num / RundownManager.ActiveExpeditionBalanceData.GlueVolumeForDoorGlueMaxState, 1f));
        }

        private static IEnumerator DecayBlob(GlueGunProjectile __instance)
        {
            float elapsed = 0;
            float duration = 0.5f;

            float startScale = __instance.m_volumeDesc.currentScale * __instance.m_startScale;
            float scaleSpeed = __instance.m_scaleSpeed;

            double endValue = Math.Exp(-scaleSpeed * duration);
            double endMod = 1 / (1f - endValue);
            yield return null;
            elapsed += Clock.Delta;

            while (elapsed < duration)
            {
                if (__instance == null) break;

                float scale = (float) (startScale * endMod * (Math.Exp(-scaleSpeed * elapsed) - endValue));
                __instance.FeedScale(scale);
                yield return null;
                elapsed += Clock.Delta;
            }

            if (__instance != null && SNet.IsMaster)
                ProjectileManager.WantToDestroyGlue(__instance.SyncID);
        }
    }
}
