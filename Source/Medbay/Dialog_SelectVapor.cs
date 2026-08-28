using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Medbay
{
    /// <summary>
    /// Picking what the diffuser breathes out.
    ///
    /// This replaces the storage filter tab the building used to carry. That tab was the
    /// wrong tool twice over: it is a *storage* UI, so it offered corpses, chunks and rock
    /// alongside the eight things that actually do something, and it applied every click
    /// immediately with nothing to confirm.
    ///
    /// What a player actually wants to know here is a short list: what can I load, what
    /// does each one DO, and do I have any. So that is what this shows - one row per
    /// recipe, the effect spelled out, the number in your stockpiles, a search box, and
    /// nothing committed until Confirm is pressed.
    /// </summary>
    public class Dialog_SelectVapor : Window
    {
        private const float RowHeight = 78f;

        private readonly Building_VaporDiffuser diffuser;
        private readonly List<VaporRecipeDef> recipes;
        private readonly Dictionary<VaporRecipeDef, int> stock = new Dictionary<VaporRecipeDef, int>();

        private VaporRecipeDef chosen;
        private string search = "";
        private Vector2 scroll;

        public override Vector2 InitialSize => new Vector2(640f, 620f);

        public Dialog_SelectVapor(Building_VaporDiffuser diffuser)
        {
            this.diffuser = diffuser;
            chosen = diffuser.SelectedRecipe;

            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
            closeOnCancel = true;

            // Auto-generated recipes for modded medicine/drugs only exist once BuildCache()
            // has run once - force that now so this list is complete the first time the
            // dialog is ever opened, not just after some other code path happened to run it.
            Building_VaporDiffuser.EnsureRecipesBuilt();

            recipes = DefDatabase<VaporRecipeDef>.AllDefsListForReading
                .Where(r => r.item != null && r.hediff != null)
                .OrderBy(r => r.item.label)
                .ToList();

            CountStock();
        }

        /// <summary>
        /// How many of each input the colony can actually reach on this map.
        ///
        /// Counted once when the window opens rather than per frame - this walks the map's
        /// thing lists, and the number does not need to be live to the tick.
        /// </summary>
        private void CountStock()
        {
            Map map = diffuser.Map;
            foreach (VaporRecipeDef recipe in recipes)
            {
                int n = 0;
                if (map != null)
                {
                    List<Thing> things = map.listerThings.ThingsOfDef(recipe.item);
                    for (int i = 0; i < things.Count; i++)
                    {
                        if (!things[i].IsForbidden(Faction.OfPlayer))
                        {
                            n += things[i].stackCount;
                        }
                    }
                }
                stock[recipe] = n;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            float y = 0f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, inRect.width, 34f), "MB_Vapor_Title".Translate());
            Text.Font = GameFont.Small;
            y += 38f;

            Widgets.Label(new Rect(0f, y, inRect.width, 42f), "MB_Vapor_Subtitle".Translate());
            y += 46f;

            search = Widgets.TextField(new Rect(0f, y, inRect.width - 90f, 28f), search);
            if (search.NullOrEmpty())
            {
                GUI.color = new Color(1f, 1f, 1f, 0.4f);
                Widgets.Label(new Rect(8f, y + 3f, inRect.width - 100f, 24f),
                    "MB_Vapor_SearchHint".Translate());
                GUI.color = Color.white;
            }
            if (Widgets.ButtonText(new Rect(inRect.width - 84f, y, 84f, 28f),
                    "MB_Vapor_Clear".Translate()))
            {
                search = "";
            }
            y += 36f;

            List<VaporRecipeDef> shown = recipes
                .Where(r => search.NullOrEmpty()
                            || r.item.label.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0
                            || r.hediff.label.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            Rect listRect = new Rect(0f, y, inRect.width, inRect.height - y - 46f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 20f, shown.Count * RowHeight + 4f);
            Widgets.BeginScrollView(listRect, ref scroll, viewRect);

            float ry = 0f;
            foreach (VaporRecipeDef recipe in shown)
            {
                DrawRow(new Rect(0f, ry, viewRect.width, RowHeight - 4f), recipe);
                ry += RowHeight;
            }

            if (shown.Count == 0)
            {
                Widgets.Label(new Rect(0f, 4f, viewRect.width, 30f), "MB_Vapor_NoMatch".Translate());
            }

            Widgets.EndScrollView();

            // ------------------------------------------------------------- buttons
            float by = inRect.height - 38f;

            if (Widgets.ButtonText(new Rect(0f, by, 150f, 34f), "MB_Vapor_Cancel".Translate()))
            {
                Close();
            }

            if (diffuser.SelectedRecipe != null
                && Widgets.ButtonText(new Rect(162f, by, 170f, 34f), "MB_Vapor_ClearChoice".Translate()))
            {
                diffuser.SetSelected(null);
                Close();
            }

            // Nothing happens until this is pressed. Clicking a row only highlights it, so a
            // misclick in the list costs nothing.
            bool changed = chosen != diffuser.SelectedRecipe;
            GUI.color = changed ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            if (Widgets.ButtonText(new Rect(inRect.width - 170f, by, 170f, 34f),
                    "MB_Vapor_Confirm".Translate()) && changed)
            {
                diffuser.SetSelected(chosen);
                Close();
            }
            GUI.color = Color.white;
        }

        /// <summary>
        /// "+15% Work Speed, -10% Consciousness" style summary read straight off the hediff's
        /// first stage. Exists so a row for an auto-generated (modded item) recipe is just as
        /// legible as a hand-written one - the player should never have to burn a stack of
        /// something just to find out what it does.
        /// </summary>
        private static string EffectSummary(HediffDef hediff)
        {
            if (hediff.stages.NullOrEmpty())
            {
                return "";
            }
            HediffStage stage = hediff.stages[0];
            List<string> parts = new List<string>();

            if (stage.statOffsets != null)
            {
                foreach (StatModifier so in stage.statOffsets)
                {
                    // Every statOffset this mod's hediffs use (ImmunityGainSpeed,
                    // WorkSpeedGlobal, RestFallRateFactor) is a percentage-scale offset, so
                    // ToStringPercent is safe here and does not depend on a StatDef.ValueToString
                    // overload that can differ between RimWorld versions.
                    string sign = so.value >= 0f ? "+" : "";
                    parts.Add(so.stat.LabelCap + " " + sign + so.value.ToStringPercent());
                }
            }

            if (stage.capMods != null)
            {
                foreach (PawnCapacityModifier cm in stage.capMods)
                {
                    string sign = cm.offset >= 0f ? "+" : "";
                    parts.Add(cm.capacity.LabelCap + " " + sign + cm.offset.ToStringPercent());
                }
            }

            if (!Mathf.Approximately(stage.painFactor, 1f))
            {
                string sign = stage.painFactor < 1f ? "-" : "+";
                parts.Add("MB_Vapor_Pain".Translate() + " " + sign
                    + Mathf.Abs(1f - stage.painFactor).ToStringPercent());
            }

            return string.Join(", ", parts);
        }

        private void DrawRow(Rect rect, VaporRecipeDef recipe)
        {
            bool isChosen = chosen == recipe;
            int have = stock.TryGetValue(recipe, out int n) ? n : 0;

            if (isChosen)
            {
                Widgets.DrawHighlightSelected(rect);
            }
            else if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
            }

            Rect iconRect = new Rect(rect.x + 4f, rect.y + 5f, 44f, 44f);
            Widgets.ThingIcon(iconRect, recipe.item);

            // Left: what you put in, and whether you have any.
            Rect nameRect = new Rect(iconRect.xMax + 8f, rect.y + 4f, 190f, 24f);
            Widgets.Label(nameRect, recipe.item.LabelCap);

            Rect haveRect = new Rect(iconRect.xMax + 8f, rect.y + 26f, 190f, 24f);
            GUI.color = have > 0 ? new Color(0.65f, 0.85f, 0.65f) : new Color(0.85f, 0.6f, 0.6f);
            Widgets.Label(haveRect, have > 0
                ? "MB_Vapor_InStock".Translate(have)
                : "MB_Vapor_NoneInStock".Translate());
            GUI.color = Color.white;

            // Right: what it actually does, which is the whole reason this window exists.
            Rect effectRect = new Rect(nameRect.xMax + 8f, rect.y + 4f, rect.width - nameRect.xMax - 16f, 24f);
            Widgets.Label(effectRect, "MB_Vapor_Gives".Translate(recipe.hediff.LabelCap));

            Rect detailRect = new Rect(nameRect.xMax + 8f, rect.y + 26f, rect.width - nameRect.xMax - 16f, 24f);
            GUI.color = new Color(1f, 1f, 1f, 0.65f);
            Widgets.Label(detailRect, "MB_Vapor_Detail".Translate(
                recipe.hoursPerItem.ToString("F1"), recipe.severity.ToStringPercent()));
            GUI.color = Color.white;

            // Third line, full width: the actual stat changes, spelled out plainly. Matters
            // most for auto-generated (modded) recipes, since nobody hand-wrote a description
            // for those - the player should be able to tell what a row does without spending
            // stock to find out.
            string summary = EffectSummary(recipe.hediff);
            if (!summary.NullOrEmpty())
            {
                Rect summaryRect = new Rect(iconRect.xMax + 8f, rect.y + 50f,
                    rect.width - iconRect.xMax - 16f, 22f);
                GUI.color = new Color(0.75f, 0.85f, 0.8f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(summaryRect, summary);
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }

            if (!recipe.hediff.description.NullOrEmpty())
            {
                TooltipHandler.TipRegion(rect, recipe.hediff.description);
            }

            if (Widgets.ButtonInvisible(rect))
            {
                chosen = recipe;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }

            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            Widgets.DrawLineHorizontal(rect.x, rect.yMax + 1f, rect.width);
            GUI.color = Color.white;
        }
    }
}
