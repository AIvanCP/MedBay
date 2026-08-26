using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Makes every medical facility in the game work on this mod's racks, including ones
    /// from mods this file has never heard of.
    ///
    /// Facility linking is one-directional at load time:
    ///
    ///     // CompProperties_Facility.ResolveReferences
    ///     linkableBuildings = every ThingDef whose linkableFacilities contains THIS facility
    ///
    /// A vitals monitor from another mod obviously never lists a building from this one, so
    /// nothing would connect. The fix is to find facilities by what they DO - any facility
    /// whose statOffsets touch a medical stat - add them to each rack's linkableFacilities,
    /// then re-run ResolveReferences so the reverse list picks the racks up too.
    ///
    /// Vanilla's own vitals monitor is picked up by exactly the same rule, so there is no
    /// hardcoded list here at all.
    ///
    /// Worth knowing: CompProperties_Facility has a canLinkToMedBedsOnly flag that WOULD
    /// exclude anything that is not a Building_Bed. No vanilla def sets it, and nothing in
    /// the installed mod set does either, so it is left alone rather than patched around.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class FacilityCompat
    {
        static FacilityCompat()
        {
            try
            {
                Register();
            }
            catch (System.Exception e)
            {
                Log.Error("[Medbay] Failed to register medical facilities: " + e);
            }
        }

        private static readonly List<StatDef> MedicalStats = new List<StatDef>();

        private static void Register()
        {
            MedicalStats.Clear();
            AddStat("MedicalTendQualityOffset");
            AddStat("ImmunityGainSpeedFactor");
            AddStat("SurgerySuccessChanceFactor");
            if (MedicalStats.Count == 0)
            {
                return;
            }

            List<ThingDef> racks = new List<ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.thingClass != null
                    && typeof(Building_MedicalPodRack).IsAssignableFrom(def.thingClass))
                {
                    racks.Add(def);
                }
            }
            if (racks.Count == 0)
            {
                return;
            }

            HashSet<ThingDef> touched = new HashSet<ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                CompProperties_Facility facility = def.GetCompProperties<CompProperties_Facility>();
                if (facility?.statOffsets == null || !TouchesMedical(facility.statOffsets))
                {
                    continue;
                }
                foreach (ThingDef rack in racks)
                {
                    CompProperties_AffectedByFacilities affected =
                        rack.GetCompProperties<CompProperties_AffectedByFacilities>();
                    if (affected == null)
                    {
                        continue;
                    }
                    if (affected.linkableFacilities == null)
                    {
                        affected.linkableFacilities = new List<ThingDef>();
                    }
                    if (!affected.linkableFacilities.Contains(def))
                    {
                        affected.linkableFacilities.Add(def);
                        touched.Add(def);
                    }
                }
            }

            // Rebuild the reverse lists, otherwise the facilities still refuse the racks.
            foreach (ThingDef def in touched)
            {
                def.GetCompProperties<CompProperties_Facility>()?.ResolveReferences(def);
            }

            if (touched.Count > 0)
            {
                Log.Message("[Medbay] Linked " + touched.Count
                            + " medical facility def(s), found by stat: "
                            + string.Join(", ", new List<ThingDef>(touched).ConvertAll(d => d.defName)));
            }
        }

        private static void AddStat(string defName)
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(defName);
            if (stat != null)
            {
                MedicalStats.Add(stat);
            }
        }

        private static bool TouchesMedical(List<StatModifier> offsets)
        {
            for (int i = 0; i < offsets.Count; i++)
            {
                if (offsets[i]?.stat != null && MedicalStats.Contains(offsets[i].stat))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
