namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        // The flight queue also contains a pilot's pending designation. It
        // drives the native primary readout, but it is not a completed lock.
        // Use the same confirmation as the shot planner, including held
        // assignments. Being temporarily unable to shoot is not lock loss.
        internal bool ShowSelected(WeaponManager manager, Unit unit, bool selected)
        {
            if (!selected || !Enabled || !Guided || !acquisitionRequested ||
                NativeMapActive || DynamicMap.mapMaximized || !owner || owner.disabled ||
                owner.weaponManager != manager || !manager || manager.currentWeaponStation != station)
                return selected;
            Acquisition slot;
            return unit && !unit.disabled && acquiring.TryGetValue(unit,out slot) && slot.Confirmed;
        }
    }
}
