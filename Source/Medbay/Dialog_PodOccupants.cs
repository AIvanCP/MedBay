using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>Who is in the rack, how far along they are, and the button to let them out.</summary>
    [StaticConstructorOnStartup]
    public class Dialog_PodOccupants : Window
    {
        private const float RowHeight = 42f;

        private static readonly Texture2D BarTex =
            SolidColorMaterials.NewSolidColorTexture(new Color(0.32f, 0.66f, 0.55f));
        private static readonly Texture2D BarBgTex =
            SolidColorMaterials.NewSolidColorTexture(new Color(0.12f, 0.12f, 0.12f));

        private readonly Building_MedicalPodRack rack;
        private Vector2 scroll;
        private Pawn pendingRelease;

        public override Vector2 InitialSize => new Vector2(740f, 620f);

        public Dialog_PodOccupants(Building_MedicalPodRack rack)
        {
            this.rack = rack;
            doCloseX = true;
            doCloseButton = true;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (rack == null || rack.Destroyed || !rack.Spawned)
            {
                Close();
                return;
            }

            float y = 0f;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, inRect.width, 32f),
                "MB_Dialog_OccupantsTitle".Translate(rack.Occupants.Count));
            Text.Font = GameFont.Small;
            y += 36f;

            Widgets.Label(new Rect(0f, y, inRect.width, 44f), "MB_Dialog_OccupantsHint".Translate());
            y += 48f;

            if (Widgets.ButtonText(new Rect(inRect.width - 180f, y, 180f, 28f), "MB_ReleaseAll".Translate()))
            {
                int count = rack.Occupants.Count;
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "MB_ConfirmReleaseAll".Translate(count), delegate { rack.ReleaseAll(); }, false));
            }
            y += 34f;

            List<MedPodOccupant> occupants = rack.Occupants;
            Rect outRect = new Rect(0f, y, inRect.width, inRect.height - y - 42f);
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, occupants.Count * RowHeight + 4f);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);

            float rowY = 0f;
            for (int i = 0; i < occupants.Count; i++)
            {
                DrawRow(new Rect(0f, rowY, viewRect.width, RowHeight), occupants[i], i);
                rowY += RowHeight;
            }
            Widgets.EndScrollView();

            if (pendingRelease != null)
            {
                rack.Release(pendingRelease);
                pendingRelease = null;
            }
        }

        private void DrawRow(Rect rect, MedPodOccupant occ, int index)
        {
            if (occ?.pawn == null)
            {
                return;
            }
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(rect);
            }
            Widgets.DrawHighlightIfMouseover(rect);
            Widgets.InfoCardButton(rect.x + 2f, rect.y + 10f, occ.pawn);

            Text.Anchor = TextAnchor.MiddleLeft;
            Rect nameRect = new Rect(rect.x + 30f, rect.y, 170f, rect.height);
            Widgets.Label(nameRect, occ.pawn.LabelShortCap);

            float progress = rack.RowProgress(occ);
            Rect barRect = new Rect(nameRect.xMax + 6f, rect.y + 11f, 140f, 20f);
            if (progress >= 0f)
            {
                Widgets.FillableBar(barRect, Mathf.Clamp01(progress), BarTex, BarBgTex, true);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(barRect, Mathf.Clamp01(progress).ToStringPercent());
                Text.Anchor = TextAnchor.MiddleLeft;
            }

            Rect infoRect = new Rect(barRect.xMax + 10f, rect.y, rect.width - barRect.xMax - 130f, rect.height);
            string info = rack.RowStatus(occ) + "  " + "MB_Row_Days".Translate(occ.DaysInside.ToString("F1"));
            if (occ.finished)
            {
                GUI.color = ColorLibrary.Green;
            }
            Widgets.Label(infoRect, info);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonText(new Rect(rect.xMax - 110f, rect.y + 6f, 105f, 30f), "MB_Release".Translate()))
            {
                pendingRelease = occ.pawn;
            }
        }
    }
}
