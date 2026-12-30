using System.Collections.Generic;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        private readonly List<Unit> designations = new List<Unit>(), saved = new List<Unit>();

        private Aircraft mapOwner;
        private readonly List<Unit> manualMapTargets = new List<Unit>();
        private readonly HashSet<Unit> manuallyRemoved = new HashSet<Unit>();
        private bool syncingMap;
        internal bool NativeMapActive { get { return mapOwner && manualMapTargets.Count > 0; } }

        // Turning the companion on in flight must not appropriate an existing
        // stock queue. As with a map click, the pilot clears it in the game.
        internal void PreserveNativeQueue()
        {
            Aircraft pilot;
            if(!GameManager.GetLocalAircraft(out pilot) || !pilot || pilot.disabled || !pilot.weaponManager)return;
            var queue=pilot.weaponManager.GetTargetList();
            if(queue==null)return;
            foreach(var unit in queue)
                if(unit && !unit.disabled && !manualMapTargets.Contains(unit))manualMapTargets.Add(unit);
            if(manualMapTargets.Count>0)mapOwner=pilot;
        }
        private Unit flightPrimary;
        private readonly List<Building> sightedBuildings = new List<Building>();
        internal IEnumerable<Building> SelectedBuildings { get { return sightedBuildings; } }

        internal void ObserveMapPick(Unit unit)
        {
            Aircraft plane;
            if (!DynamicMap.mapMaximized || !unit || !GameManager.GetLocalAircraft(out plane) ||
                !plane || !plane.weaponManager || !plane.weaponManager.CheckIsTarget(unit)) return;
            if (mapOwner != plane) manualMapTargets.Clear();
            if (!manualMapTargets.Contains(unit)) manualMapTargets.Add(unit);
            mapOwner = plane;
            if (NativeSelection(plane)) { ClearArcadeState(); return; }
            if (!Enabled || owner != plane) return;

            // Drop the outgoing flight group once. Preserve the clicked contact, accepted by stock,
            // and any native targets that predated our group. Stock owns ordering from here on.
            foreach (var previous in designations)
                if (previous && previous != unit && !saved.Contains(previous) && plane.weaponManager.CheckIsTarget(previous))
                    CombatHUD.i.DeSelectUnit(previous);
            ClearArcadeState();
        }

        internal void ClearFlightGroup()
        {
            if (syncingMap || !Enabled || NativeMapActive || !owner || NativeSelection(owner)) return;
            saved.Clear();
            designations.Clear();
            Sync(designations);
            ClearArcadeState();
        }

        internal void ObserveMapRemoval(Unit unit)
        {
            // In 0.34.6 the live-aircraft Shift-click branch clears the map icon alone.
            // Finish that explicit removal through the game's flight HUD.
            if (!Enabled || !DynamicMap.mapMaximized || !unit || PilotUsesNative()) return;
            if (NativeMapActive)
            {
                if (mapOwner.weaponManager.CheckIsTarget(unit)) CombatHUD.i.DeSelectUnit(unit);
                manualMapTargets.Remove(unit);
                if (manualMapTargets.Count == 0) mapOwner = null;
                return;
            }
            if (!owner || !designations.Contains(unit)) return;
            ForgetDesignation(unit);
            if (owner.weaponManager.CheckIsTarget(unit)) CombatHUD.i.DeSelectUnit(unit);
            nextScan = 0;
        }

        // The restore list belongs to the pilot. Never resurrect an explicit
        // removal when assistance ends, even if it predates this weapon.
        private void ForgetDesignation(Unit unit)
        {
            saved.Remove(unit);
            manuallyRemoved.Add(unit);
            if (primary != unit) return;
            primary = null;
            flightPrimary = null;
            acquisitionRequested = false;
        }

        // A weapon change or plugin shutdown can run before the next tick.
        // Only compare entries we last published. A temporarily hidden pilot
        // selection in the saved list was never a deselection.
        private bool ObserveRemovals()
        {
            if (syncingMap) return false;
            bool removed = false;
            foreach (var unit in designations)
            {
                if (unit && !unit.disabled && owner.weaponManager.CheckIsTarget(unit)) continue;
                ForgetDesignation(unit);
                removed = true;
            }
            return removed;
        }

        private void PruneBuildings()
        {
            sightedBuildings.RemoveAll(b => !b || b.disabled || !designations.Contains(b));
        }

        private void FinishAssignment()
        {
            expired.Clear();
            foreach (var pair in acquiring) if (!slots.Contains(pair.Value)) expired.Add(pair.Key);
            foreach (var unit in expired) acquiring.Remove(unit);
            PruneBuildings();
            Sync(designations);
            nextScan = Time.time + .08f;
        }

        private void Sync(List<Unit> desired)
        {
            var wm = owner.weaponManager;
            var list = wm.GetTargetList();
            bool same = list.Count == desired.Count;
            for (int i = 0; same && i < list.Count; i++) same = list[i] == desired[i];
            if (same && (desired.Count == 0 || NativeMapActive || DynamicMap.mapMaximized)) return;
            syncingMap = true;
            try
            {
                var markers = (Dictionary<Unit, HUDUnitMarker>)MarkerLookup.GetValue(CombatHUD.i);
                if (same)
                {
                    // A contact can get a new marker or map icon after the lock.
                    // Repair missing presentation only. Do not rewrite the weapon
                    // list, replay selection audio, or notify the network.
                    foreach (var unit in desired)
                        if (unit && !unit.disabled) HudMapSelection.Set(markers,unit,true);
                    return;
                }
                foreach (var unit in list)
                    if (unit && !desired.Contains(unit)) HudMapSelection.Set(markers,unit,false);
                list.Clear();
                foreach (var unit in desired)
                {
                    if (!unit || unit.disabled) continue;
                    list.Add(unit);
                    HudMapSelection.Set(markers,unit,true);
                }
                if (wm.currentWeaponStation != null) wm.TargetListChanged();
            }
            finally { syncingMap = false; }
        }

        internal void Reset()
        {
            try
            {
                if (owner && owner.weaponManager && !NativeSelection(owner) && CombatHUD.i &&
                    (Aircraft)HudAircraft.GetValue(CombatHUD.i) == owner)
                {
                    ObserveRemovals();
                    Sync(saved);
                }
            }
            finally { ClearArcadeState(); }
        }

        private void ClearArcadeState()
        {
            manuallyRemoved.Clear();
            owner = null; station = null; profile = Profile.Native; primary = null; acquisitionRequested = false;
            rangePrefab = null; rangeEstimates.Clear();

            sightedBuildings.Clear(); groupStarted = false; flightPrimary = null;
            tapCenter = tapNose = null;
            visited.Clear(); cycleStation = null; cyclePlane = null; saved.Clear(); slots.Clear(); acquiring.Clear(); designations.Clear(); candidates.Clear();
        }
    }
}
