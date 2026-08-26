using RimWorld;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Building quality, if anything gave this building any.
    ///
    /// Vanilla production buildings have no quality at all, but mods like Quality Power and
    /// Quality Workbenches inject a CompQuality into whole categories of building at
    /// startup. Rather than depend on any of them, this just asks the Thing: if a CompQuality
    /// is present the output scales, and if not the factor is exactly 1 and nothing changes.
    ///
    /// The spread is deliberately mild - roughly +/-20% across the whole range - because a
    /// building whose whole job is holding people should not become dangerous or useless
    /// over a construction roll.
    /// </summary>
    public static class QualityScaling
    {
        public static float FactorFor(Thing thing)
        {
            if (thing == null || !thing.TryGetQuality(out QualityCategory quality))
            {
                return 1f;
            }
            switch (quality)
            {
                case QualityCategory.Awful: return 0.80f;
                case QualityCategory.Poor: return 0.90f;
                case QualityCategory.Normal: return 1.00f;
                case QualityCategory.Good: return 1.08f;
                case QualityCategory.Excellent: return 1.15f;
                case QualityCategory.Masterwork: return 1.22f;
                case QualityCategory.Legendary: return 1.30f;
                default: return 1f;
            }
        }

        /// <summary>True when some mod actually gave this building a quality to read.</summary>
        public static bool HasQuality(Thing thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory _);
        }

        public static string Describe(Thing thing)
        {
            if (thing == null || !thing.TryGetQuality(out QualityCategory quality))
            {
                return null;
            }
            return quality.GetLabel().CapitalizeFirst() + " (" + FactorFor(thing).ToStringPercent() + ")";
        }
    }
}
