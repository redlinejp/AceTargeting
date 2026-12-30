using System;
using System.Collections.Generic;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        private struct Candidate
        {
            internal Unit Unit;
            internal float Angle, Distance;
            internal bool InArc, InRange, InEnvelope, Armed, PreferredSurface;
            internal GroundThreat Threat;
            internal bool RearSelection;
            internal UnitMapIcon Marker;
            internal TrackingInfo Track;
            internal Vector3 Position;
        }

        private readonly List<Candidate> candidates = new List<Candidate>();

        private static readonly RaycastHit[] sightHits = new RaycastHit[32];

        private Missile rangePrefab;
        private readonly Dictionary<Unit,float> rangeEstimates = new Dictionary<Unit,float>();
        private float nextRangeUpdate;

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
                    distance, unit.speed, out noEscape);
            }
            return range;
        }

        private void AddTracked(UnitMapIcon marker, Transform basis, Profile rules)
        {
            var track = MapContacts.Track(marker);
            AddCandidate(marker.unit, MapContacts.Position(marker, track), basis, rules, marker, track);
        }

        private void AddCandidate(Unit unit, Vector3 position, Transform basis, Profile rules,
            UnitMapIcon marker = null, TrackingInfo track = null)
        {
            var delta = position - basis.position;
            float distance = delta.magnitude, angle = Vector3.Angle(basis.forward, delta);
            // Only background candidates use the range cache. Re-evaluate the selected
            // contact and held locks at scan time, including the scan on Fire.
            bool inRange = distance <= (unit == primary || CompletedMultiLock(unit) ? CalculateRange(unit, position, distance) : WeaponRange(unit, position, distance));
            if (inRange)
            {
                var limits = station.WeaponInfo.targetRequirements;
                inRange = distance >= limits.minRange && distance <= limits.maxRange;
            }
            bool inArc = angle <= station.WeaponInfo.targetRequirements.minAlignment;
            candidates.Add(new Candidate { Unit = unit, Marker = marker, Track = track, Distance = distance, Angle = angle, Position = position, InRange = inRange,
                PreferredSurface = rules == Profile.Strike && !(unit is Missile) && !IsAirborneAircraft(unit),
                InArc = inArc, Threat = rules == Profile.Strike && inRange ? ThreatToPlayer(unit, owner, distance) : GroundThreat.None,
                Armed = unit is Missile || IsArmed(unit), InEnvelope = inRange && (inArc || (rules == Profile.Strike && flightPrimary == unit)) });
        }

        private void Scan(Aircraft plane, Profile rules, bool select = false)
        {
            candidates.Clear();
            if (Time.time >= nextRangeUpdate) { rangeEstimates.Clear(); nextRangeUpdate = Time.time + 1f; }
            var hq = plane.NetworkHQ;
            var map = DynamicMap.i;
            if (!hq || !map || map.mapIcons == null) return;
            foreach (var icon in map.mapIcons)
            {
                var marker = icon as UnitMapIcon;
                if (!MapContacts.Visible(marker)) continue;
                var unit = marker.unit;
                var faction = MapContacts.Faction(unit);
                if (!faction || faction == hq) continue;
                var round = unit as Missile;
                if (round && !round.GetComponentInChildren<OpticalSeekerCruiseMissile>(true)) continue;
                // A visible map contact can exist without an active legacy HUD marker.
                if (rules == Profile.Air && !round && !IsAirborneAircraft(unit)) continue;
                AddTracked(marker, plane.transform, rules);
            }
            if (rules == Profile.Strike) ScanBuildings(plane, rules, select);
            candidates.Sort(Rank);
        }

        // Buildings may be visible from the cockpit before the game's map supplies a unit icon.
        // Only a Select gesture surveys the scene. Between taps only maintain chosen buildings.
        private void ScanBuildings(Aircraft plane, Profile rules, bool select)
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
                if (!MapContacts.TryGet(building, out icon))
                    AddCandidate(building, BuildingPoint(building), plane.transform, rules);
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
    }
}
