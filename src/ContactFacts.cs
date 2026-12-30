using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal static Unit Selected(Aircraft plane)
        {
            var weapons = plane.weaponManager;
            if (!weapons) return null;
            var list = weapons.GetTargetList();
            return list != null && list.Count > 0 ? list[0] : null;
        }

        // A station may have multiple independently aimed weapons. The host's
        // station summary reports only the last item it visited.
        internal static bool StationTargets(WeaponStation station, Aircraft player)
        {
            if (station == null || station.Cargo || station.Ammo <= 0 || !station.WeaponInfo) return false;
            if (station.Turrets != null)
                foreach (var turret in station.Turrets)
                    if (turret && turret.GetTarget() == player) return true;
            if (station.Weapons != null)
                foreach (var weapon in station.Weapons)
                    if (weapon && weapon.GetTarget() == player) return true;
            return false;
        }

        internal static FactionHQ BuildingOwner(Building building)
        {
            if (building.NetworkHQ) return building.NetworkHQ;
            var airbase = building.GetAirbase();
            return airbase ? airbase.CurrentHQ : null;
        }

        internal static Vector3 BuildingPoint(Building building)
        {
            var collider = building.GetComponentInChildren<Collider>();
            return collider ? collider.bounds.center : building.transform.position;
        }

        internal static bool TargetingPlayer(Unit unit, Aircraft plane)
        {
            // Nuclear Option 0.34.6 updates this list for both local AI and
            // replicated aircraft. A general threat rating is not a designation.
            var aircraft = unit as Aircraft;
            return aircraft && aircraft.weaponManager && aircraft.weaponManager.CheckIsTarget(plane) &&
                !aircraft.IsLanded();
        }

        internal static bool OnScreen(Camera camera, Vector3 position)
        {
            var screen = camera.WorldToScreenPoint(position);
            return screen.z > 0 && camera.pixelRect.Contains(new Vector2(screen.x, screen.y));
        }

        internal static FactionHQ Faction(Unit unit)
        {
            var building = unit as Building;
            if (building) return BuildingOwner(building);
            if (unit.NetworkHQ) return unit.NetworkHQ;
            var round = unit as Missile;
            return round && round.owner ? round.owner.NetworkHQ : null;
        }

        private static bool Excluded(Unit unit)
        {
            var selector = TargetListSelector.i;
            return selector && selector.CheckExclusions(unit);
        }
    }
}
