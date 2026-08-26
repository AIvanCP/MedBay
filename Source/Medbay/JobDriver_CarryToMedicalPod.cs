using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Medbay
{
    /// <summary>
    /// Only the patient is reserved, never the rack, so two doctors can load two patients
    /// into the same bay at the same time.
    /// </summary>
    public class JobDriver_CarryToMedicalPod : JobDriver
    {
        private const TargetIndex RackInd = TargetIndex.A;
        private const TargetIndex TakeeInd = TargetIndex.B;
        private const int LoadTicks = 120;

        private Pawn Takee => (Pawn)job.GetTarget(TakeeInd).Thing;

        private Building_MedicalPodRack Rack => (Building_MedicalPodRack)job.GetTarget(RackInd).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Takee, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TakeeInd);
            this.FailOnDespawnedNullOrForbidden(RackInd);
            this.FailOn(() => Takee != null && !Rack.CanAcceptPawn(Takee).Accepted);

            yield return Toils_Goto.GotoThing(TakeeInd, PathEndMode.OnCell)
                .FailOnDespawnedNullOrForbidden(TakeeInd);
            yield return Toils_Haul.StartCarryThing(TakeeInd);
            yield return Toils_Goto.GotoThing(RackInd, PathEndMode.InteractionCell);
            yield return Toils_General.WaitWith(RackInd, LoadTicks, true);
            yield return Toils_General.Do(delegate { Rack.TryAcceptPawn(Takee); });
        }

        public override string GetReport()
        {
            if (Takee == null || Rack == null)
            {
                return base.GetReport();
            }
            return "MB_ReportCarryToPod".Translate(Takee.LabelShort.Named("PAWN"));
        }
    }
}
