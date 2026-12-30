using System.Collections.Generic;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        // Mirror the native HUD release checks per contact. Acquisition and launch readiness are separate.
        internal string GuidanceHint(Unit target)
        {
            if (!target || station == null || !station.WeaponInfo) return null;
            foreach (var c in candidates)
            {
                if (c.Unit != target) continue;
                var req = station.WeaponInfo.targetRequirements;
                if (c.Distance < req.minRange) return "TOO CLOSE";
                if (!c.InRange) return "OUT OF RANGE";
                if (c.Angle > req.minAlignment) return "OUT OF ARC";
                if (owner.speed < req.minOwnerSpeed) return "TOO SLOW";
                if (profile == Profile.Air && !owner.NetworkHQ.IsTargetBeingTracked(target)) return "NO TRACK";
                return null;
            }
            return "NO TRACK";
        }

        private int ReadyRounds(List<Unit> shot)
        {
            int count = 0, loaded = station.GetAmmoLoaded();
            foreach (var slot in slots)
            {
                if (count >= loaded) break;
                if (!slot.Confirmed || !slot.Unit || slot.Unit.disabled || GuidanceHint(slot.Unit) != null) continue;
                if (shot != null) shot.Add(slot.Unit);
                ++count;
            }
            return count;
        }

        // The contact marks and SHOOT share a capacity-limited result on this draw.
        // Never share the scratch list with the game's delayed launch calls.
        internal string Status(List<Unit> ready)
        {
            if (!Multi || !acquisitionRequested || !primary) return null;
            if (station.GetAmmoTotal() <= 0) return "EMPTY";
            if (station.GetAmmoLoaded() <= 0) return "RELOAD";
            if (station.SafetyIsOn(owner)) return "SAFE";
            if (!station.Ready()) return "RELOAD";
            int count = ReadyRounds(ready);
            if (count > 0) return "SHOOT ×" + count;
            string reason = GuidanceHint(primary);
            if (reason != null) return reason;
            return slots.Count > 0 ? null : "OUT OF ARC";
        }

        internal bool Prepare(WeaponManager wm, out List<Unit> shot)
        {
            shot = null;
            Aircraft local;
            if (!Enabled || !GameManager.GetLocalAircraft(out local) || !local || local.weaponManager != wm || NativeSelection(local)) return true;
            Tick(true);
            if (!Multi || owner.weaponManager != wm || !groupStarted || !acquisitionRequested) return true;
            shot = new List<Unit>();
            ReadyRounds(shot);
            // An empty group uses the game's ordinary forward launch.
            return true;
        }
    }
}
