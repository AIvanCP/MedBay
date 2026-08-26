using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace Medbay
{
    /// <summary>
    /// Shared machinery for every pod building in this mod: a rack that holds several
    /// pawns, keeps them suspended, burns power and medicine, and hands them back when
    /// their treatment is done.
    ///
    /// Occupants are SUSPENDED, which freezes hediffs, needs and mood. That is deliberate:
    /// a pod is not a bed. Everything a patient should experience inside is applied by the
    /// subclass in <see cref="TreatOccupant"/>, so nothing happens to them that the machine
    /// did not explicitly do. It also means nobody starves, breaks down or bleeds out while
    /// waiting for their turn.
    ///
    /// Subclasses supply: what they treat, how fast, and when a patient is finished.
    /// </summary>
    public abstract class Building_MedicalPodRack : Building, IThingHolder, ISuspendableThingHolder,
        IThingHolderTickable, ISearchableContents
    {
        protected const int WorkInterval = 250;

        public ThingOwner innerContainer;
        protected List<MedPodOccupant> occupants = new List<MedPodOccupant>();
        protected List<Pawn> queued = new List<Pawn>();

        private CompPowerTrader powerComp;
        private CompAffectedByFacilities facilitiesComp;
        private float medicineProgress;
        private float lastMedicinePerDay;

        // ---------------------------------------------------------------- subclass hooks

        /// <summary>Medicine consumed per occupant per day. 0 means this rack needs none.</summary>
        public abstract float MedicinePerOccupantPerDay { get; }

        /// <summary>
        /// Minimum MedicalPotency this rack will accept. The rehabilitation frame sets
        /// this so it can only ever run on glitterworld medicine - the whole point of it
        /// is that it is expensive.
        /// </summary>
        protected virtual float MinMedicinePotency => 0f;

        /// <summary>
        /// True for racks whose medicine requirement is part of their design rather than a
        /// convenience, so the "never touch glitterworld" setting does not starve them.
        /// </summary>
        protected virtual bool IgnoreGlitterworldSetting => false;

        /// <summary>Extra watts drawn per occupant, on top of the def's base consumption.</summary>
        public virtual float PowerPerOccupant => 40f;

        /// <summary>How many pawns fit. 0 = unlimited.</summary>
        public abstract int Capacity { get; }

        /// <summary>One interval of treatment. Return true when this patient is finished.</summary>
        protected abstract bool TreatOccupant(MedPodOccupant occ, float days, float supply);

        /// <summary>Refused for reasons that will never change for this pawn.</summary>
        protected virtual AcceptanceReport ExtraAcceptanceCheck(Pawn pawn) => true;

        /// <summary>Lines the subclass wants in the inspect pane.</summary>
        protected virtual void AppendInspectExtra(StringBuilder sb)
        {
        }

        /// <summary>Shown per row in the occupants window.</summary>
        public abstract string RowStatus(MedPodOccupant occ);

        /// <summary>0..1 progress bar for the occupants window, or -1 for none.</summary>
        public virtual float RowProgress(MedPodOccupant occ) => -1f;

        protected virtual string DoneMessageKey => "MB_MessageTreatmentDone";

        // ---------------------------------------------------------------- state

        public List<MedPodOccupant> Occupants => occupants;

        public List<Pawn> Queued => queued;

        public bool PowerOn => powerComp == null || powerComp.PowerOn;

        public bool IsContentsSuspended => true;

        public bool ShouldTickContents => false;

        public ThingOwner SearchableContents => innerContainer;

        public bool AtCapacity => Capacity > 0 && occupants.Count >= Capacity;

        public CompAffectedByFacilities FacilitiesComp => facilitiesComp;

        /// <summary>
        /// Treatment quality from this building and everything linked to it.
        ///
        /// Nothing in vanilla reads these stats for a building that is not a bed, so they
        /// are read here by hand. BOTH matter: a vitals monitor offers tend quality, while
        /// VFE's intravenous drip stand offers only immunity gain. Counting just the first
        /// would let an IV drip link to a rack and then do nothing at all, which is worse
        /// than refusing it.
        ///
        /// Immunity is weighted at half, because it is a Factor stat sitting on a base of
        /// about 1 rather than an offset sitting on 0.
        /// </summary>
        public float FacilityBonus
        {
            get
            {
                float tend = Mathf.Clamp(this.GetStatValue(StatDefOf.MedicalTendQualityOffset), -0.5f, 1f);
                float immunity = Mathf.Max(0f, this.GetStatValue(StatDefOf.ImmunityGainSpeedFactor) - 1f);
                return 1f + tend + Mathf.Min(immunity, 1f) * 0.5f;
            }
        }

        public float TreatmentFactor => FacilityBonus * QualityScaling.FactorFor(this)
                                        * MedbayMod.Settings.treatmentFactor;

        protected Building_MedicalPodRack()
        {
            innerContainer = new ThingOwner<Thing>(this, false);
        }

        // ---------------------------------------------------------------- lifecycle

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
            facilitiesComp = GetComp<CompAffectedByFacilities>();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            Scribe_Collections.Look(ref occupants, "occupants", LookMode.Deep);
            Scribe_Collections.Look(ref queued, "queued", LookMode.Reference);
            Scribe_Values.Look(ref medicineProgress, "medicineProgress", 0f);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                occupants = occupants ?? new List<MedPodOccupant>();
                queued = queued ?? new List<Pawn>();
                occupants.RemoveAll(o => o == null || o.pawn == null);
                queued.RemoveAll(p => p == null);
            }
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public ThingOwner GetDirectlyHeldThings() => innerContainer;

        /// <summary>
        /// Deconstructed, blown up, or otherwise removed: everyone comes out alive first.
        /// TryDropAll afterwards is the safety net for anything that is not a tracked
        /// occupant, such as an item somebody managed to put inside.
        /// </summary>
        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (mode != DestroyMode.WillReplace)
            {
                ReleaseAll(true);
                if (Spawned)
                {
                    innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
                }
            }
            base.DeSpawn(mode);
        }

        // ---------------------------------------------------------------- accepting

        /// <summary>Permanent eligibility. Used by the load window, so a temporary power cut
        /// shows the patient as queued rather than refused.</summary>
        public AcceptanceReport CanEverAcceptPawn(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed)
            {
                return false;
            }
            if (Contains(pawn))
            {
                return "MB_AlreadyInside".Translate();
            }
            if (!pawn.RaceProps.IsFlesh || pawn.health == null)
            {
                return "MB_NotTreatable".Translate(pawn.Named("PAWN"));
            }
            if (!IsEligibleFaction(pawn))
            {
                return "MB_NotYours".Translate();
            }
            return ExtraAcceptanceCheck(pawn);
        }

        public AcceptanceReport CanAcceptPawn(Pawn pawn)
        {
            AcceptanceReport ever = CanEverAcceptPawn(pawn);
            if (!ever.Accepted)
            {
                return ever;
            }
            if (AtCapacity)
            {
                return "MB_RackFull".Translate();
            }
            if (!PowerOn)
            {
                return "NoPower".Translate().CapitalizeFirst();
            }
            return true;
        }

        /// <summary>
        /// Colonists, prisoners and slaves all count. A medical machine has no opinion
        /// about whose body it is repairing.
        /// </summary>
        private static bool IsEligibleFaction(Pawn pawn)
        {
            return pawn.IsColonist || pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony
                   || (pawn.Faction != null && pawn.Faction.IsPlayer);
        }

        public bool Contains(Pawn pawn)
        {
            for (int i = 0; i < occupants.Count; i++)
            {
                if (occupants[i].pawn == pawn)
                {
                    return true;
                }
            }
            return false;
        }

        public virtual void TryAcceptPawn(Pawn pawn)
        {
            if (!CanAcceptPawn(pawn).Accepted)
            {
                return;
            }
            bool wasSelected = pawn.DeSpawnOrDeselect();
            if (innerContainer.TryAddOrTransfer(pawn))
            {
                MedPodOccupant occ = new MedPodOccupant(pawn);
                OnAccepted(occ);
                occupants.Add(occ);
                queued.Remove(pawn);
                PlayDoorSound();
            }
            else if (wasSelected)
            {
                Find.Selector.Select(pawn, false, false);
            }
        }

        protected virtual void OnAccepted(MedPodOccupant occ)
        {
        }

        // ---------------------------------------------------------------- releasing

        public void Release(Pawn pawn, bool silent = false)
        {
            MedPodOccupant occ = null;
            for (int i = 0; i < occupants.Count; i++)
            {
                if (occupants[i].pawn == pawn)
                {
                    occ = occupants[i];
                    break;
                }
            }
            if (occ == null)
            {
                return;
            }
            occupants.Remove(occ);
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }
            Map map = MapHeld;
            if (map == null)
            {
                return;
            }

            IntVec3 fallback = Spawned ? InteractionCell : Position;
            PodRelease.Destination dest = MedbayMod.Settings.releaseToBed
                ? PodRelease.FindDestination(map, pawn, fallback)
                : new PodRelease.Destination { cell = fallback };

            innerContainer.TryDrop(pawn, dest.cell, map, ThingPlaceMode.Near, 1, out Thing _);
            if (dest.foundBed)
            {
                PodRelease.ClaimIfPossible(pawn, dest.bed);
            }
            OnReleased(occ);
            if (!silent)
            {
                PlayDoorSound();
            }
        }

        public void ReleaseAll(bool silent = false)
        {
            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                Release(occupants[i].pawn, silent);
            }
        }

        /// <summary>
        /// A pawn who went in mid-breakdown should not come out still screaming - the
        /// mental state was frozen the whole time and never had a chance to resolve.
        /// </summary>
        protected virtual void OnReleased(MedPodOccupant occ)
        {
            Pawn pawn = occ.pawn;
            if (pawn?.MentalState != null)
            {
                try
                {
                    pawn.MentalState.RecoverFromState();
                }
                catch (System.Exception e)
                {
                    Log.ErrorOnce("[Medbay] Could not end the mental state of "
                                  + pawn.ToStringSafe() + ": " + e, pawn.thingIDNumber ^ 0x4D42);
                }
            }
        }

        // ---------------------------------------------------------------- queueing

        public bool IsQueued(Pawn pawn) => queued.Contains(pawn);

        public void SetQueued(Pawn pawn, bool value)
        {
            if (value)
            {
                if (!queued.Contains(pawn))
                {
                    queued.Add(pawn);
                }
            }
            else
            {
                queued.Remove(pawn);
            }
        }

        public Pawn NextQueuedFor(Pawn hauler, bool forced)
        {
            for (int i = 0; i < queued.Count; i++)
            {
                Pawn p = queued[i];
                if (p == null || !p.Spawned || p.Map != Map || p == hauler)
                {
                    continue;
                }
                if (!CanAcceptPawn(p).Accepted || p.IsForbidden(hauler))
                {
                    continue;
                }
                if (!hauler.CanReserveAndReach(p, PathEndMode.OnCell, Danger.Deadly, 1, -1, null, forced))
                {
                    continue;
                }
                return p;
            }
            return null;
        }

        // ---------------------------------------------------------------- tick

        protected override void Tick()
        {
            base.Tick();
            if (!this.IsHashIntervalTick(WorkInterval))
            {
                return;
            }

            DropInvalidOccupants();
            queued.RemoveAll(p => p == null || p.Destroyed || p.Dead);
            UpdatePower();
            RunTreatment(WorkInterval);
        }

        private void DropInvalidOccupants()
        {
            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                MedPodOccupant occ = occupants[i];
                if (occ != null && occ.Valid)
                {
                    continue;
                }
                occupants.RemoveAt(i);
                Pawn body = occ?.pawn;
                if (body != null && Spawned && innerContainer.Contains(body))
                {
                    innerContainer.TryDrop(body, InteractionCell, Map, ThingPlaceMode.Near, 1, out Thing _);
                }
            }
        }

        private void UpdatePower()
        {
            if (powerComp == null)
            {
                return;
            }
            float draw = occupants.Count > 0
                ? powerComp.Props.PowerConsumption + PowerPerOccupant * occupants.Count
                : powerComp.Props.idlePowerDraw;
            powerComp.PowerOutput = 0f - draw;
        }

        private void RunTreatment(int delta)
        {
            lastMedicinePerDay = 0f;
            if (occupants.Count == 0 || !PowerOn)
            {
                return;
            }

            float days = delta / 60000f;

            // Medicine is drawn from the map, not stored here: a pod rack that needed its
            // own hopper would be a second hauling chore for no gameplay gain.
            float wanted = MedicinePerOccupantPerDay * occupants.Count * MedbayMod.Settings.medicineFactor;
            lastMedicinePerDay = wanted;
            float supply = 1f;
            if (wanted > 0f)
            {
                medicineProgress += wanted * days;
                while (medicineProgress >= 1f)
                {
                    if (!TryConsumeMedicine())
                    {
                        medicineProgress = 0f;
                        supply = MedbayMod.Settings.workWithoutMedicine ? 0.25f : 0f;
                        break;
                    }
                    medicineProgress -= 1f;
                }
            }

            if (supply <= 0f)
            {
                return;
            }

            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                MedPodOccupant occ = occupants[i];
                occ.ticksTreated += delta;
                bool done;
                try
                {
                    done = TreatOccupant(occ, days, supply);
                }
                catch (System.Exception e)
                {
                    // One broken modded hediff must not take the building down.
                    Log.ErrorOnce("[Medbay] Treatment failed for " + occ.pawn.ToStringSafe() + ": " + e,
                        occ.pawn.thingIDNumber ^ 0x4D454431);
                    done = false;
                }

                if (done && MedbayMod.Settings.autoReleaseWhenDone)
                {
                    Messages.Message(DoneMessageKey.Translate(occ.pawn.Named("PAWN")),
                        occ.pawn, MessageTypeDefOf.PositiveEvent, false);
                    Release(occ.pawn, true);
                }
                else if (done)
                {
                    occ.finished = true;
                }
            }
        }

        /// <summary>
        /// Takes one medicine from the map. Prefers the WEAKEST medicine that still meets
        /// this rack's requirement, so a bay full of scratches never quietly eats the
        /// glitterworld stock a surgeon is saving.
        /// </summary>
        private bool TryConsumeMedicine()
        {
            if (Map == null)
            {
                return false;
            }
            bool blockGlitterworld = !MedbayMod.Settings.allowGlitterworld && !IgnoreGlitterworldSetting;
            Thing best = null;
            float bestPotency = float.MaxValue;
            foreach (Thing t in Map.listerThings.ThingsInGroup(ThingRequestGroup.Medicine))
            {
                if (t == null || t.Destroyed || t.IsForbidden(Faction.OfPlayer))
                {
                    continue;
                }
                float potency = t.def.GetStatValueAbstract(StatDefOf.MedicalPotency);
                if (potency < MinMedicinePotency)
                {
                    continue;
                }
                if (blockGlitterworld && potency > 1.2f)
                {
                    continue;
                }
                if (potency < bestPotency)
                {
                    bestPotency = potency;
                    best = t;
                }
            }
            if (best == null)
            {
                return false;
            }
            best.SplitOff(1).Destroy();
            return true;
        }

        private void PlayDoorSound()
        {
            if (Spawned)
            {
                SoundDefOf.CryptosleepCasket_Eject?.PlayOneShot(SoundInfo.InMap(this));
            }
        }

        // ---------------------------------------------------------------- UI

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            yield return new Command_Action
            {
                defaultLabel = "MB_Gizmo_Load".Translate(),
                defaultDesc = "MB_Gizmo_Load_Desc".Translate(),
                icon = MedbayTextures.LoadPatients,
                action = delegate { Find.WindowStack.Add(new Dialog_LoadPatients(this)); }
            };

            yield return new Command_Action
            {
                defaultLabel = "MB_Gizmo_Occupants".Translate(occupants.Count),
                defaultDesc = "MB_Gizmo_Occupants_Desc".Translate(),
                icon = MedbayTextures.Occupants,
                Disabled = occupants.Count == 0,
                disabledReason = "MB_Empty".Translate(),
                action = delegate { Find.WindowStack.Add(new Dialog_PodOccupants(this)); }
            };

            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Advance 1 day",
                    action = delegate { RunTreatment(60000); }
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Release all",
                    action = delegate { ReleaseAll(); }
                };
            }
        }

        public override string GetInspectString()
        {
            StringBuilder sb = new StringBuilder();
            string basic = base.GetInspectString();
            if (!basic.NullOrEmpty())
            {
                sb.Append(basic);
            }

            sb.AppendLineIfNotEmpty().Append("MB_Inspect_Occupants".Translate(
                occupants.Count,
                Capacity > 0 ? Capacity.ToString() : "MB_Unlimited".Translate().ToString()));

            if (lastMedicinePerDay > 0f)
            {
                sb.AppendLine().Append("MB_Inspect_Medicine".Translate(lastMedicinePerDay.ToString("F1")));
            }

            float factor = TreatmentFactor;
            if (Mathf.Abs(factor - 1f) > 0.005f)
            {
                sb.AppendLine().Append("MB_Inspect_Factor".Translate(factor.ToStringPercent()));
            }

            AppendInspectExtra(sb);

            if (queued.Count > 0)
            {
                sb.AppendLine().Append("MB_Inspect_Queued".Translate(queued.Count));
            }
            return sb.ToString();
        }
    }
}
