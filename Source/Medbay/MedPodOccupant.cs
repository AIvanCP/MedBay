using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>One patient's bookkeeping. The pawn itself lives in the rack's ThingOwner.</summary>
    public class MedPodOccupant : IExposable
    {
        public Pawn pawn;
        public int tickAdded = -1;
        public int ticksTreated;

        /// <summary>Set when treatment finished but auto-release is off.</summary>
        public bool finished;

        /// <summary>Generic progress slot; each rack uses it for its own thing.</summary>
        public float progress;

        public int TicksInside => tickAdded < 0 ? 0 : Find.TickManager.TicksGame - tickAdded;

        public float DaysInside => TicksInside / 60000f;

        public bool Valid => pawn != null && !pawn.Destroyed && !pawn.Dead;

        public MedPodOccupant()
        {
        }

        public MedPodOccupant(Pawn pawn)
        {
            this.pawn = pawn;
            tickAdded = Find.TickManager.TicksGame;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref tickAdded, "tickAdded", -1);
            Scribe_Values.Look(ref ticksTreated, "ticksTreated", 0);
            Scribe_Values.Look(ref finished, "finished", false);
            Scribe_Values.Look(ref progress, "progress", 0f);
        }
    }
}
