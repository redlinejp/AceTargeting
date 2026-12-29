using System.Collections.Generic;

namespace AceTargeting
{
    internal static class HudMapSelection
    {
        // The physical HUD can have a native map icon without a 2D HUD marker.
        // Match CombatHUD's second path, but never reselect an existing icon
        // just because the firing order changed.
        internal static void Set(Dictionary<Unit,HUDUnitMarker> markers,Unit unit,bool selected)
        {
            if(!unit)return;
            var map=DynamicMap.i;
            UnitMapIcon icon=null;
            bool hasIcon=map && map.selectedIcons!=null && DynamicMap.TryGetMapIcon(unit,out icon) && icon;
            bool onMap=hasIcon && map.selectedIcons.Contains(icon);
            HUDUnitMarker marker;
            if(markers!=null && markers.TryGetValue(unit,out marker) && marker!=null)
            {
                if(selected && (!marker.selected || (hasIcon && !onMap))) marker.SelectMarker();
                else if(!selected && marker.selected) marker.DeselectMarker();
                else if(!selected && onMap) map.DeselectIcon(unit);
                return;
            }
            if(!hasIcon || selected==onMap)return;
            if(selected)map.SelectIcon(unit);
            else map.DeselectIcon(unit);
        }
    }
}
