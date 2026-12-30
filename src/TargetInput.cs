using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal void Dispatch(FlightShortcuts shortcuts)
        {
            if(!Enabled || NativeMapActive)return;
            var input=GameManager.playerInput;
            if(shortcuts.Pressed(Command.Select) &&
                (input==null || (!input.GetButton("Select") && !input.GetButtonUp("Select"))))Cycle();

            // The native long press and the direct alternative share one edge.
            if((input!=null && input.GetButtonTimedPressDown("Next Weapon",PlayerSettings.pressDelay)) ||
                (shortcuts.Pressed(Command.Multi) && (input==null || !input.GetButton("Next Weapon"))))
                ToggleMulti();
        }
    }
}
