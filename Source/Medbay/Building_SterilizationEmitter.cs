using RimWorld;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Keeps a room sterile without anybody sweeping it.
    ///
    /// This needs no bespoke system at all, because room cleanliness is already a plain
    /// stat lookup on the things standing in the room:
    ///
    ///     // RoomStatWorker_Cleanliness.GetScore
    ///     num += (float)thing.stackCount * thing.GetStatValue(StatDefOf.Cleanliness);
    ///
    /// GetStatValue is live, so a StatPart is all it takes to make the contribution depend
    /// on power. For scale, vanilla's dirtiest buildings sit at -20 (butcher table) and the
    /// cleanest terrain is well under +1, so +25 while powered genuinely rescues a room.
    /// </summary>
    public class Building_SterilizationEmitter : Building
    {
        private CompPowerTrader powerComp;

        public bool Working => (powerComp == null || powerComp.PowerOn) && !this.IsBrokenDown();

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
        }

        public override string GetInspectString()
        {
            string basic = base.GetInspectString();
            string state = Working
                ? "MB_Inspect_Sterilizing".Translate(this.GetStatValue(StatDefOf.Cleanliness).ToString("F0"))
                : "MB_Inspect_SterilizerOff".Translate();
            return basic.NullOrEmpty() ? state.ToString() : basic + "\n" + state;
        }
    }

    /// <summary>
    /// Zeroes the emitter's cleanliness contribution when it has no power.
    ///
    /// A StatPart rather than a comp because RoomStatWorker_Cleanliness asks the stat
    /// directly - there is no tick where a comp could intervene.
    /// </summary>
    public class StatPart_PoweredCleanliness : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is Building_SterilizationEmitter emitter && !emitter.Working)
            {
                val = 0f;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.Thing is Building_SterilizationEmitter emitter && !emitter.Working)
            {
                return "MB_Stat_NoPower".Translate();
            }
            return null;
        }
    }
}
