using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>
    /// The actual medicine. Shared by every rack that heals something.
    ///
    /// Rates are anchored to vanilla. Pawn_HealthTracker.HealthTickInterval heals "num2"
    /// severity per day, where num2 is 8 standing, 12 lying down, plus the bed's own
    /// bed_healPerDay, plus roughly 8 more when the wound is tended. A hospital bed with a
    /// good doctor lands around 26/day, which is the ceiling this is measured against.
    /// </summary>
    public static class MedicalTreatment
    {
        public const float TendQuality = 0.85f;

        private static readonly List<Hediff> tmpHediffs = new List<Hediff>();
        private static readonly List<Hediff_Injury> tmpInjuries = new List<Hediff_Injury>();

        /// <summary>Hediffs a pod must never touch, because a rack owns them itself.</summary>
        private static bool IsReserved(HediffDef def)
        {
            return def == MB_DefOf.MB_Vaccinated || def == MB_DefOf.MB_PodRecovery;
        }

        /// <summary>Tends everything tendable. Returns true if anything was still bleeding.</summary>
        public static bool TendAll(Pawn pawn, float quality)
        {
            bool did = false;
            tmpHediffs.Clear();
            tmpHediffs.AddRange(pawn.health.hediffSet.hediffs);
            for (int i = 0; i < tmpHediffs.Count; i++)
            {
                Hediff h = tmpHediffs[i];
                if (IsReserved(h.def) || h.TryGetComp<HediffComp_TendDuration>() == null)
                {
                    continue;
                }
                if (h.TendableNow())
                {
                    h.Tended(quality, quality);
                    did = true;
                }
            }
            tmpHediffs.Clear();
            return did;
        }

        /// <summary>Heals injuries worst-first. Returns severity actually healed.</summary>
        public static float HealInjuries(Pawn pawn, float perDay, float days)
        {
            float budget = perDay * days * pawn.HealthScale
                           * pawn.GetStatValue(StatDefOf.InjuryHealingFactor);
            if (budget <= 0f)
            {
                return 0f;
            }

            tmpInjuries.Clear();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury injury && !injury.IsPermanent()
                    && (injury.CanHealNaturally() || injury.CanHealFromTending()))
                {
                    tmpInjuries.Add(injury);
                }
            }
            // Worst first, so a patient never comes out with one huge wound and a dozen
            // scratches already gone.
            tmpInjuries.Sort((a, b) => b.Severity.CompareTo(a.Severity));

            float healed = 0f;
            for (int i = 0; i < tmpInjuries.Count && budget > 0f; i++)
            {
                Hediff_Injury injury = tmpInjuries[i];
                float amount = Mathf.Min(budget, injury.Severity);
                if (amount <= 0f)
                {
                    continue;
                }
                injury.Heal(amount);
                budget -= amount;
                healed += amount;
            }
            tmpInjuries.Clear();
            return healed;
        }

        /// <summary>
        /// Drives back anything the immune system would have fought - flu, plague, wound
        /// infection, and the modded diseases built the same way.
        /// </summary>
        public static bool CureDiseases(Pawn pawn, float perDay, float days)
        {
            bool did = false;
            tmpHediffs.Clear();
            tmpHediffs.AddRange(pawn.health.hediffSet.hediffs);
            for (int i = 0; i < tmpHediffs.Count; i++)
            {
                Hediff h = tmpHediffs[i];
                if (IsReserved(h.def) || !h.def.isBad)
                {
                    continue;
                }
                if (h.TryGetComp<HediffComp_Immunizable>() == null)
                {
                    continue;
                }
                h.Severity -= perDay * days;
                did = true;
            }
            tmpHediffs.Clear();
            return did;
        }

        /// <summary>
        /// Lowers one named hediff, e.g. toxic buildup or a drug tolerance.
        /// Returns true while any of it is left.
        /// </summary>
        public static bool ReduceHediff(Pawn pawn, HediffDef def, float perDay, float days)
        {
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                return false;
            }
            h.Severity -= perDay * days;
            return h.Severity > 0f;
        }

        /// <summary>
        /// Ages bad memories faster instead of writing to the mood need directly.
        ///
        /// Mood is a derived value; forcing it would be fought by the need system on the
        /// very next tick. Memories are the actual cause, they are public, and burning
        /// them down is exactly what "the patient is recovering psychologically" means.
        /// </summary>
        public static bool RelieveMemories(Pawn pawn, float extraDaysPerDay, float days)
        {
            if (pawn.needs?.mood?.thoughts?.memories == null)
            {
                return false;
            }
            int extraTicks = Mathf.RoundToInt(extraDaysPerDay * days * 60000f);
            if (extraTicks <= 0)
            {
                return false;
            }

            bool any = false;
            List<Thought_Memory> memories = pawn.needs.mood.thoughts.memories.Memories;
            for (int i = memories.Count - 1; i >= 0; i--)
            {
                Thought_Memory memory = memories[i];
                if (memory == null || memory.MoodOffset() >= 0f)
                {
                    continue;   // leave the good ones alone
                }
                memory.age += extraTicks;
                any = true;
                if (memory.ShouldDiscard)
                {
                    pawn.needs.mood.thoughts.memories.RemoveMemory(memory);
                }
            }
            return any;
        }

        /// <summary>Removes anything that has been reduced to nothing.</summary>
        public static void CleanUp(Pawn pawn)
        {
            HediffSet set = pawn.health.hediffSet;
            for (int i = set.hediffs.Count - 1; i >= 0; i--)
            {
                Hediff h = set.hediffs[i];
                if (h.ShouldRemove && !IsReserved(h.def))
                {
                    pawn.health.RemoveHediff(h);
                }
            }
        }

        /// <summary>Is there anything left for a general-purpose rack to do?</summary>
        public static bool NeedsTreatment(Pawn pawn)
        {
            if (pawn?.health == null || pawn.Dead)
            {
                return false;
            }
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (IsReserved(h.def))
                {
                    continue;
                }
                if (h is Hediff_Injury injury && !injury.IsPermanent()
                    && (injury.CanHealNaturally() || injury.CanHealFromTending()))
                {
                    return true;
                }
                if (h.def.isBad && h.TryGetComp<HediffComp_Immunizable>() != null)
                {
                    return true;
                }
                if (h.TendableNow())
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Permanent injuries and scars, the things vanilla cannot fix.</summary>
        public static Hediff FindPermanentInjury(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            Hediff worst = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (!h.def.isBad || IsReserved(h.def))
                {
                    continue;
                }
                bool permanentInjury = h is Hediff_Injury && h.IsPermanent();
                bool chronic = h.def.chronic;
                if (!permanentInjury && !chronic)
                {
                    continue;
                }
                if (worst == null || h.Severity > worst.Severity)
                {
                    worst = h;
                }
            }
            return worst;
        }
    }
}
