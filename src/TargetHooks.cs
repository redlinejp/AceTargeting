using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AceTargeting
{
    // Both mouse and bound map Select reach this branch after the stock cursor/Shift checks.
    [HarmonyPatch(typeof(UnitMapIcon), "<ClickIcon>g__Select|28_1")]
    internal static class ManualMapPick
    {
        private static void Postfix(UnitMapIcon __instance)
        {
            var mode=ArcadeTargeting.Current;
            if(mode!=null)mode.ObserveMapPick(__instance.unit);
        }
    }

    [HarmonyPatch(typeof(UnitMapIcon), "<ClickIcon>g__Deselect|28_0")]
    internal static class ManualMapRemoval
    {
        private static void Postfix(UnitMapIcon __instance)
        {
            var mode=ArcadeTargeting.Current;
            if(mode!=null)mode.ObserveMapRemoval(__instance.unit);
        }
    }

    [HarmonyPatch(typeof(DynamicMap), "UnselectAll")]
    internal static class MapClearSelection
    {
        private static void Postfix()
        {
            var mode=ArcadeTargeting.Current;
            if (mode==null || !mode.Enabled || mode.PilotUsesNative())return;
            if (DynamicMap.mapMaximized && mode.NativeMapActive && CombatHUD.i)
                CombatHUD.i.DeselectAll(false);
            else if (DynamicMap.mapMaximized) mode.ClearFlightGroup();
        }
    }

    [HarmonyPatch(typeof(DynamicMap), "DeselectAllIcons")]
    internal static class MapClearIcons
    {
        private static void Postfix()
        {
            var mode=ArcadeTargeting.Current;
            if (DynamicMap.mapMaximized && mode!=null)mode.ClearFlightGroup();
        }
    }

    [HarmonyPatch(typeof(CombatHUD), "DeselectAll")]
    internal static class HudTargetClear
    {
        private static void Postfix()
        {
            var mode = ArcadeTargeting.Current;
            if (mode==null || !mode.Enabled || mode.PilotUsesNative())return;
            if (mode.NativeMapActive) mode.Tick(true);
            else mode.ClearFlightGroup();
        }
    }

    [HarmonyPatch(typeof(CombatHUD), "TargetSelect")]
    internal static class ArcadeSelect
    {
        private static bool Prefix(bool __0)
        {
            var mode = ArcadeTargeting.Current;
            if (mode==null || !mode.Enabled || DynamicMap.mapMaximized) return true;
            // Never consume the game's tap, paint, or release outside multi-lock.
            if (mode.PilotUsesNative()) return true;
            if (TargetMenu.Active) return false;
            if (mode.NativeMapActive)
            {
                mode.Tick();
                if (mode.NativeMapActive) return true;
            }
            // A long press on an assisted weapon is not another tap on release.
            if(BootHandler.IsBooting || !GameManager.flightControlsEnabled || Time.timeScale<=0)return false;
            if (!__0)
            {
                var input=GameManager.playerInput;
                if(input!=null && input.GetButtonTimedPressUp("Select",PlayerSettings.pressDelay))return false;
                return !mode.Cycle();
            }
            mode.Tick();
            Aircraft plane;
            return !GameManager.GetLocalAircraft(out plane) || !plane || !plane.weaponManager ||
                !mode.Owns(plane, plane.weaponManager.currentWeaponStation);
        }
    }

    [HarmonyPatch(typeof(WeaponManager), "Fire")]
    internal static class ArcadeFire
    {
        // Each invocation owns its outgoing list. Native delayed salvos can retain it after Fire returns.
        private static bool Prepare(WeaponManager wm, out List<Unit> targets)
        {
            var mode=ArcadeTargeting.Current;
            if(mode!=null)return mode.Prepare(wm,out targets);
            targets=null;
            return true;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator il)
        {
            var shot = il.DeclareLocal(typeof(List<Unit>));
            var start = il.DefineLabel();
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldloca, shot);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ArcadeFire), "Prepare"));
            yield return new CodeInstruction(OpCodes.Brtrue, start);
            yield return new CodeInstruction(OpCodes.Ret);
            var targetList = AccessTools.Field(typeof(WeaponManager), "targetList");
            bool first = true, matched = false;
            foreach (var ins in code)
            {
                if (first) { ins.labels.Add(start); first = false; }
                if (ins.LoadsField(targetList))
                {
                    var original = new CodeInstruction(OpCodes.Ldloc, shot);
                    original.MoveLabelsFrom(ins);
                    yield return original;
                    ins.opcode = OpCodes.Call;
                    ins.operand = AccessTools.Method(typeof(ArcadeFire), "ForShot");
                    matched = true;
                }
                yield return ins;
            }
            if (!matched) throw new MissingFieldException("WeaponManager.Fire target list changed");
        }

        private static List<Unit> ForShot(WeaponManager wm, List<Unit> snapshot) { return snapshot ?? wm.GetTargetList(); }
    }
}
