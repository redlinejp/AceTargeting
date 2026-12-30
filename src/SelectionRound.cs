namespace AceTargeting
{
    // Contacts have already passed the sensor, compatibility and view filters.
    // Both the real selector and the sandboxed menu example run this ranking.
    internal struct SelectionRound<T> where T:class
    {
        internal struct Option
        {
            internal int Index;
            internal T Unit;
            internal int StableId;
            internal float Offset, Alignment, Distance;
            internal bool Offscreen, TargetingUs, Armed;

            internal bool Nearer(Option other)
            {
                if (other.Unit == null) return true;
                if (Distance != other.Distance) return Distance < other.Distance;
                return StableId < other.StableId;
            }

            internal bool MoreCentered(Option other)
            {
                if (other.Unit == null) return true;
                if (Offset != other.Offset) return Offset < other.Offset;
                return Nearer(other);
            }
        }

        // One pass collects both the current round and the next wrap. Stable IDs
        // break ties regardless of map iteration order. No sort or per-frame copy.
        internal Option Center, Attacker, VisibleAttacker, Rear, ArmedRear;

        internal void Offer(Option c)
        {
            if (c.TargetingUs && c.Nearer(Attacker)) Attacker = c;
            if (c.Offscreen)
            {
                if (c.Nearer(Rear)) Rear = c;
                if (c.Armed && c.Nearer(ArmedRear)) ArmedRear = c;
                return;
            }
            if (c.TargetingUs && c.Nearer(VisibleAttacker)) VisibleAttacker = c;
            if (c.MoreCentered(Center)) Center = c;
        }

        internal Option Next(Option viewCenter,OffscreenRule rule)
        {
            if(rule==OffscreenRule.EmptyView && viewCenter.Unit!=null)
                return VisibleAttacker.Unit!=null ? VisibleAttacker : Center;
            if (Attacker.Unit != null) return Attacker;
            // A swap behind the plane must not shrink the cycle to just the
            // nearest rear contact. Compare against the live centered marker.
            if (viewCenter.Unit == null) return ArmedRear.Unit != null ? ArmedRear : Rear;
            if (Rear.Unit != null && Rear.Distance < viewCenter.Distance) return Rear;
            return Center;
        }

        internal static Option Pick(OffscreenRule rule,bool continuing,Option center,Option nose,Option present,
            SelectionRound<T> fresh,SelectionRound<T> others,bool turnToNose,bool reaim,bool newNose,out bool restart)
        {
            restart=!continuing;
            if(restart)return center.Unit!=null?center:others.Next(center,rule);
            if(turnToNose)return nose;
            if(reaim)return center;
            if(newNose)return nose;
            var pick=fresh.Next(center,rule);
            if(pick.Unit!=null)return pick;
            restart=true;
            pick=others.Center.Unit!=null?others.Center:others.Next(center,rule);
            return pick.Unit!=null?pick:present;
        }
    }
}
