using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Medbay
{
    /// <summary>Doctor work: take a queued patient to a pod rack.</summary>
    public class WorkGiver_CarryToMedicalPod : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.BuildingArtificial);

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_MedicalPodRack rack) || !rack.Spawned)
            {
                return false;
            }
            if (t.IsForbidden(pawn) || t.IsBurning())
            {
                return false;
            }
            if (pawn.Map.designationManager.DesignationOn(t, DesignationDefOf.Deconstruct) != null)
            {
                return false;
            }
            // The rack itself is never reserved - it takes many patients at once.
            if (!pawn.CanReach(t, PathEndMode.InteractionCell, Danger.Deadly))
            {
                return false;
            }
            return rack.NextQueuedFor(pawn, forced) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_MedicalPodRack rack))
            {
                return null;
            }
            Pawn takee = rack.NextQueuedFor(pawn, forced);
            if (takee == null)
            {
                return null;
            }
            Job job = JobMaker.MakeJob(MB_DefOf.MB_CarryToMedicalPod, rack, takee);
            job.count = 1;
            return job;
        }
    }

    /// <summary>Hauling work: keep a vapor diffuser loaded.</summary>
    public class WorkGiver_HaulToVaporDiffuser : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.BuildingArtificial);

        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_VaporDiffuser diffuser) || !diffuser.Spawned)
            {
                return false;
            }
            if (t.IsForbidden(pawn) || t.IsBurning() || !pawn.CanReserve(t, 1, -1, null, forced))
            {
                return false;
            }
            // Only haul in a replacement once the diffuser is completely empty - no
            // pre-stocking a backlog. ChargeNeeded / the buffer-hours setting is no longer
            // consulted here, since "keep several hours of stock ahead" is the opposite of
            // "never hold more than one item at a time".
            if (diffuser.SelectedRecipe == null || diffuser.LoadedCount > 0)
            {
                return false;
            }
            return FindItem(pawn, diffuser) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_VaporDiffuser diffuser))
            {
                return null;
            }
            Thing found = FindItem(pawn, diffuser);
            if (found == null)
            {
                return null;
            }
            Job job = HaulAIUtility.HaulToContainerJob(pawn, found, t);
            if (job != null)
            {
                job.count = Mathf.Min(job.count, 1);
            }
            return job;
        }

        private Thing FindItem(Pawn pawn, Building_VaporDiffuser diffuser)
        {
            // The diffuser now names exactly one ThingDef, so ask for that def instead of
            // sweeping every haulable on the map and filtering afterwards.
            if (diffuser.SelectedRecipe?.item == null)
            {
                return null;
            }
            return GenClosest.ClosestThingReachable(
                pawn.Position, pawn.Map, ThingRequest.ForDef(diffuser.SelectedRecipe.item),
                PathEndMode.ClosestTouch, TraverseParms.For(pawn), 9999f,
                x => !x.IsForbidden(pawn) && pawn.CanReserve(x) && diffuser.CanAcceptItem(x));
        }
    }
}
