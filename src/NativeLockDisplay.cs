using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace AceTargeting
{
    // Change only the question the marker renderer asks. Never patch the
    // weapon manager itself, its queue, the sensor data or the marker job.
    [HarmonyPatch(typeof(PhysicalHUDMarkerManager),"SetupMarkerForUnit")]
    internal static class NativeLockDisplay
    {
        internal static bool ForMarker(WeaponManager manager, Unit unit)
        {
            bool selected = manager.CheckIsTarget(unit);
            if (!selected) return false;
            var mode = ArcadeTargeting.Current;
            return mode==null || !FlightviewLink.ShowMarkers || mode.ShowSelected(manager,unit,selected);
        }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input)
        {
            var check = AccessTools.Method(typeof(WeaponManager),"CheckIsTarget");
            var display = AccessTools.Method(typeof(NativeLockDisplay),"ForMarker");
            foreach (var op in input)
            {
                if ((op.opcode == OpCodes.Callvirt || op.opcode == OpCodes.Call) && Equals(op.operand,check))
                {
                    // Same stack shape. Preserve the original branch labels and blocks.
                    op.opcode = OpCodes.Call;
                    op.operand = display;
                }
                yield return op;
            }
        }
    }

    // The legacy renderer caches selection color until the next click. A
    // pending primary can acquire without a click. Leave its actual selected
    // flag alone so input, the map and the primary cue still work.
    [HarmonyPatch(typeof(HUDUnitMarker),"UpdatePosition")]
    internal static class LegacyLockDisplay
    {
        private static HUDUnitMarker pending;

        internal static void Restore()
        {
            var prior = pending;
            pending = null;
            if (prior == null || !prior.selected || !prior.image) return;
            var context = NuclearOption.UIStyleSystem.ThemeManager.Active;
            var theme = context ? context.ColorTheme : null;
            if (theme) prior.image.color = theme.HudUnitSelected;
        }

        private static void Postfix(HUDUnitMarker __instance, Color ___color, float ___opacity,
            bool ___outdated, bool ___maximized)
        {
            if (!__instance.selected || !__instance.image)
            {
                if (pending == __instance) pending = null;
                return;
            }
            var mode = ArcadeTargeting.Current;
            Aircraft plane;
            if (mode==null || !FlightviewLink.ShowMarkers || !GameManager.GetLocalAircraft(out plane) || !plane ||
                mode.ShowSelected(plane.weaponManager,__instance.unit,true))
            {
                if (pending == __instance) Restore();
                return;
            }
            if (pending != __instance) { Restore(); pending = __instance; }
            ___color.a = ___opacity * (___outdated && !___maximized ? .5f : 1f);
            __instance.image.color = ___color;
        }
    }
}
