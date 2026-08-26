using RimWorld;
using Verse;

namespace Medbay
{
    [DefOf]
    public static class MB_DefOf
    {
        public static ThingDef MB_TriageBay;
        public static ThingDef MB_DialysisUnit;
        public static ThingDef MB_DetoxChamber;
        public static ThingDef MB_RehabFrame;
        public static ThingDef MB_VaccinationPod;

        public static JobDef MB_CarryToMedicalPod;

        public static HediffDef MB_Vaccinated;
        public static HediffDef MB_PodRecovery;

        static MB_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(MB_DefOf));
        }
    }

    [StaticConstructorOnStartup]
    public static class MedbayTextures
    {
        public static readonly UnityEngine.Texture2D LoadPatients =
            ContentFinder<UnityEngine.Texture2D>.Get("UI/Gizmos/Medbay/LoadPatients", false);
        public static readonly UnityEngine.Texture2D Occupants =
            ContentFinder<UnityEngine.Texture2D>.Get("UI/Gizmos/Medbay/Occupants", false);
        public static readonly UnityEngine.Texture2D Toggle =
            ContentFinder<UnityEngine.Texture2D>.Get("UI/Gizmos/Medbay/Toggle", false);
    }
}
