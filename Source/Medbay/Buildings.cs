using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>
    /// The end-game bay: tends, heals, cures disease and talks a patient down, all at once.
    ///
    /// Heals 20 severity/day base. The bay's own MedicalTendQualityOffset (0.20) and
    /// ImmunityGainSpeedFactor (1.25) both feed back into TreatmentFactor, so the real bare
    /// figure is 26.5/day - measured, not estimated, by Tools/simulate_medbay.py.
    ///
    /// For scale, vanilla heals about 12/day for a pawn lying on a floor and roughly 26/day
    /// in a hospital bed whose wound a good doctor has tended. So the bay MATCHES a good
    /// doctor per patient, and does it for everyone in the rack at once, all day, with
    /// nobody attending. A hyperbaric module pushes it to 32.5.
    ///
    /// That is deliberately strong: it is the end of the medical tech tree, costs plasteel,
    /// spacer components and gold to build, and drinks 1.5 medicine per patient per day.
    /// </summary>
    public class Building_TriageBay : Building_MedicalPodRack
    {
        public const float HealPerDay = 20f;
        public const float DiseasePerDay = 0.22f;
        public const float MemoryReliefDaysPerDay = 2.5f;

        public override float MedicinePerOccupantPerDay => 1.5f;

        public override float PowerPerOccupant => 60f;

        public override int Capacity => MedbayMod.Settings.triageCapacity;

        protected override string DoneMessageKey => "MB_MessageRecovered";

        protected override bool TreatOccupant(MedPodOccupant occ, float days, float supply)
        {
            Pawn pawn = occ.pawn;
            float factor = TreatmentFactor * supply;

            MedicalTreatment.TendAll(pawn, MedicalTreatment.TendQuality);
            MedicalTreatment.HealInjuries(pawn, HealPerDay * factor, days);
            MedicalTreatment.CureDiseases(pawn, DiseasePerDay * factor, days);
            // The psychiatric half: bad memories burn off far faster than they would outside.
            MedicalTreatment.RelieveMemories(pawn, MemoryReliefDaysPerDay * factor, days);
            MedicalTreatment.CleanUp(pawn);

            return !MedicalTreatment.NeedsTreatment(pawn);
        }

        protected override AcceptanceReport ExtraAcceptanceCheck(Pawn pawn)
        {
            return true;
        }

        public override string RowStatus(MedPodOccupant occ)
        {
            if (occ.finished || !MedicalTreatment.NeedsTreatment(occ.pawn))
            {
                return "MB_Row_Recovered".Translate();
            }
            return "MB_Row_Treating".Translate(
                occ.pawn.health.summaryHealth.SummaryHealthPercent.ToStringPercent());
        }

        public override float RowProgress(MedPodOccupant occ)
        {
            return occ.pawn?.health?.summaryHealth?.SummaryHealthPercent ?? -1f;
        }

        protected override void AppendInspectExtra(StringBuilder sb)
        {
            int done = 0;
            for (int i = 0; i < occupants.Count; i++)
            {
                if (!MedicalTreatment.NeedsTreatment(occupants[i].pawn))
                {
                    done++;
                }
            }
            if (occupants.Count > 0)
            {
                sb.AppendLine().Append("MB_Inspect_Recovered".Translate(done, occupants.Count));
            }
        }
    }

    /// <summary>
    /// Filters toxins out of the blood. Fills the one gap vanilla leaves wide open:
    /// ToxicBuildup decays at -0.08/day on its own and there is no recipe, item or
    /// building anywhere that touches it.
    ///
    /// It also produces wastepacks. The toxins do not vanish - they move.
    /// </summary>
    public class Building_DialysisUnit : Building_MedicalPodRack
    {
        public const float ToxicPerDay = 0.35f;      // vanilla decays at 0.08/day
        public const float TolerancePerDay = 0.25f;
        public const float WastepacksPerToxicPoint = 6f;

        private float wastepackProgress;

        public override float MedicinePerOccupantPerDay => 1f;

        public override float PowerPerOccupant => 50f;

        public override int Capacity => MedbayMod.Settings.dialysisCapacity;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref wastepackProgress, "wastepackProgress", 0f);
        }

        protected override AcceptanceReport ExtraAcceptanceCheck(Pawn pawn)
        {
            if (!HasAnythingToFilter(pawn))
            {
                return "MB_NothingToFilter".Translate(pawn.Named("PAWN"));
            }
            return true;
        }

        private static bool HasAnythingToFilter(Pawn pawn)
        {
            if (pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup) != null)
            {
                return true;
            }
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (h.def.IsAddiction || IsTolerance(h))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsTolerance(Hediff h)
        {
            return h.def.defName != null && h.def.defName.EndsWith("Tolerance");
        }

        protected override bool TreatOccupant(MedPodOccupant occ, float days, float supply)
        {
            Pawn pawn = occ.pawn;
            float factor = TreatmentFactor * supply;

            float before = SeverityOf(pawn, HediffDefOf.ToxicBuildup);
            MedicalTreatment.ReduceHediff(pawn, HediffDefOf.ToxicBuildup, ToxicPerDay * factor, days);
            float removed = Mathf.Max(0f, before - SeverityOf(pawn, HediffDefOf.ToxicBuildup));

            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (IsTolerance(h))
                {
                    h.Severity -= TolerancePerDay * factor * days;
                }
            }
            MedicalTreatment.CleanUp(pawn);

            ProduceWastepacks(removed);
            return !HasAnythingToFilter(pawn);
        }

        private static float SeverityOf(Pawn pawn, HediffDef def)
        {
            return pawn.health.hediffSet.GetFirstHediffOfDef(def)?.Severity ?? 0f;
        }

        /// <summary>Everything filtered out has to go somewhere.</summary>
        private void ProduceWastepacks(float toxicRemoved)
        {
            ThingDef wastepack = DefDatabase<ThingDef>.GetNamedSilentFail("Wastepack");
            if (wastepack == null || !Spawned || toxicRemoved <= 0f)
            {
                return;
            }
            wastepackProgress += toxicRemoved * WastepacksPerToxicPoint;
            int whole = Mathf.FloorToInt(wastepackProgress);
            if (whole < 1)
            {
                return;
            }
            wastepackProgress -= whole;
            Thing thing = ThingMaker.MakeThing(wastepack);
            thing.stackCount = Mathf.Min(whole, Mathf.Max(1, wastepack.stackLimit));
            if (!GenPlace.TryPlaceThing(thing, InteractionCell, Map, ThingPlaceMode.Near))
            {
                GenPlace.TryPlaceThing(thing, Position, Map, ThingPlaceMode.Near);
            }
        }

        public override string RowStatus(MedPodOccupant occ)
        {
            float toxic = SeverityOf(occ.pawn, HediffDefOf.ToxicBuildup);
            if (toxic > 0.005f)
            {
                return "MB_Row_Toxic".Translate(toxic.ToStringPercent());
            }
            return "MB_Row_Clearing".Translate();
        }

        public override float RowProgress(MedPodOccupant occ)
        {
            return 1f - Mathf.Clamp01(SeverityOf(occ.pawn, HediffDefOf.ToxicBuildup));
        }
    }

    /// <summary>
    /// Withdrawal, survivable.
    ///
    /// In vanilla an addiction is always beatable - what actually kills colonies is the
    /// mood spiral while the pawn detoxes: days of misery, a mental break, a wrecked
    /// workshop, more misery. This chamber does not delete the addiction. It holds the
    /// patient so the breaks cannot happen and pushes withdrawal along about twice as fast.
    ///
    /// There is no vanilla recipe that cures addiction at all, so there is no price to
    /// undercut here - the cost is the pawn being gone for several days.
    /// </summary>
    public class Building_DetoxChamber : Building_MedicalPodRack
    {
        public const float WithdrawalSpeedBonus = 1.0f;   // +100% = twice as fast

        public override float MedicinePerOccupantPerDay => 1f;

        public override float PowerPerOccupant => 60f;

        public override int Capacity => MedbayMod.Settings.detoxCapacity;

        protected override string DoneMessageKey => "MB_MessageClean";

        protected override AcceptanceReport ExtraAcceptanceCheck(Pawn pawn)
        {
            if (FindAddiction(pawn) == null)
            {
                return "MB_NoAddiction".Translate(pawn.Named("PAWN"));
            }
            return true;
        }

        /// <summary>
        /// Luciferium is skipped on purpose. It is designed as a permanent trap, and a
        /// building that walked people out of it would erase the whole point of the drug.
        /// </summary>
        private static Hediff FindAddiction(Pawn pawn)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (!h.def.IsAddiction)
                {
                    continue;
                }
                if (!MedbayMod.Settings.detoxLuciferium
                    && h.def.defName.IndexOf("Luciferium", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                return h;
            }
            return null;
        }

        protected override bool TreatOccupant(MedPodOccupant occ, float days, float supply)
        {
            Pawn pawn = occ.pawn;
            float factor = TreatmentFactor * supply;

            Hediff addiction = FindAddiction(pawn);
            if (addiction == null)
            {
                return true;
            }

            // Push the addiction down on top of whatever its own comps would have done.
            // Suspended pawns do not tick, so this IS the withdrawal, not a bonus on top.
            float perDay = NaturalSeverityPerDay(addiction) * (1f + WithdrawalSpeedBonus * factor);
            addiction.Severity -= Mathf.Abs(perDay) * days;

            // Chemical need falls too, otherwise they would come out instantly craving again.
            Need_Chemical need = FindChemicalNeed(pawn, addiction);
            if (need != null)
            {
                need.CurLevel = Mathf.Min(1f, need.CurLevel + 0.15f * factor * days);
            }

            MedicalTreatment.RelieveMemories(pawn, 1.5f * factor, days);
            MedicalTreatment.CleanUp(pawn);
            return FindAddiction(pawn) == null;
        }

        /// <summary>Reads the addiction's own decay rate so different drugs keep their pacing.</summary>
        private static float NaturalSeverityPerDay(Hediff addiction)
        {
            foreach (HediffCompProperties props in addiction.def.comps ?? new System.Collections.Generic.List<HediffCompProperties>())
            {
                if (props is HediffCompProperties_SeverityPerDay perDay)
                {
                    return perDay.severityPerDay;
                }
            }
            return -0.05f;
        }

        /// <summary>Hediff_Addiction already knows its own need - no searching required.</summary>
        private static Need_Chemical FindChemicalNeed(Pawn pawn, Hediff addiction)
        {
            return (addiction as Hediff_Addiction)?.Need;
        }

        public override string RowStatus(MedPodOccupant occ)
        {
            Hediff addiction = FindAddiction(occ.pawn);
            if (addiction == null)
            {
                return "MB_Row_Clean".Translate();
            }
            return "MB_Row_Withdrawal".Translate(addiction.LabelBase.CapitalizeFirst(),
                addiction.Severity.ToStringPercent());
        }

        public override float RowProgress(MedPodOccupant occ)
        {
            Hediff addiction = FindAddiction(occ.pawn);
            return addiction == null ? 1f : 1f - Mathf.Clamp01(addiction.Severity);
        }
    }

    /// <summary>
    /// Fixes what vanilla says cannot be fixed: one permanent injury, scar or chronic
    /// condition per cycle.
    ///
    /// Priced against the healer mech serum, which is 1300 silver, instant, and can even
    /// regrow limbs. This is 12 glitterworld medicine (600 silver) spread over 15 days -
    /// under half the price, in exchange for the wait. The frame deliberately CANNOT
    /// regrow missing body parts, so the serum keeps a job.
    /// </summary>
    public class Building_RehabFrame : Building_MedicalPodRack
    {
        public const float CycleDays = 15f;
        public const float GlitterworldPerCycle = 12f;

        public override float MedicinePerOccupantPerDay => GlitterworldPerCycle / CycleDays;

        // Glitterworld medicine sits at 1.60 potency; industrial at 1.00. Requiring 1.5
        // means nothing weaker will do, and the frame ignores the "never touch
        // glitterworld" setting because that requirement IS the price of the building.
        protected override float MinMedicinePotency => 1.5f;

        protected override bool IgnoreGlitterworldSetting => true;

        public override float PowerPerOccupant => 150f;

        public override int Capacity => 1;

        protected override string DoneMessageKey => "MB_MessageRehabDone";

        protected override AcceptanceReport ExtraAcceptanceCheck(Pawn pawn)
        {
            if (MedicalTreatment.FindPermanentInjury(pawn) == null)
            {
                return "MB_NothingPermanent".Translate(pawn.Named("PAWN"));
            }
            return true;
        }

        protected override bool TreatOccupant(MedPodOccupant occ, float days, float supply)
        {
            float factor = TreatmentFactor * supply;
            occ.progress += days / CycleDays * factor;
            if (occ.progress < 1f)
            {
                return false;
            }

            Hediff target = MedicalTreatment.FindPermanentInjury(occ.pawn);
            occ.progress = 0f;
            if (target == null)
            {
                return true;
            }
            occ.pawn.health.RemoveHediff(target);
            Messages.Message("MB_MessageScarHealed".Translate(
                occ.pawn.Named("PAWN"), target.Label), occ.pawn, MessageTypeDefOf.PositiveEvent);
            return MedicalTreatment.FindPermanentInjury(occ.pawn) == null;
        }

        public override string RowStatus(MedPodOccupant occ)
        {
            Hediff target = MedicalTreatment.FindPermanentInjury(occ.pawn);
            if (target == null)
            {
                return "MB_Row_NothingLeft".Translate();
            }
            return "MB_Row_Rebuilding".Translate(target.Label);
        }

        public override float RowProgress(MedPodOccupant occ) => Mathf.Clamp01(occ.progress);
    }

    /// <summary>
    /// Preventive medicine, which vanilla has none of - every drug and treatment in the
    /// base game is a reaction to something already wrong.
    ///
    /// A short stay grants a hediff that raises immunity gain for a while. Build it before
    /// the plague season, not during it.
    /// </summary>
    public class Building_VaccinationPod : Building_MedicalPodRack
    {
        public const float HoursToVaccinate = 4f;

        public override float MedicinePerOccupantPerDay => 4f;   // brief stay, so cheap overall

        public override float PowerPerOccupant => 40f;

        public override int Capacity => MedbayMod.Settings.vaccinationCapacity;

        protected override string DoneMessageKey => "MB_MessageVaccinated";

        protected override AcceptanceReport ExtraAcceptanceCheck(Pawn pawn)
        {
            if (pawn.health.hediffSet.GetFirstHediffOfDef(MB_DefOf.MB_Vaccinated) != null)
            {
                return "MB_AlreadyVaccinated".Translate(pawn.Named("PAWN"));
            }
            return true;
        }

        protected override bool TreatOccupant(MedPodOccupant occ, float days, float supply)
        {
            occ.progress += days * 24f / HoursToVaccinate * TreatmentFactor * supply;
            if (occ.progress < 1f)
            {
                return false;
            }
            HealthUtility.AdjustSeverity(occ.pawn, MB_DefOf.MB_Vaccinated, 1f);
            return true;
        }

        public override string RowStatus(MedPodOccupant occ)
        {
            return occ.progress >= 1f
                ? "MB_Row_Vaccinated".Translate()
                : "MB_Row_Vaccinating".Translate(occ.progress.ToStringPercent());
        }

        public override float RowProgress(MedPodOccupant occ) => Mathf.Clamp01(occ.progress);
    }
}
