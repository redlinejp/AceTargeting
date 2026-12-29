using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal static ArcadeTargeting Current {get;set;}
        internal bool Enabled;
        internal sealed class Acquisition
        {
            internal Unit Unit {get;set;}
            internal bool Confirmed {get;set;}
        }

        private enum Domain { Air, Surface, Ship, AirAndSurface }
        private enum LockMode { Unguided, Single, Multi }
        private sealed class Profile
        {
            internal readonly Domain Domain;
            internal readonly LockMode Mode;
            internal Profile(Domain domain, LockMode mode = LockMode.Single)
            {
                Domain = domain;
                Mode = mode;
            }
        }

        // Station families decide which contacts to suggest. The selected store owns
        // its actual launch envelope. All laser-guided rockets are manual designators.
        private static readonly Profile AirIntercept = new Profile(Domain.Air);
        private static readonly Profile GroupAir = new Profile(Domain.Air, LockMode.Multi);
        private static readonly Profile Surface = new Profile(Domain.Surface);
        private static readonly Profile GroupStrike = new Profile(Domain.AirAndSurface, LockMode.Multi);
        private static readonly Profile AntiShip = new Profile(Domain.Ship);
        private static readonly Profile LaserRocket = new Profile(Domain.AirAndSurface);
        private static readonly Profile GuidedBomb = new Profile(Domain.Surface);
        private static readonly Profile FreeBomb = new Profile(Domain.Surface, LockMode.Unguided);

        private static Profile For(WeaponInfo w)
        {
            if (!w) return null;
            if (w.glideBomb) return w.name == "info_bomb_glide1" ? GroupStrike : GuidedBomb;
            if (w.bomb) return HasBombGuidance(w) ? GuidedBomb : FreeBomb;
            if (w.laserGuided) return LaserRocket;
            switch (w.name)
            {
                case "AAM3_info": case "info_missile_ufo": return AirIntercept;
                case "info_SAM_IR1": case "AAM1_info": return AirIntercept;
                case "AAM2_info": return GroupAir;
                case "AAM4_info": return AirIntercept;
                case "info_AIR-2_Genie": return AirIntercept;
                case "info_AGM1": case "info_AGM2": return GroupStrike;
                case "info_AShM1": case "AShM2_info": return AntiShip;
            }
            if (!w.missile) return null;
            if (w.nuclear) return Surface;
            return w.effectiveness.antiAir > w.effectiveness.antiSurface && w.effectiveness.antiAir > w.effectiveness.antiRadar ? AirIntercept : Surface;
        }

        private struct Candidate
        {
            internal Unit Unit;
            internal float Angle, Distance;
            internal bool InArc, InRange, InEnvelope, Compatible, Armed, PreferredSurface;
            internal GroundThreat Threat;
            internal float RoleScore;
            internal bool RearSelection;
            internal UnitMapIcon Marker;
            internal TrackingInfo Track;
            internal Vector3 Position;
        }

        private static readonly FieldInfo HudAircraft = AccessTools.Field(typeof(CombatHUD), "aircraft");
        private static readonly FieldInfo MarkerLookup = AccessTools.Field(typeof(CombatHUD), "markerLookup");
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<Unit> designations = new List<Unit>(), saved = new List<Unit>();
        private readonly List<Acquisition> slots = new List<Acquisition>();
        internal IReadOnlyList<Acquisition> LockSlots { get { return slots; } }
        private static readonly RaycastHit[] sightHits = new RaycastHit[32];
        private readonly List<Unit> priorCompleted = new List<Unit>();
        private readonly List<Unit> expired = new List<Unit>();
        private readonly Dictionary<Unit, Acquisition> acquiring = new Dictionary<Unit, Acquisition>();
        private Aircraft mapOwner;
        private readonly List<Unit> manualMapTargets = new List<Unit>();
        private readonly HashSet<Unit> manuallyRemoved = new HashSet<Unit>();
        private bool syncingMap;
        internal bool NativeMapActive { get { return mapOwner && manualMapTargets.Count > 0; } }
        private Aircraft owner;
        private WeaponStation station;
        private Profile profile;
        private Unit primary;
        private bool acquisitionRequested;
        private Missile rangePrefab;
        private readonly Dictionary<Unit,float> rangeEstimates = new Dictionary<Unit,float>();
        private float nextRangeUpdate;
        private readonly HashSet<Unit> visited = new HashSet<Unit>();
        private WeaponStation cycleStation;
        private Aircraft cyclePlane;
        private float nextScan;
        private int previousAmmo;
        internal bool Guided { get { return profile != null && profile.Mode != LockMode.Unguided; } }
        private Aircraft modeOwner;
        internal TargetChoices Choices=TargetChoices.Defaults;
        private bool multiEnabled, groupStarted;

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
        private static bool IsMultiSurface(Profile rules) { return rules == GroupStrike; }
        private static bool IsAgm(Profile rules) { return rules == GroupStrike || rules == Surface; }
        private static bool SupportsFlightPrimary(Profile rules) { return IsAgm(rules); }
        internal bool RocketStation { get { return profile == LaserRocket; } }
        internal bool MultiCapable { get { return profile != null && profile.Mode == LockMode.Multi; } }
        internal bool Multi { get { return multiEnabled && MultiCapable; } }

        internal void ToggleMulti()
        {
            Tick(true);
            if (!Enabled || !MultiCapable) return;
            bool expandLock = !multiEnabled && acquisitionRequested && primary && !primary.disabled;
            multiEnabled = !multiEnabled;
            if (!acquisitionRequested || !primary || primary.disabled) visited.Clear();
            groupStarted = expandLock;
            Tick(true);
        }
        internal bool Owns(Aircraft a, WeaponStation s) { return Enabled && owner && owner == a && station == s && profile != null; }

        internal static bool IsAirborneAircraft(Unit unit)
        {
            var aircraft = unit as Aircraft;
            return aircraft && !aircraft.IsLanded();
        }

        private static int Rank(Candidate a, Candidate b)
        {
            int order = b.Armed.CompareTo(a.Armed);
            if (order == 0) order = b.PreferredSurface.CompareTo(a.PreferredSurface);
            if (order == 0) order = b.Threat.CompareTo(a.Threat);
            if (order == 0) order = a.Angle.CompareTo(b.Angle);
            if (order == 0) order = a.Distance.CompareTo(b.Distance);
            return order != 0 ? order : a.Unit.GetInstanceID().CompareTo(b.Unit.GetInstanceID());
        }

        private enum GroundThreat { None, InAntiAirRange, TargetingPlayer }

        private static GroundThreat ThreatToPlayer(Unit unit, Aircraft player, float distance)
        {
            if (!(unit is GroundVehicle) || unit.weaponStations == null) return GroundThreat.None;
            var threat = GroundThreat.None;
            foreach (var station in unit.weaponStations)
            {
                if (station == null || station.Cargo || station.Ammo <= 0 || !station.WeaponInfo) continue;
                if (StationTargets(station, player)) return GroundThreat.TargetingPlayer;
                var info = station.WeaponInfo;
                if (info.effectiveness.antiAir > 0 && distance >= info.targetRequirements.minRange &&
                    distance <= info.targetRequirements.maxRange) threat = GroundThreat.InAntiAirRange;
            }
            return threat;
        }

        internal static bool IsArmed(Unit unit)
        {
            if (unit.weaponStations == null) return false;
            foreach (var station in unit.weaponStations)
            {
                if (station == null || station.Cargo || station.Ammo <= 0) continue;
                var info = station.WeaponInfo;
                if (!info || info.cargo || info.jammer || info.troops || info.sling) continue;
                var role = info.effectiveness;
                if (info.gun || info.missile || info.bomb || info.glideBomb || info.laserGuided || info.energy ||
                    info.pierceDamage > 0 || info.blastDamage > 0 || role.antiAir > 0 || role.antiSurface > 0 ||
                    role.antiRadar > 0 || role.antiMissile > 0) return true;
            }
            return false;
        }

        private float WeaponRange(Unit unit, Vector3 position, float distance)
        {
            float range;
            if (rangeEstimates.TryGetValue(unit, out range)) return range;
            range = CalculateRange(unit, position, distance);
            rangeEstimates[unit] = range;
            return range;
        }

        private float CalculateRange(Unit unit, Vector3 position, float distance)
        {
            var info = station.WeaponInfo;
            float range = info.targetRequirements.maxRange;
            if (rangePrefab)
            {
                float noEscape;
                range = rangePrefab.CalcRange(owner.speed, owner.GlobalPosition().y, position.ToGlobalPosition().y,
                    distance, info.laserGuided ? 0f : unit.speed, out noEscape);
            }
            return range;
        }

        private bool IsSingleMissile(Profile rules)
        {
            return rules != null && rules != LaserRocket && rules.Mode != LockMode.Unguided && !Multi &&
                station != null && station.WeaponInfo && station.WeaponInfo.missile;
        }

        private static float SingleRoleScore(Profile rules, WeaponInfo store, Unit unit)
        {
            var round = unit as Missile;
            var identity = unit.definition ? unit.definition.typeIdentity : default(TypeIdentity);
            var effectiveness = store.effectiveness;
            if (round)
            {
                if (rules.Domain == Domain.Ship) return 0;
                var weapon = RoundWeapon(round);
                if (IsAircraftAirToAir(round, weapon)) return 0;
                bool cruise = round.GetComponentInChildren<OpticalSeekerCruiseMissile>(true);
                if (!cruise && !IsMissileWeapon(weapon)) return 0;
                // Keep the established cruise-missile intercept for stores profiled as air-to-air.
                if (cruise && rules.Domain == Domain.Air && effectiveness.antiMissile <= 0) return .01f;
                return effectiveness.antiMissile * (identity.missile > 0 ? identity.missile : 1f);
            }
            if (rules.Domain == Domain.Ship) return unit is Ship ? 1f : 0;
            bool airborne = IsAirborneAircraft(unit);
            // Use the relevant components of RoleIdentity.OpportunityAgainst.
            // A landed aircraft is a surface contact regardless of its prefab rating.
            float radar = effectiveness.antiRadar * identity.radar;
            return radar + (airborne
                ? effectiveness.antiAir * (identity.air > 0 ? identity.air : 1f)
                : effectiveness.antiSurface * (identity.surface > 0 ? identity.surface : 1f));
        }

        // Both HUDLaserGuidedState and PhysicalHUDLaserGuidedState use this distance-dependent half angle.
        private const float RocketDegreesPerMetre = .002f;

        internal static float RocketHalfAngle(WeaponInfo weapon, float distance)
        {
            var limits = weapon.targetRequirements;
            return Mathf.Min(limits.minAlignment, Mathf.Max(distance, limits.minRange) * RocketDegreesPerMetre);
        }

        private void AddTracked(UnitMapIcon marker, Transform basis, Profile rules, bool compatible, float roleScore = 0)
        {
            var track = MapContacts.Track(marker);
            AddCandidate(marker.unit, MapContacts.Position(marker, track), basis, rules, compatible, roleScore, marker, track);
        }

        private void AddCandidate(Unit unit, Vector3 position, Transform basis, Profile rules, bool compatible = true, float roleScore = 0,
            UnitMapIcon marker = null, TrackingInfo track = null)
        {
            var delta = position - basis.position;
            float distance = delta.magnitude, angle = Vector3.Angle(basis.forward, delta);
            // Only background candidates use the range cache. Re-evaluate the selected
            // contact and held locks at scan time, including the scan on Fire.
            bool inRange = rules != null && rules.Mode != LockMode.Unguided &&
                distance <= (unit == primary || CompletedMultiLock(unit) || (rules == LaserRocket && acquiring.ContainsKey(unit)) ? CalculateRange(unit, position, distance) : WeaponRange(unit, position, distance));
            if (inRange && (Multi || rules == LaserRocket))
            {
                var limits = station.WeaponInfo.targetRequirements;
                inRange = distance >= limits.minRange && distance <= limits.maxRange;
            }
            bool inArc = rules != null && angle <= (rules == LaserRocket ?
                RocketHalfAngle(station.WeaponInfo, distance) : station.WeaponInfo.targetRequirements.minAlignment);
            candidates.Add(new Candidate { Unit = unit, Marker = marker, Track = track, Distance = distance, Angle = angle, Position = position, InRange = inRange, Compatible = compatible, RoleScore = roleScore,
                PreferredSurface = Multi && rules.Domain == Domain.AirAndSurface && !(unit is Missile) && !IsAirborneAircraft(unit),
                InArc = inArc, Threat = IsMultiSurface(rules) && Multi && inRange ? ThreatToPlayer(unit, owner, distance) : GroundThreat.None,
                Armed = Multi && (unit is Missile || IsArmed(unit)), InEnvelope = compatible && inRange && (inArc || (SupportsFlightPrimary(rules) && flightPrimary == unit)) });
        }

        private void Scan(Aircraft plane, Profile rules, bool select = false)
        {
            candidates.Clear();
            if (Time.time >= nextRangeUpdate) { rangeEstimates.Clear(); nextRangeUpdate = Time.time + 1f; }
            var hq = plane.NetworkHQ;
            var map = DynamicMap.i;
            if (!hq || !map || map.mapIcons == null) return;
            var singleStore = IsSingleMissile(rules) ? station.WeaponInfo : null;
            foreach (var icon in map.mapIcons)
            {
                var marker = icon as UnitMapIcon;
                if (!MapContacts.Visible(marker)) continue;
                var unit = marker.unit;
                var faction = MapContacts.Faction(unit);
                if (!faction || faction == hq) continue;
                if (singleStore)
                {
                    float score = SingleRoleScore(rules, singleStore, unit);
                    if (score > 0) AddTracked(marker, plane.transform, rules, true, score);
                    continue;
                }
                var round = unit as Missile;
                if (round && !round.GetComponentInChildren<OpticalSeekerCruiseMissile>(true)) continue;
                // A visible map contact can exist without an active legacy HUD marker.
                bool compatible = rules == null || rules.Domain == Domain.AirAndSurface || (rules.Domain == Domain.Ship ? unit is Ship :
                    (rules.Domain == Domain.Air) == (round || IsAirborneAircraft(unit)));
                if (!compatible && !(SupportsFlightPrimary(rules) && (select || unit == primary || unit == flightPrimary))) continue;
                AddTracked(marker, plane.transform, rules, compatible);
            }
            if (rules == LaserRocket || IsAgm(rules))
                ScanBuildings(plane, rules, select, singleStore);
            candidates.Sort(Rank);
        }

        // Buildings may be visible from the cockpit before the game's map supplies a unit icon.
        // Only a Select gesture surveys the scene. Between taps only maintain chosen buildings.
        private void ScanBuildings(Aircraft plane, Profile rules, bool select, WeaponInfo singleStore)
        {
            var view = CameraStateManager.i;
            if (!view || !view.mainCamera) return;
            var camera = view.mainCamera;
            if (select)
            {
                foreach (var unit in UnitRegistry.allUnits)
                {
                    var building = unit as Building;
                    if (!building || building.disabled || !building.gameObject.activeInHierarchy || sightedBuildings.Contains(building)) continue;
                    var side = BuildingOwner(building);
                    if (!side || side == plane.NetworkHQ || building.persistentID == PersistentID.None) continue;
                    UnitMapIcon icon;
                    if (MapContacts.TryGet(building, out icon)) continue;
                    Vector3 point = BuildingPoint(building);
                    if (camera.WorldToScreenPoint(point).z > camera.farClipPlane || !MapContacts.OnScreen(camera, point) || !ClearSight(plane, building, camera.transform.position, point)) continue;
                    sightedBuildings.Add(building);
                }
            }
            foreach (var building in sightedBuildings)
            {
                if (!building || building.disabled || !BuildingOwner(building) || BuildingOwner(building) == plane.NetworkHQ) continue;
                UnitMapIcon icon;
                float score = singleStore ? SingleRoleScore(rules, singleStore, building) : 0;
                if ((!singleStore || score > 0) && !MapContacts.TryGet(building, out icon))
                    AddCandidate(building, BuildingPoint(building), plane.transform, rules, true, score);
            }
        }

        private static bool ClearSight(Aircraft plane, Unit target, Vector3 origin, Vector3 point)
        {
            var delta = point - origin;
            var hits = sightHits;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, hits, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            float nearest = float.PositiveInfinity;
            bool visible = true;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || hit.transform.IsChildOf(plane.transform)) continue;
                nearest = hit.distance;
                visible = hit.transform.IsChildOf(target.transform);
            }
            return visible;
        }

        private void Assign(Candidate c)
        {
            Acquisition slot;
            if (!acquiring.TryGetValue(c.Unit, out slot))
            {
                slot = new Acquisition { Unit = c.Unit };
                acquiring.Add(c.Unit, slot);
            }
            slots.Add(slot);
        }

        private bool CompletedMultiLock(Unit unit)
        {
            Acquisition slot;
            return Multi && acquiring.TryGetValue(unit, out slot) && slot.Confirmed;
        }

        private bool TryAssignSecondary(Candidate c)
        {
            // Explicit designations can wait outside reach. Spare slots require both store limits
            // and a current per-contact range estimate, including the scan immediately before Fire.
            var limits = station.WeaponInfo.targetRequirements;
            if (!c.Compatible || !(c.Distance >= limits.minRange && c.Distance <= limits.maxRange)) return false;
            if (Multi)
            {
                var view = CameraStateManager.i;
                if (manuallyRemoved.Contains(c.Unit) || !(c.Distance <= CalculateRange(c.Unit, c.Position, c.Distance))) return false;
                if (!CompletedMultiLock(c.Unit) && (!view || !view.mainCamera ||
                    !MapContacts.OnScreen(view.mainCamera, c.Position))) return false;
            }
            else if (!c.InEnvelope || !(c.Distance <= CalculateRange(c.Unit, c.Position, c.Distance))) return false;
            Assign(c);
            return true;
        }

        private void ConfirmAssignments()
        {
            // No animation may delay or authorize firing. A unit is assigned when
            // the native manager accepts it. Guidance is checked afresh at Fire.
            foreach (var slot in slots)
                slot.Confirmed = slot.Unit && !slot.Unit.disabled && owner.weaponManager.CheckIsTarget(slot.Unit);
        }

        // A tap buys exactly one designation. Retain the same object, order and
        // progress on every later scan. Firing snapshots only launchable members.
        private void AssignManualRockets(bool select)
        {
            designations.Clear();
            int kept = 0;
            for (int i = 0; i < slots.Count; ++i)
            {
                var slot = slots[i];
                var unit = slot.Unit;
                bool tracked = false;
                if (unit && !unit.disabled && !manuallyRemoved.Contains(unit) &&
                    owner.weaponManager.CheckIsTarget(unit))
                {
                    foreach (var c in candidates)
                        if (c.Unit == unit && c.Compatible) { tracked = true; break; }
                }
                if (!tracked) { acquiring.Remove(unit); continue; }
                slots[kept++] = slot;
                designations.Add(unit);
            }
            if (slots.Count > kept) slots.RemoveRange(kept, slots.Count - kept);
            primary = kept > 0 ? slots[0].Unit : null;
            if (select && kept < station.GetAmmoTotal())
            {
                int index = NextNearby(primary, owner, true);
                if (index >= 0)
                {
                    var pick = candidates[index];
                    manuallyRemoved.Remove(pick.Unit);
                    Assign(pick);
                    designations.Add(pick.Unit);
                    if (!primary) primary = pick.Unit;
                }
            }
            acquisitionRequested = primary != null;
            FinishAssignment();
        }


        private bool TryAssignPrimary(Candidate candidate)
        {
            if (!candidate.InEnvelope && !(candidate.Compatible && candidate.InRange && CompletedMultiLock(candidate.Unit))) return false;
            if (Multi && !(candidate.Distance <= CalculateRange(candidate.Unit, candidate.Position, candidate.Distance))) return false;
            Assign(candidate);
            return true;
        }

        // A completed assignment belongs to the host selection, not the ammo counter.
        // A missing/disabled/friendly contact is excluded by Scan; a stock deselection
        // is authoritative even if the unit still appears on the map.
        private bool Hold(Candidate c)
        {
            Acquisition slot;
            return c.Compatible && c.Unit && !c.Unit.disabled && !manuallyRemoved.Contains(c.Unit) &&
                acquiring.TryGetValue(c.Unit, out slot) && slot.Confirmed &&
                owner.weaponManager.CheckIsTarget(c.Unit);
        }

        private void AssignContacts(bool cycle)
        {
            if (RocketStation && cycle) rangeEstimates.Clear();
            Scan(owner, profile, cycle);
            if (RocketStation) { AssignManualRockets(cycle); return; }
            var previousPrimary = primary;
            if (cycle)
            {
                int next = NextNearby(primary, owner);
                if (next < 0) { PruneBuildings(); return; }
                if (Multi) groupStarted = true;
                manuallyRemoved.Clear();
                var chosen = candidates[next];
                primary = chosen.Unit;
                if (SupportsFlightPrimary(profile))
                {
                    // A previous manual primary becomes an ordinary secondary on this same input.
                    if (flightPrimary && flightPrimary != primary)
                    {
                        int previous = candidates.FindIndex(c => c.Unit == flightPrimary);
                        if (previous >= 0)
                        {
                            var old = candidates[previous];
                            old.InEnvelope = old.Compatible && old.InRange && old.InArc;
                            candidates[previous] = old;
                        }
                    }
                    flightPrimary = chosen.RearSelection ? null : primary;
                    chosen.InEnvelope = chosen.Compatible && chosen.InRange && (!chosen.RearSelection || chosen.InArc);
                    candidates[next] = chosen;
                    candidates.Sort(Rank);
                }
                acquisitionRequested = true;
            }
            // Reserve valid completed contacts before spending a slot on a new
            // acquisition. A magazine shrinking cannot evict a completed cursor.
            priorCompleted.Clear();
            if (Multi && groupStarted)
                foreach (var slot in slots)
                    if (slot.Confirmed) priorCompleted.Add(slot.Unit);
            slots.Clear();
            designations.Clear();
            int index = candidates.FindIndex(c => c.Unit == primary);
            foreach (var unit in priorCompleted)
            {
                if (unit == primary) continue;
                int survivor = candidates.FindIndex(c => c.Unit == unit);
                if (survivor >= 0 && Hold(candidates[survivor])) designations.Add(unit);
            }
            int capacity = Multi && groupStarted ? station.GetAmmoTotal() : Guided ? Mathf.Min(1, station.GetAmmoLoaded()) : 0;
            if (index >= 0)
            {
                var chosen = candidates[index];
                if (acquisitionRequested && Hold(chosen)) Assign(chosen);
                else if (acquisitionRequested && capacity > 0)
                {
                    bool full = designations.Count >= capacity;
                    bool move = cycle && previousPrimary != primary;
                    // A manual replacement consumes exactly one free or released slot.
                    bool pending = acquiring.ContainsKey(primary);
                    Acquisition outgoing;
                    bool reuse = move && previousPrimary && acquiring.TryGetValue(previousPrimary, out outgoing) &&
                                 !outgoing.Confirmed;
                    if ((!full || move || pending) && TryAssignPrimary(chosen) && full && move && !pending && !reuse)
                    {
                        if (!designations.Remove(previousPrimary)) designations.RemoveAt(designations.Count - 1);
                    }
                }
            }
            // Reuse the original objects and order, including after a partial reload.
            foreach (var held in designations) slots.Add(acquiring[held]);
            if (index >= 0) designations.Insert(0, primary);
            if (index < 0)
            {
                flightPrimary = null;
                primary = designations.Count > 0 ? designations[0] : null;
                acquisitionRequested = primary != null;
                if (!acquisitionRequested) groupStarted = false;
            }
            if (Multi && groupStarted && acquisitionRequested)
                foreach (var c in candidates)
                {
                    if (slots.Count >= capacity) break;
                    if (!designations.Contains(c.Unit) && TryAssignSecondary(c)) designations.Add(c.Unit);
                }
            FinishAssignment();
        }

        internal void ObserveMapPick(Unit unit)
        {
            Aircraft plane;
            if (!DynamicMap.mapMaximized || !unit || !GameManager.GetLocalAircraft(out plane) ||
                !plane || !plane.weaponManager || !plane.weaponManager.CheckIsTarget(unit)) return;
            if (mapOwner != plane) manualMapTargets.Clear();
            if (!manualMapTargets.Contains(unit)) manualMapTargets.Add(unit);
            mapOwner = plane;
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
            if (syncingMap || !Enabled || NativeMapActive || !owner) return;
            saved.Clear();
            designations.Clear();
            Sync(designations);
            ClearArcadeState();
        }

        internal void ObserveMapRemoval(Unit unit)
        {
            // In 0.34.6 the live-aircraft Shift-click branch clears the map icon alone.
            // Finish that explicit removal through the game's flight HUD.
            if (!Enabled || !DynamicMap.mapMaximized || !unit) return;
            if (NativeMapActive)
            {
                if (mapOwner.weaponManager.CheckIsTarget(unit)) CombatHUD.i.DeSelectUnit(unit);
                manualMapTargets.Remove(unit);
                if (manualMapTargets.Count == 0) mapOwner = null;
                return;
            }
            if (!owner || !designations.Contains(unit)) return;
            manuallyRemoved.Add(unit);
            if (primary == unit) { primary = null; flightPrimary = null; }
            if (owner.weaponManager.CheckIsTarget(unit)) CombatHUD.i.DeSelectUnit(unit);
            nextScan = 0;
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
            if (owner && owner.weaponManager && CombatHUD.i && (Aircraft)HudAircraft.GetValue(CombatHUD.i) == owner) Sync(saved);
            ClearArcadeState();
        }

        private void ClearArcadeState()
        {
            manuallyRemoved.Clear();
            owner = null; station = null; profile = null; primary = null; acquisitionRequested = false;
            rangePrefab = null; rangeEstimates.Clear();

            sightedBuildings.Clear(); groupStarted = false; flightPrimary = null;
            tapCenter = tapNose = null;
            visited.Clear(); cycleStation = null; cyclePlane = null; saved.Clear(); slots.Clear(); acquiring.Clear(); designations.Clear(); candidates.Clear();
        }

        internal void Tick(bool force = false)
        {
            Aircraft plane;
            if (!Enabled || !GameManager.GetLocalAircraft(out plane) || !plane || plane.disabled || !plane.weaponManager ||
                !CombatHUD.i || (Aircraft)HudAircraft.GetValue(CombatHUD.i) != plane)
            {
                if (profile != null) Reset();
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
            var rules = owner == plane && current == station ? profile :
                current == null || current.Cargo ? null : For(current.WeaponInfo);
            if (rules == null) { if (profile != null) Reset(); return; }
            if (owner != plane)
            {
                Reset(); owner = plane;
                saved.AddRange(owner.weaponManager.GetTargetList());
                if (saved.Count > 0) primary = saved[0];
            }
            if (station == current && !syncingMap)
            {
                foreach (var unit in designations)
                {
                    if (unit && !unit.disabled && plane.weaponManager.CheckIsTarget(unit)) continue;
                    if (unit) manuallyRemoved.Add(unit);
                    if (primary == unit) { primary = null; flightPrimary = null; acquisitionRequested = false; }
                    force = true;
                }
            }
            if (station == current && previousAmmo > current.Ammo && acquisitionRequested) force = true;
            if (station != current)
            {
                groupStarted = false; flightPrimary = null; visited.Clear();
                acquisitionRequested = false;
                station = current; profile = rules; acquiring.Clear(); slots.Clear(); force = true;
                var info = current.WeaponInfo;
                rangePrefab = rules.Mode != LockMode.Unguided && (info.missile || info.laserGuided || info.glideBomb) && info.weaponPrefab
                    ? info.weaponPrefab.GetComponent<Missile>() : null;
                if (rangePrefab && !rangePrefab.GetComponent<MissileSeeker>()) rangePrefab = null;
                rangeEstimates.Clear();
            }
            if (rules == GroupStrike && !acquisitionRequested)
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

        internal bool Cycle()
        {
            Tick(true);
            if (!Enabled || NativeMapActive) return false;
            if (profile == null)
            {
                Aircraft plane;
                if (!GameManager.GetLocalAircraft(out plane) || !plane || plane.disabled || !plane.weaponManager ||
                    !CombatHUD.i || (Aircraft)HudAircraft.GetValue(CombatHUD.i) != plane) return false;
                Scan(plane, null);
                if (candidates.Count > 0)
                {
                    var current = Selected(plane);
                    int index = NextNearby(current, plane);
                    if (index < 0) return true;
                    var next = candidates[index].Unit;
                    CombatHUD.i.DeselectAll(false);
                    CombatHUD.i.SelectUnit(next);
                }
                return true;
            }
            AssignContacts(true); ConfirmAssignments(); return true;
        }

        // Mirror the native HUD release checks per contact. Acquisition and launch readiness are separate.
        internal string GuidanceHint(Unit target)
        {
            if (!target || station == null || !station.WeaponInfo) return null;
            var info = station.WeaponInfo;
            if (!Multi && !RocketStation && !info.missile && !info.glideBomb) return null;
            foreach (var c in candidates)
            {
                if (c.Unit != target) continue;
                if (!c.Compatible) return "NO LOCK";
                var req = station.WeaponInfo.targetRequirements;
                if (RocketStation)
                {
                    if (c.Distance > req.maxRange || (c.Distance >= req.minRange && !c.InRange)) return "OUT OF RANGE";
                    if (!c.InArc) return "OUT OF ARC";
                    if (!owner.NetworkHQ.IsTargetLased(target)) return "NOT LASED";
                    if (c.Distance < req.minRange) return "TOO CLOSE";
                    return null;
                }
                if (c.Distance < req.minRange) return "TOO CLOSE";
                if (!c.InRange) return "OUT OF RANGE";
                if (c.Angle > req.minAlignment) return "OUT OF ARC";
                if (owner.speed < req.minOwnerSpeed) return "TOO SLOW";
                if (Multi && profile == GroupAir && !owner.NetworkHQ.IsTargetBeingTracked(target)) return "NO TRACK";
                return null;
            }
            return "NO TRACK";
        }

        private bool SingleInEnvelope(Unit unit)
        {
            foreach (var c in candidates)
                if (c.Unit == unit) return c.InEnvelope;
            return false;
        }

        private int ReadyRounds(List<Unit> shot)
        {
            int count = 0, loaded = station.GetAmmoLoaded();
            foreach (var slot in slots)
            {
                if (count >= loaded) break;
                if (!slot.Confirmed || !slot.Unit || slot.Unit.disabled || GuidanceHint(slot.Unit) != null) continue;
                if (!Multi && !RocketStation && !SingleInEnvelope(slot.Unit)) continue;
                if (shot != null) shot.Add(slot.Unit);
                ++count;
            }
            return count;
        }

        // The contact marks and SHOOT share a capacity-limited result on this draw.
        // Never share the scratch list with the game's delayed launch calls.
        internal string Status(List<Unit> ready)
        {
            if (!Guided || !acquisitionRequested || !primary) return null;
            if ((Multi || RocketStation ? station.GetAmmoTotal() : station.Ammo) <= 0) return "EMPTY";
            if (station.GetAmmoLoaded() <= 0) return "RELOAD";
            if (station.SafetyIsOn(owner)) return "SAFE";
            if (!station.Ready()) return "RELOAD";
            if (Multi || RocketStation)
            {
                int count = ReadyRounds(ready);
                if (count > 0) return RocketStation && slots.Count == 1 ? "SHOOT" : "SHOOT ×" + count;
                string reason = GuidanceHint(primary);
                if (reason != null) return reason;
                return slots.Count > 0 ? null : "OUT OF ARC";
            }
            if (station.WeaponInfo.missile || station.WeaponInfo.glideBomb)
            {
                string reason = GuidanceHint(primary);
                if (reason != null) return reason;
            }
            else foreach (var c in candidates)
                if (c.Unit == primary)
                {
                    if (!c.Compatible) return "NO LOCK";
                    if (!c.InRange) return "OUT OF RANGE";
                }
            if (ReadyRounds(ready) > 0) return "SHOOT";
            if (!RocketStation && !SingleInEnvelope(primary)) return "OUT OF ARC";
            if (slots.Count != 0) return null;
            return "OUT OF ARC";
        }

        internal bool Prepare(WeaponManager wm, out List<Unit> shot)
        {
            shot = null;
            Aircraft local;
            if (!Enabled || !GameManager.GetLocalAircraft(out local) || !local || local.weaponManager != wm) return true;
            Tick(true);
            if (!owner || owner.weaponManager != wm || profile == null) return true;
            shot = new List<Unit>();
            ReadyRounds(shot);
            // An empty list takes Nuclear Option's ordinary single, forward launch path.
            var weapon = station.WeaponInfo;
            return !Guided || shot.Count > 0 || weapon.missile || weapon.laserGuided || weapon.bomb || weapon.glideBomb;
        }
    }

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
            if (mode==null || !mode.Enabled)return;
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
            if (mode==null || !mode.Enabled)return;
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
            if (TargetMenu.Active) return false;
            if (mode.NativeMapActive)
            {
                mode.Tick();
                if (mode.NativeMapActive) return true;
            }
            // 0.35 delivers a release even when an earlier hold had no target
            // or its tracked object disappeared. Do not turn it into a designation.
            if(BootHandler.IsBooting || !GameManager.flightControlsEnabled || Time.timeScale<=0)return false;
            if (!__0)
            {
                var input=GameManager.playerInput;
                if(input!=null && input.GetButtonTimedPressUp("Select",PlayerSettings.pressDelay))return false;
                return !FlightviewLink.Tap(mode);
            }
            if (FlightviewLink.BeginHold()) return false;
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
