namespace AceTargeting
{
    // Settings owned by AceTargeting. The HUD can open an editor for the same values.
    internal enum OffscreenRule { Adaptive, EmptyView, VisibleOnly }
    internal struct TargetChoices
    {
        internal bool Enabled,PreferAttackers,StartMulti;
        internal OffscreenRule Offscreen;
        internal static TargetChoices Defaults
        {
            get{return new TargetChoices{Enabled=true,PreferAttackers=true,StartMulti=true,Offscreen=OffscreenRule.Adaptive};}
        }
        internal bool Same(TargetChoices other)
        {
            return Enabled==other.Enabled && PreferAttackers==other.PreferAttackers &&
                StartMulti==other.StartMulti && Offscreen==other.Offscreen;
        }
    }
    internal interface ITargetingSettings
    {
        TargetChoices Current {get;}
        void Save(TargetChoices choices);
    }
}
