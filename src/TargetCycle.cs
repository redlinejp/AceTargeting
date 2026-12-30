using UnityEngine;
using TapRound=AceTargeting.SelectionRound<Unit>;
using TapOption=AceTargeting.SelectionRound<Unit>.Option;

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

        private int NextNearby(Unit current, Aircraft plane)
        {
            return ChooseContact(current, plane, false);
        }

        private int ChooseContact(Unit current, Aircraft plane, bool preview)
        {
            var view = CameraStateManager.i;
            if (!view || !view.mainCamera) return -1;
            var active = plane.weaponManager.currentWeaponStation;
            // A surviving group member can become primary between taps.
            bool continuing = current && plane == cyclePlane && active == cycleStation &&
                (visited.Contains(current) || (acquisitionRequested && visited.Count > 0));
            var camera = view.mainCamera;
            var rect = camera.pixelRect;
            var look = camera.transform.forward;
            var forward = plane.transform.forward;
            var origin = plane.transform.position;
            Vector2 aim = rect.center;
            float radius = rect.height * FocusHeight;
            bool turned = continuing && Vector3.Angle(forward, tapForward) >= ReaimDegrees;
            TapRound fresh = new TapRound(), others = new TapRound();
            TapOption center = new TapOption(), nose = new TapOption(), present = new TapOption();
            for (int i = 0; i < candidates.Count; ++i)
            {
                var c = candidates[i];
                if (!c.Unit || c.Unit.disabled) continue;
                // Reproject moving contacts between scans against the pose used by the HUD.
                if (preview && c.Track != null)
                {
                    TrackingInfo currentTrack;
                    var hq = plane.NetworkHQ;
                    if (!hq || hq.trackingDatabase == null ||
                        !hq.trackingDatabase.TryGetValue(c.Unit.persistentID, out currentTrack) ||
                        currentTrack != c.Track || Excluded(c.Unit)) continue;
                    c.Position = c.Track.GetPosition().ToLocalPosition();
                }
                var screen = camera.WorldToScreenPoint(c.Position);
                var point = new Vector2(screen.x, screen.y);
                bool visible = screen.z > 0 && rect.Contains(point);
                if (!visible && Choices.Offscreen==OffscreenRule.VisibleOnly) continue;
                bool targeting = Choices.PreferAttackers && TargetingPlayer(c.Unit, plane) &&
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
                    bool behind = rear && IsAirborneAircraft(c.Unit);
                    if (!targeting && !behind && !aligned) continue;
                    if (c.Track == null) continue;
                }
                var item = new TapOption {
                    Index = i, Unit = c.Unit, StableId = c.Unit.GetInstanceID(), Distance = distance,
                    Offset = (point - aim).sqrMagnitude, Offscreen = !visible,
                    TargetingUs = targeting, Armed = !visible && c.Armed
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
            bool restart;
            var pick=TapRound.Pick(Choices.Offscreen,continuing,center,nose,present,fresh,others,
                turned && nose.Unit != null && nose.Unit != current && nose.Unit != tapNose,
                continuing && center.Unit != null && center.Unit != current && center.Offset <= radius * radius &&
                    (!visited.Contains(center.Unit) || (center.Unit != tapCenter && Vector3.Angle(look, tapLook) >= ReaimDegrees)),
                continuing && nose.Unit != null && !nose.Offscreen && nose.Unit != current && !visited.Contains(nose.Unit),
                out restart);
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
