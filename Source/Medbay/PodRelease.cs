using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Decides WHERE a released occupant lands.
    ///
    /// Dumping a bleeding, half-conscious prisoner on the floor outside the machine is the
    /// worst possible outcome: they are loose in your base, too weak to walk back, and a
    /// warden has to go and collect them. So the rack looks for somewhere they already
    /// belong, in this order:
    ///
    ///   1. a free MEDICAL prisoner bed  - the med bay, which is exactly where someone
    ///      carrying 60% blood loss should wake up
    ///   2. any free prisoner bed
    ///   3. a walkable cell in a room that already holds a prisoner bed
    ///   4. the rack's own interaction cell
    ///
    /// Everything here works on a pawn who is still inside the container, so nothing may
    /// touch pawn.Map or pawn.Position - both are meaningless until the drop happens.
    /// </summary>
    public static class PodRelease
    {
        public struct Destination
        {
            public IntVec3 cell;
            public Building_Bed bed;
            public bool foundBed;
        }

        public static Destination FindDestination(Map map, Pawn pawn, IntVec3 fallback)
        {
            Destination result = new Destination { cell = fallback, bed = null, foundBed = false };
            if (map == null || pawn == null)
            {
                return result;
            }

            bool wantPrisonerBed = pawn.IsPrisonerOfColony;

            Building_Bed bestFree = null;
            Building_Bed anyMatching = null;

            foreach (Building_Bed bed in map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>())
            {
                if (!bed.Spawned || bed.ForPrisoners != wantPrisonerBed || bed.IsBurning())
                {
                    continue;
                }
                if (bed.IsForbidden(Faction.OfPlayer))
                {
                    continue;
                }
                // Remembered even when occupied, so step 3 still has a room to aim at.
                if (anyMatching == null)
                {
                    anyMatching = bed;
                }
                if (!bed.AnyUnoccupiedSleepingSlot)
                {
                    continue;
                }
                // Medical wins outright; otherwise first free bed found.
                if (bestFree == null || (bed.Medical && !bestFree.Medical))
                {
                    bestFree = bed;
                }
            }

            if (bestFree != null)
            {
                result.cell = bestFree.Position;
                result.bed = bestFree;
                result.foundBed = true;
                return result;
            }

            // No free bed: put them in the prison anyway, so at least they are behind a door.
            if (anyMatching != null)
            {
                Room room = anyMatching.GetRoom();
                if (room != null && !room.PsychologicallyOutdoors)
                {
                    IntVec3 spot = IntVec3.Invalid;
                    int best = int.MaxValue;
                    foreach (IntVec3 c in room.Cells)
                    {
                        if (!c.Standable(map))
                        {
                            continue;
                        }
                        int dist = (c - anyMatching.Position).LengthHorizontalSquared;
                        if (dist < best)
                        {
                            best = dist;
                            spot = c;
                        }
                    }
                    if (spot.IsValid)
                    {
                        result.cell = spot;
                        return result;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Called after the pawn is back on the map. Claiming has to happen here because
        /// Pawn_Ownership refuses beds for a pawn that is not on a map yet.
        /// </summary>
        public static void ClaimIfPossible(Pawn pawn, Building_Bed bed)
        {
            if (pawn == null || bed == null || !pawn.Spawned || pawn.ownership == null)
            {
                return;
            }
            if (bed.Medical || bed.ForPrisoners != pawn.IsPrisonerOfColony)
            {
                // Medical beds are never owned, and a mismatched bed is not ours to claim.
                return;
            }
            if (!bed.AnyUnoccupiedSleepingSlot)
            {
                return;
            }
            pawn.ownership.ClaimBedIfNonMedical(bed);
        }

        /// <summary>
        /// Empties every rack on every map. This is the "I am about to uninstall the mod"
        /// button - see the README for why it cannot be automatic.
        /// </summary>
        public static int ReleaseEverywhere()
        {
            if (Current.Game == null)
            {
                return 0;
            }
            int count = 0;
            foreach (Map map in Find.Maps)
            {
                List<Building_MedicalPodRack> racks =
                    map.listerBuildings.AllBuildingsColonistOfClass<Building_MedicalPodRack>().ToList();
                foreach (Building_MedicalPodRack rack in racks)
                {
                    count += rack.Occupants.Count;
                    rack.ReleaseAll(true);
                }
            }
            return count;
        }

        public static int OccupantsEverywhere()
        {
            if (Current.Game == null)
            {
                return 0;
            }
            int count = 0;
            foreach (Map map in Find.Maps)
            {
                foreach (Building_MedicalPodRack rack in
                         map.listerBuildings.AllBuildingsColonistOfClass<Building_MedicalPodRack>())
                {
                    count += rack.Occupants.Count;
                }
            }
            return count;
        }
    }
}
