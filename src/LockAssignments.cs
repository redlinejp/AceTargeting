using System.Collections.Generic;
using UnityEngine;

namespace AceTargeting
{
    internal sealed partial class ArcadeTargeting
    {
        internal sealed class Acquisition
        {
            internal Unit Unit {get;set;}
            internal bool Confirmed {get;set;}
        }

        private readonly List<Acquisition> slots = new List<Acquisition>();
        internal IReadOnlyList<Acquisition> LockSlots { get { return slots; } }

        private readonly List<Unit> priorCompleted = new List<Unit>();
        private readonly List<Unit> expired = new List<Unit>();
        private readonly Dictionary<Unit, Acquisition> acquiring = new Dictionary<Unit, Acquisition>();

        private void Assign(Candidate c)
        {
            Acquisition slot;
            if (!acquiring.TryGetValue(c.Unit, out slot))
            {
                slot = new Acquisition { Unit = c.Unit };
                acquiring.Add(c.Unit, slot);
            }
            slots.Add(slot);
        }

        private bool CompletedMultiLock(Unit unit)
        {
            Acquisition slot;
            return acquiring.TryGetValue(unit, out slot) && slot.Confirmed;
        }

        private bool TryAssignSecondary(Candidate c)
        {
            // Explicit designations can wait outside reach. Spare slots require both store limits
            // and a current per-contact range estimate, including the scan immediately before Fire.
            var limits = station.WeaponInfo.targetRequirements;
            if (!(c.Distance >= limits.minRange && c.Distance <= limits.maxRange)) return false;
            var view = CameraStateManager.i;
            if (manuallyRemoved.Contains(c.Unit) || !(c.Distance <= CalculateRange(c.Unit, c.Position, c.Distance))) return false;
            if (!CompletedMultiLock(c.Unit) && (!view || !view.mainCamera ||
                !MapContacts.OnScreen(view.mainCamera, c.Position))) return false;
            Assign(c);
            return true;
        }

        private void ConfirmAssignments()
        {
            // No animation may delay or authorize firing. A unit is assigned when
            // the native manager accepts it. Guidance is checked afresh at Fire.
            foreach (var slot in slots)
                slot.Confirmed = slot.Unit && !slot.Unit.disabled && owner.weaponManager.CheckIsTarget(slot.Unit);
        }

        private bool TryAssignPrimary(Candidate candidate)
        {
            if (!candidate.InEnvelope && !(candidate.InRange && CompletedMultiLock(candidate.Unit))) return false;
            if (!(candidate.Distance <= CalculateRange(candidate.Unit, candidate.Position, candidate.Distance))) return false;
            Assign(candidate);
            return true;
        }

        // A completed assignment belongs to the host selection, not the ammo counter.
        // A missing/disabled/friendly contact is excluded by Scan; a stock deselection
        // is authoritative even if the unit still appears on the map.
        private bool Hold(Candidate c)
        {
            Acquisition slot;
            return c.Unit && !c.Unit.disabled && !manuallyRemoved.Contains(c.Unit) &&
                acquiring.TryGetValue(c.Unit, out slot) && slot.Confirmed &&
                owner.weaponManager.CheckIsTarget(c.Unit);
        }

        private void AssignContacts(bool cycle)
        {
            Scan(owner, profile, cycle);
            var previousPrimary = primary;
            if (cycle)
            {
                int next = NextNearby(primary, owner);
                if (next < 0) { PruneBuildings(); return; }
                groupStarted = true;
                manuallyRemoved.Clear();
                var chosen = candidates[next];
                primary = chosen.Unit;
                if (profile == Profile.Strike)
                {
                    // A previous manual primary becomes an ordinary secondary on this same input.
                    if (flightPrimary && flightPrimary != primary)
                    {
                        int previous = candidates.FindIndex(c => c.Unit == flightPrimary);
                        if (previous >= 0)
                        {
                            var old = candidates[previous];
                            old.InEnvelope = old.InRange && old.InArc;
                            candidates[previous] = old;
                        }
                    }
                    flightPrimary = chosen.RearSelection ? null : primary;
                    chosen.InEnvelope = chosen.InRange && (!chosen.RearSelection || chosen.InArc);
                    candidates[next] = chosen;
                    candidates.Sort(Rank);
                }
                acquisitionRequested = true;
            }
            // Reserve valid completed contacts before spending a slot on a new
            // acquisition. A magazine shrinking cannot evict a completed cursor.
            priorCompleted.Clear();
            if (groupStarted)
                foreach (var slot in slots)
                    if (slot.Confirmed) priorCompleted.Add(slot.Unit);
            slots.Clear();
            designations.Clear();
            int index = candidates.FindIndex(c => c.Unit == primary);
            foreach (var unit in priorCompleted)
            {
                if (unit == primary) continue;
                int survivor = candidates.FindIndex(c => c.Unit == unit);
                if (survivor >= 0 && Hold(candidates[survivor])) designations.Add(unit);
            }
            int capacity = groupStarted ? station.GetAmmoTotal() : Mathf.Min(1, station.GetAmmoLoaded());
            if (index >= 0)
            {
                var chosen = candidates[index];
                if (acquisitionRequested && Hold(chosen)) Assign(chosen);
                else if (acquisitionRequested && capacity > 0)
                {
                    bool full = designations.Count >= capacity;
                    bool move = cycle && previousPrimary != primary;
                    // A manual replacement consumes exactly one free or released slot.
                    bool pending = acquiring.ContainsKey(primary);
                    Acquisition outgoing;
                    bool reuse = move && previousPrimary && acquiring.TryGetValue(previousPrimary, out outgoing) &&
                                 !outgoing.Confirmed;
                    if ((!full || move || pending) && TryAssignPrimary(chosen) && full && move && !pending && !reuse)
                    {
                        if (!designations.Remove(previousPrimary)) designations.RemoveAt(designations.Count - 1);
                    }
                }
            }
            // Reuse the original objects and order, including after a partial reload.
            foreach (var held in designations) slots.Add(acquiring[held]);
            if (index >= 0) designations.Insert(0, primary);
            if (index < 0)
            {
                flightPrimary = null;
                primary = designations.Count > 0 ? designations[0] : null;
                acquisitionRequested = primary != null;
                if (!acquisitionRequested) groupStarted = false;
            }
            if (groupStarted && acquisitionRequested)
                foreach (var c in candidates)
                {
                    if (slots.Count >= capacity) break;
                    if (!designations.Contains(c.Unit) && TryAssignSecondary(c)) designations.Add(c.Unit);
                }
            FinishAssignment();
        }
    }
}
