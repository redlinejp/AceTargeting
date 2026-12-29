using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal bool ConfirmedLock(Unit target)
        {
            Acquisition cursor;
            return target && acquiring.TryGetValue(target,out cursor) && cursor.Confirmed;
        }

        internal Unit HudPrimary(Aircraft plane,WeaponStation current)
        {
            return !NativeMapActive && Owns(plane,current) && primary ?
                primary : Selected(plane);
        }

    }
}
