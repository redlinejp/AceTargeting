using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal static ArcadeTargeting Current {get;set;}
        internal bool Enabled;
        // Every other station belongs to Nuclear Option. Check the live weapon,
        // including on the frame of a switch before our next update.
        private enum Profile { Native, Air, Strike }

        private static Profile For(WeaponStation current)
        {
            var info = current == null || current.Cargo ? null : current.WeaponInfo;
            if (!info || !info.missile || info.bomb || info.glideBomb || info.laserGuided || info.nuclear)
                return Profile.Native;
            switch (info.name)
            {
                case "AAM2_info": return Profile.Air;
                case "info_AGM1": case "info_AGM2": return Profile.Strike;
                default: return Profile.Native;
            }
        }

        private static readonly FieldInfo HudAircraft = AccessTools.Field(typeof(CombatHUD), "aircraft");
        private static readonly FieldInfo MarkerLookup = AccessTools.Field(typeof(CombatHUD), "markerLookup");
        private Aircraft owner;
        private WeaponStation station;
        private Profile profile;
        private Unit primary;
        private bool acquisitionRequested;
        private readonly HashSet<Unit> visited = new HashSet<Unit>();
        private WeaponStation cycleStation;
        private Aircraft cyclePlane;
        private float nextScan;
        private int previousAmmo;
        private Aircraft modeOwner;
        internal TargetChoices Choices=TargetChoices.Defaults;
        private bool multiEnabled, groupStarted;

        private bool NativeSelection(Aircraft plane)
        {
            if (!plane || plane.disabled || !plane.weaponManager ||
                !(modeOwner == plane ? multiEnabled : Choices.StartMulti)) return true;
            return For(plane.weaponManager.currentWeaponStation) == Profile.Native;
        }

        internal void ApplyChoices(TargetChoices choices)
        {
            // StartMulti applies to the next aircraft. Editing the order of
            // future picks must never rebuild an existing group.
            Choices = choices;
        }

        internal bool PilotUsesNative()
        {
            Aircraft local;
            return !GameManager.GetLocalAircraft(out local) || NativeSelection(local);
        }
        private static readonly MethodInfo NativeSelect = AccessTools.Method(typeof(CombatHUD), "TargetSelect");
        internal bool Multi { get { return Owns(owner,station); } }

        internal void ToggleMulti()
        {
            Tick(true);
            Aircraft plane;
            if (!Enabled || NativeMapActive || DynamicMap.mapMaximized || !GameManager.GetLocalAircraft(out plane) ||
                !plane || plane.disabled || !plane.weaponManager || plane != modeOwner || !CombatHUD.i ||
                (Aircraft)HudAircraft.GetValue(CombatHUD.i) != plane) return;
            var current = plane.weaponManager.currentWeaponStation;
            if (For(current) == Profile.Native) return;
            if (multiEnabled)
            {
                // Retire only our automatic secondaries. Keep the pilot's
                // primary and all pre-existing manual designations.
                if (Owns(plane,current))
                    foreach (var unit in designations)
                        if (unit && unit != primary && !saved.Contains(unit) && plane.weaponManager.CheckIsTarget(unit))
                            CombatHUD.i.DeSelectUnit(unit);
                ClearArcadeState();
                multiEnabled = false;
                return;
            }
            multiEnabled = true;
            Tick(true,true);
        }
        internal bool Owns(Aircraft a, WeaponStation s)
        {
            return Enabled && multiEnabled && !NativeMapActive && owner && owner == a && !owner.disabled &&
                owner.weaponManager && station == s && owner.weaponManager.currentWeaponStation == s &&
                profile != Profile.Native && For(s) == profile;
        }

        internal void Tick(bool force = false, bool expandNative = false)
        {
            Aircraft plane;
            if (!Enabled || !GameManager.GetLocalAircraft(out plane) || !plane || plane.disabled || !plane.weaponManager ||
                !CombatHUD.i || (Aircraft)HudAircraft.GetValue(CombatHUD.i) != plane)
            {
                if (profile != Profile.Native) Reset();
                if (!Enabled || !modeOwner || modeOwner.disabled) { modeOwner = null; }
                if ((mapOwner && mapOwner.disabled) || (!mapOwner && manualMapTargets.Count != 0))
                { mapOwner = null; manualMapTargets.Clear(); }
                return;
            }
            if (modeOwner != plane) { modeOwner = plane; multiEnabled = Choices.StartMulti; }
            if (mapOwner != plane) { mapOwner = null; manualMapTargets.Clear(); }
            if (NativeMapActive)
            {
                for (int i = manualMapTargets.Count - 1; i >= 0; --i)
                {
                    var unit = manualMapTargets[i];
                    if (!unit || unit.disabled || !plane.weaponManager.CheckIsTarget(unit)) manualMapTargets.RemoveAt(i);
                }
                if (manualMapTargets.Count > 0) return;
                mapOwner = null;
            }
            var current = plane.weaponManager.currentWeaponStation;
            var rules = multiEnabled ? For(current) : Profile.Native;
            if (rules == Profile.Native)
            {
                // A station change leaves the live game queue untouched.
                if (profile != Profile.Native) ClearArcadeState();
                return;
            }
            bool entering = owner != plane;
            if (entering)
            {
                Reset(); owner = plane;
                saved.AddRange(owner.weaponManager.GetTargetList());
                if (saved.Count > 0) primary = saved[0];
            }
            if (ObserveRemovals()) force = true;
            if (station == current && previousAmmo > current.Ammo && acquisitionRequested) force = true;
            if (station != current || profile != rules)
            {
                groupStarted = false; flightPrimary = null; visited.Clear();
                acquisitionRequested = false;
                station = current; profile = rules; acquiring.Clear(); slots.Clear(); force = true;
                var info = current.WeaponInfo;
                rangePrefab = info.weaponPrefab
                    ? info.weaponPrefab.GetComponent<Missile>() : null;
                if (rangePrefab && !rangePrefab.GetComponent<MissileSeeker>()) rangePrefab = null;
                rangeEstimates.Clear();
            }
            if (entering && saved.Count > 0)
            {
                // A deliberate toggle may expand a single eligible designation.
                // Never collapse a native group or silently substitute a contact.
                if (saved.Count == 1) Scan(plane, rules);
                if (saved.Count != 1 || !candidates.Exists(c => c.Unit == primary))
                {
                    PreserveNativeQueue();
                    ClearArcadeState();
                    return;
                }
                acquisitionRequested = true;
                groupStarted = expandNative;
            }
            if (rules == Profile.Strike && !acquisitionRequested)
            {
                // A designation can come from the native flight HUD before multi-lock is enabled.
                var targets = plane.weaponManager.GetTargetList();
                if (targets.Count > 0 && targets[0] && !targets[0].disabled)
                {
                    primary = targets[0];
                    acquisitionRequested = true;
                    force = true;
                }
            }
            previousAmmo = current.Ammo;
            if (force || Time.time >= nextScan) AssignContacts(false);
            ConfirmAssignments();
        }

        internal Action<Aircraft,Unit> PilotPicked;

        private void ReportPick(Aircraft plane,Unit previous,Unit next)
        {
            if(PilotPicked!=null && plane && plane.weaponManager && next && !next.disabled &&
                next!=previous && plane.weaponManager.CheckIsTarget(next))
                PilotPicked(plane,next);
        }

        internal bool Cycle()
        {
            Tick(true);
            if (!Enabled || NativeMapActive) return false;
            if (profile == Profile.Native)
            {
                // Only the optional Select shortcut takes this route. The
                // player's ordinary button already goes straight to the game.
                Aircraft plane;
                if (!GameManager.GetLocalAircraft(out plane) || !plane || plane.disabled || !plane.weaponManager ||
                    !CombatHUD.i || (Aircraft)HudAircraft.GetValue(CombatHUD.i) != plane ||
                    !NativeSelection(plane) || NativeSelect == null || BootHandler.IsBooting || DynamicMap.mapMaximized ||
                    !GameManager.flightControlsEnabled || Time.timeScale <= 0 || TargetMenu.Active) return false;
                NativeSelect.Invoke(CombatHUD.i, new object[] { false });
                return true;
            }
            var previous=primary;
            AssignContacts(true);
            ConfirmAssignments();
            ReportPick(owner,previous,primary);
            return true;
        }

    }
}
