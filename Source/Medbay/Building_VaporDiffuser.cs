using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Maps an item to the effect its vapour has. A plain Def, so any mod can add its own
    /// with one XML file and no dependency on this one.
    /// </summary>
    public class VaporRecipeDef : Def
    {
        /// <summary>What you put in.</summary>
        public ThingDef item;

        /// <summary>What everyone in the room gets.</summary>
        public HediffDef hediff;

        /// <summary>How long one item keeps the diffuser running, in in-game hours.</summary>
        public float hoursPerItem = 6f;

        public float severity = 1f;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string e in base.ConfigErrors())
            {
                yield return e;
            }
            if (item == null)
            {
                yield return "item is null";
            }
            if (hediff == null)
            {
                yield return "hediff is null";
            }
        }
    }

    /// <summary>
    /// Load it with something, and everyone in the ROOM breathes the result.
    ///
    /// Room-scoped rather than a real gas, because vanilla's gas grid is a hardcoded enum:
    ///
    ///     public enum GasType : short { BlindSmoke = 0, ToxGas = 8, RotStink = 16, DeadlifeDust = 24 }
    ///
    /// There is no room for a fifth. Room scope is also simply the better design: the buff
    /// belongs to a place you built, and walking out ends it, so the room has to be laid
    /// out around the machine instead of the machine being a free aura.
    ///
    /// The hediff is refreshed while a pawn is in the room and expires shortly after they
    /// leave, which is what makes "design the room" the actual gameplay.
    /// </summary>
    public class Building_VaporDiffuser : Building, IThingHolder
    {
        private const int WorkInterval = 120;

        /// <summary>Long enough that leaving is not instant, short enough that a drive-by is useless.</summary>
        public const int LingerTicks = 2500;

        public ThingOwner innerContainer;
        private float hoursLeft;
        private ThingDef activeItem;
        private CompPowerTrader powerComp;

        private static Dictionary<ThingDef, VaporRecipeDef> recipeCache;

        /// <summary>Potency at or above this is treated like ultratech medicine (prophylaxis
        /// instead of plain antiseptic). Vanilla: herbal 0.6, industrial 1.0, ultratech 1.6.</summary>
        private const float HighPotencyThreshold = 1.3f;

        public Building_VaporDiffuser()
        {
            innerContainer = new ThingOwner<Thing>(this, false);
        }

        public bool PowerOn => powerComp == null || powerComp.PowerOn;

        public bool Working => PowerOn && hoursLeft > 0f && ActiveRecipe != null;

        public VaporRecipeDef ActiveRecipe => activeItem != null ? RecipeFor(activeItem) : null;

        public float HoursLeft => hoursLeft;

        /// <summary>Builds the cache if it hasn't been built yet. Safe to call as often as
        /// needed - Dialog_SelectVapor calls this first so it can enumerate the same
        /// auto-generated recipes RecipeFor() would hand out.</summary>
        public static void EnsureRecipesBuilt()
        {
            if (recipeCache == null)
            {
                BuildCache();
            }
        }

        public static VaporRecipeDef RecipeFor(ThingDef def)
        {
            EnsureRecipesBuilt();
            return def != null && recipeCache.TryGetValue(def, out VaporRecipeDef found) ? found : null;
        }

        /// <summary>
        /// Explicit VaporRecipeDefs (this mod's or another mod's) always win. Anything left
        /// over that RimWorld itself already flags as medicine or a drug - vanilla or modded,
        /// since IsMedicine/IsDrug read the same ThingCategory/ingestible fields every mod has
        /// to set for its item to work with doctors, trading, etc - gets an auto-generated
        /// recipe instead of being silently refused.
        ///
        /// Auto-generated defs are registered with DefDatabase, not just kept in a private
        /// dictionary: Scribe_Defs (used for SelectedRecipe) looks defs up by defName through
        /// DefDatabase on load, so an unregistered def would read back as null after a save
        /// reload. Registering also means Dialog_SelectVapor's existing
        /// DefDatabase&lt;VaporRecipeDef&gt; query picks them up for free.
        /// </summary>
        private static void BuildCache()
        {
            recipeCache = new Dictionary<ThingDef, VaporRecipeDef>();

            foreach (VaporRecipeDef recipe in DefDatabase<VaporRecipeDef>.AllDefsListForReading)
            {
                if (recipe.item != null && recipe.hediff != null)
                {
                    recipeCache[recipe.item] = recipe;
                }
            }

            HediffDef antiseptic = DefDatabase<HediffDef>.GetNamed("MB_Vapor_Antiseptic");
            HediffDef prophylaxis = DefDatabase<HediffDef>.GetNamed("MB_Vapor_Prophylaxis");
            HediffDef calm = DefDatabase<HediffDef>.GetNamed("MB_Vapor_Calm");
            HediffDef stimulant = DefDatabase<HediffDef>.GetNamed("MB_Vapor_Stimulant");

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (recipeCache.ContainsKey(def))
                {
                    continue; // an explicit recipe (this mod's or another mod's) already covers it
                }

                VaporRecipeDef made = null;

                if (def.IsMedicine)
                {
                    float potency = def.GetStatValueAbstract(StatDefOf.MedicalPotency);
                    bool highTier = potency >= HighPotencyThreshold;
                    made = new VaporRecipeDef
                    {
                        defName = "MB_Vapor_Auto_" + def.defName,
                        label = def.label,
                        item = def,
                        hediff = highTier ? prophylaxis : antiseptic,
                        hoursPerItem = Mathf.Clamp(6f + potency * 4f, 6f, 14f),
                        severity = Mathf.Clamp(potency * 0.6f, 0.4f, 1f),
                    };
                }
                else if (def.IsDrug)
                {
                    HediffDef picked;
                    switch (def.ingestible.drugCategory)
                    {
                        case DrugCategory.Social:
                            picked = calm;
                            break;
                        case DrugCategory.Hard:
                            picked = stimulant;
                            break;
                        case DrugCategory.Medical:
                            picked = antiseptic;
                            break;
                        default:
                            picked = null;
                            break;
                    }
                    if (picked != null)
                    {
                        made = new VaporRecipeDef
                        {
                            defName = "MB_Vapor_Auto_" + def.defName,
                            label = def.label,
                            item = def,
                            hediff = picked,
                            hoursPerItem = 5f,
                            severity = 0.6f,
                        };
                    }
                }

                if (made != null)
                {
                    DefDatabase<VaporRecipeDef>.Add(made);
                    recipeCache[def] = made;
                }
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            Scribe_Values.Look(ref hoursLeft, "hoursLeft", 0f);
            Scribe_Defs.Look(ref activeItem, "activeItem");
            VaporRecipeDef sel = SelectedRecipe;
            Scribe_Defs.Look(ref sel, "selectedRecipe");
            if (Scribe.mode != LoadSaveMode.Saving)
            {
                SelectedRecipe = sel;
            }
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public ThingOwner GetDirectlyHeldThings() => innerContainer;

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (mode != DestroyMode.WillReplace && Spawned)
            {
                innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
            }
            base.DeSpawn(mode);
        }

        // ---------------------------------------------------------- what to load

        /// <summary>
        /// The one thing this diffuser is set to burn, chosen in Dialog_SelectVapor.
        ///
        /// This used to be a StorageSettings filter and an ITab, which meant the building
        /// presented itself as a storage box: the tab listed every category in the game,
        /// corpses and rock chunks included, and any click took effect at once. A diffuser
        /// takes exactly one kind of input at a time, so it now says so.
        /// </summary>
        public VaporRecipeDef SelectedRecipe { get; private set; }

        public void SetSelected(VaporRecipeDef recipe)
        {
            if (SelectedRecipe == recipe)
            {
                return;
            }
            SelectedRecipe = recipe;

            // Anything already loaded that is no longer wanted goes back on the floor
            // rather than sitting inside forever where no hauler can reclaim it.
            if (Spawned)
            {
                for (int i = innerContainer.Count - 1; i >= 0; i--)
                {
                    if (recipe == null || innerContainer[i].def != recipe.item)
                    {
                        innerContainer.TryDrop(innerContainer[i], Position, Map,
                            ThingPlaceMode.Near, out _);
                    }
                }
            }
        }

        /// <summary>Haulers bring the selected item and nothing else.</summary>
        public bool CanAcceptItem(Thing thing)
        {
            return thing != null && SelectedRecipe != null && thing.def == SelectedRecipe.item;
        }


        // ---------------------------------------------------------------- tick

        protected override void Tick()
        {
            base.Tick();
            if (!this.IsHashIntervalTick(WorkInterval))
            {
                return;
            }

            if (PowerOn && hoursLeft > 0f)
            {
                hoursLeft -= WorkInterval / 2500f;   // 2500 ticks = one in-game hour
                if (hoursLeft <= 0f)
                {
                    hoursLeft = 0f;
                    activeItem = null;
                }
            }

            ConsumeNextItem();

            if (Working)
            {
                ApplyToRoom();
            }
        }

        private void ConsumeNextItem()
        {
            if (hoursLeft > 0.01f || innerContainer.Count == 0)
            {
                return;
            }
            for (int i = 0; i < innerContainer.Count; i++)
            {
                Thing t = innerContainer[i];
                VaporRecipeDef recipe = RecipeFor(t.def);
                if (recipe == null || (SelectedRecipe != null && recipe != SelectedRecipe))
                {
                    continue;
                }
                activeItem = t.def;
                hoursLeft = recipe.hoursPerItem;
                t.SplitOff(1).Destroy();
                return;
            }
        }

        private void ApplyToRoom()
        {
            Room room = this.GetRoom();
            VaporRecipeDef recipe = ActiveRecipe;
            if (room == null || room.TouchesMapEdge || recipe == null)
            {
                return;
            }
            foreach (Thing t in room.ContainedAndAdjacentThings)
            {
                if (!(t is Pawn pawn) || pawn.Dead || !pawn.RaceProps.IsFlesh)
                {
                    continue;
                }
                Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(recipe.hediff);
                if (existing == null)
                {
                    Hediff added = HediffMaker.MakeHediff(recipe.hediff, pawn);
                    added.Severity = recipe.severity;
                    pawn.health.AddHediff(added);
                    existing = added;
                }
                // Refresh the timer so it only ever expires after they leave the room.
                HediffComp_Disappears disappears = existing.TryGetComp<HediffComp_Disappears>();
                if (disappears != null)
                {
                    disappears.ticksToDisappear = LingerTicks;
                }
            }
        }

        // ---------------------------------------------------------------- UI

        /// <summary>How far through the current item we are, 0-1. Drives the bar and the text.</summary>
        public float Progress
        {
            get
            {
                VaporRecipeDef recipe = ActiveRecipe;
                if (recipe == null || recipe.hoursPerItem <= 0f || hoursLeft <= 0f)
                {
                    return 0f;
                }
                return Mathf.Clamp01(1f - hoursLeft / recipe.hoursPerItem);
            }
        }

        public int LoadedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < innerContainer.Count; i++)
                {
                    n += innerContainer[i].stackCount;
                }
                return n;
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            yield return new Command_Action
            {
                defaultLabel = "MB_Vapor_Gizmo".Translate(),
                defaultDesc = SelectedRecipe == null
                    ? "MB_Vapor_GizmoDesc_None".Translate().ToString()
                    : "MB_Vapor_GizmoDesc".Translate(SelectedRecipe.item.label,
                        SelectedRecipe.hediff.label).ToString(),
                icon = SelectedRecipe != null
                    ? SelectedRecipe.item.uiIcon
                    : ContentFinder<UnityEngine.Texture2D>.Get("UI/Commands/SelectNextTransporter", false),
                action = delegate
                {
                    Find.WindowStack.Add(new Dialog_SelectVapor(this));
                }
            };
        }

        public override string GetInspectString()
        {
            StringBuilder sb = new StringBuilder();
            string basic = base.GetInspectString();
            if (!basic.NullOrEmpty())
            {
                sb.Append(basic);
            }

            if (SelectedRecipe == null)
            {
                sb.AppendLineIfNotEmpty().Append("MB_Inspect_DiffuserNoChoice".Translate());
                return sb.ToString();
            }

            sb.AppendLineIfNotEmpty().Append("MB_Inspect_DiffuserSet".Translate(
                SelectedRecipe.item.label, SelectedRecipe.hediff.label));

            VaporRecipeDef recipe = ActiveRecipe;
            if (recipe != null && hoursLeft > 0f)
            {
                sb.AppendLine().Append("MB_Inspect_Diffusing".Translate(
                    activeItem.label, recipe.hediff.label, hoursLeft.ToString("F1"),
                    Progress.ToStringPercent()));
            }
            else
            {
                sb.AppendLine().Append("MB_Inspect_DiffuserIdle".Translate());
            }

            sb.AppendLine().Append("MB_Inspect_DiffuserLoaded".Translate(LoadedCount));
            return sb.ToString();
        }

        /// <summary>
        /// A bar over the building, so "is it running and how far along" is answerable
        /// without selecting it. Vanilla does the same for fermenting barrels.
        /// </summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (!Working)
            {
                return;
            }

            GenDraw.FillableBarRequest r = default;
            r.center = drawLoc + Vector3.up * 0.1f;
            r.size = new Vector2(0.9f, 0.16f);
            r.fillPercent = Progress;
            r.filledMat = BarFilled;
            r.unfilledMat = BarUnfilled;
            r.margin = 0.12f;
            Rot4 rot = Rot4.North;
            rot.Rotate(RotationDirection.Clockwise);
            r.rotation = rot;
            GenDraw.DrawFillableBar(r);
        }

        private static readonly Material BarFilled =
            SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.35f, 0.72f, 0.62f));

        private static readonly Material BarUnfilled =
            SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.12f, 0.14f, 0.14f));
    }
}
