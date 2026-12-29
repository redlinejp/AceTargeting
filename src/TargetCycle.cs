using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        // Focus is intentionally much smaller than the visible area. Aim only wins
        // when pointed at a contact. Merely changing the order at the edge is not a tap.
        private const float FocusHeight = .05f;
        // Dot threshold for three degrees from the aircraft nose.
        private const float NoseCosine = .998629535f;
        private const float ReaimDegrees = 1.5f;
        private Vector3 tapLook, tapForward;
        private Unit tapCenter, tapNose;

        private struct TapOption
        {
            internal int Index;
            internal Unit Unit;
            internal float Offset, Alignment, Distance, Role;
            internal bool Offscreen, TargetingUs, Armed;

            internal bool Nearer(TapOption other)
            {
                if (other.Unit == null) return true;
                if (Distance != other.Distance) return Distance < other.Distance;
                if (Role != other.Role) return Role > other.Role;
                return Unit.GetInstanceID() < other.Unit.GetInstanceID();
            }

            internal bool MoreCentered(TapOption other)
            {
                if (other.Unit == null) return true;
                if (Offset != other.Offset) return Offset < other.Offset;
                return Nearer(other);
            }
        }

        // One pass collects both the current round and the next wrap. Stable IDs
        // break ties regardless of map iteration order. No sort or per-frame copy.
        private struct TapRound
        {
            internal TapOption Center, Normal, Attacker, VisibleAttacker, Rear, ArmedRear;

            internal void Offer(TapOption c)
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
                if (Normal.Unit == null || (c.Role != Normal.Role ? c.Role > Normal.Role : c.MoreCentered(Normal)))
                    Normal = c;
            }

            internal TapOption Next(TapOption viewCenter,OffscreenRule rule)
            {
                if(rule==OffscreenRule.EmptyView && viewCenter.Unit!=null)
                    return VisibleAttacker.Unit!=null ? VisibleAttacker : Normal;
                if (Attacker.Unit != null) return Attacker;
                // A swap behind the plane must not shrink the cycle to just the
                // nearest rear contact. Compare against the live centered marker.
                if (viewCenter.Unit == null) return ArmedRear.Unit != null ? ArmedRear : Rear;
                if (Rear.Unit != null && Rear.Distance < viewCenter.Distance) return Rear;
                return Normal;
            }
        }

        private int NextNearby(Unit current, Aircraft plane, bool requireEnvelope = false)
        {
            return ChooseContact(current, plane, requireEnvelope, false);
        }

        private int ChooseContact(Unit current, Aircraft plane, bool requireEnvelope, bool preview)
        {
            var view = CameraStateManager.i;
            if (!view || !view.mainCamera) return -1;
            var active = plane.weaponManager.currentWeaponStation;
            // A surviving group member can become primary between taps.
            bool continuing = current && plane == cyclePlane && active == cycleStation &&
                (visited.Contains(current) || (acquisitionRequested && visited.Count > 0));
            bool single = !requireEnvelope && IsSingleMissile(profile);
            var camera = view.mainCamera;
            var rect = camera.pixelRect;
            var look = camera.transform.forward;
            var forward = plane.transform.forward;
            var origin = plane.transform.position;
            Vector2 aim = requireEnvelope ? (Vector2)camera.WorldToScreenPoint(origin + forward * 4000f) : rect.center;
            float radius = rect.height * FocusHeight;
            bool turned = continuing && Vector3.Angle(forward, tapForward) >= ReaimDegrees;
            TapRound fresh = new TapRound(), others = new TapRound();
            TapOption center = new TapOption(), nose = new TapOption(), present = new TapOption();
            for (int i = 0; i < candidates.Count; ++i)
            {
                var c = candidates[i];
                if (!c.Unit || c.Unit.disabled || (requireEnvelope && (!c.InEnvelope || acquiring.ContainsKey(c.Unit)))) continue;
                // Reproject moving contacts between scans against the pose used by the HUD.
                if (preview && !ReferenceEquals(c.Marker, null))
                {
                    if (!MapContacts.Visible(c.Marker) || c.Marker.unit != c.Unit) continue;
                    c.Position = MapContacts.Position(c.Marker, c.Track);
                }
                var screen = camera.WorldToScreenPoint(c.Position);
                var point = new Vector2(screen.x, screen.y);
                bool visible = screen.z > 0 && rect.Contains(point);
                if (!visible && Choices.Offscreen==OffscreenRule.VisibleOnly) continue;
                bool targeting = Choices.PreferAttackers && !requireEnvelope && c.Compatible && TargetingPlayer(c.Unit, plane) &&
                    (c.Track == null || c.Track.Observed());
                var delta = c.Position - origin;
                float distance = delta.magnitude;
                float along = Vector3.Dot(forward, delta);
                bool aligned = distance > 0 && along >= distance * NoseCosine;
                bool rear = along < 0;
                if (!visible)
                {
                    // A deliberate turn during free look can put the nose outside
                    // the viewport. Only observed contacts may enter through here.
                    if (requireEnvelope || !c.Compatible) continue;
                    bool behind = rear && (single || IsAirborneAircraft(c.Unit));
                    if (!targeting && !behind && !aligned) continue;
                    if (!c.Marker) continue;
                }
                var item = new TapOption {
                    Index = i, Unit = c.Unit, Distance = distance, Role = c.RoleScore,
                    Offset = (point - aim).sqrMagnitude, Offscreen = !visible,
                    TargetingUs = targeting, Armed = !visible && (c.Armed || c.Unit is Missile || IsArmed(c.Unit))
                };
                if (visible && item.MoreCentered(center)) center = item;
                if (aligned)
                {
                    item.Alignment = along / distance;
                    if (nose.Unit == null || item.Alignment > nose.Alignment ||
                        (item.Alignment == nose.Alignment && item.Nearer(nose))) nose = item;
                }
                if (!visible && !targeting && !rear) continue;
                if (continuing && c.Unit == current) { present = item; continue; }
                others.Offer(item);
                if (!continuing || !visited.Contains(c.Unit)) fresh.Offer(item);
            }

            if (Choices.Offscreen==OffscreenRule.EmptyView && center.Unit!=null && nose.Offscreen)
                nose=default(TapOption);
            bool restart = !continuing;
            TapOption pick;
            if (restart)
                pick = center.Unit != null ? center : others.Next(center,Choices.Offscreen);
            else
            {
                bool hasView = center.Unit != null;
                if (turned && nose.Unit != null && nose.Unit != current && nose.Unit != tapNose)
                    pick = nose;
                else if (hasView && center.Unit != current && center.Offset <= radius * radius &&
                    (!visited.Contains(center.Unit) || (center.Unit != tapCenter && Vector3.Angle(look, tapLook) >= ReaimDegrees)))
                    pick = center;
                else if (nose.Unit != null && !nose.Offscreen && nose.Unit != current && !visited.Contains(nose.Unit))
                    pick = nose;
                else
                {
                    pick = fresh.Next(center,Choices.Offscreen);
                    if (pick.Unit == null)
                    {
                        restart = true;
                        pick = others.Center.Unit != null ? others.Center : others.Next(center,Choices.Offscreen);
                        if (pick.Unit == null) pick = present;
                    }
                }
            }
            if (pick.Unit == null) return -1;
            if (!preview)
            {
                if (restart) visited.Clear();
                else visited.Add(current);
                visited.Add(pick.Unit);
                cyclePlane = plane;
                cycleStation = active;
                tapLook = look;
                tapForward = forward;
                tapCenter = center.Offset <= radius * radius ? center.Unit : null;
                tapNose = nose.Unit;
                var chosen = candidates[pick.Index];
                chosen.RearSelection = pick.Offscreen;
                candidates[pick.Index] = chosen;
            }
            return pick.Index;
        }
    }
}
