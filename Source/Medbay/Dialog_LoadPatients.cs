using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    /// <summary>
    /// Pick which prisoners the wardens should carry into the rack. Ticking a row only
    /// queues them; a warden still has to walk over and fetch them.
    /// </summary>
    public class Dialog_LoadPatients : Window
    {
        private const float RowHeight = 34f;

        private readonly Building_MedicalPodRack rack;
        private Vector2 scroll;
        private string search = string.Empty;
        private readonly List<Pawn> candidates = new List<Pawn>();

        public override Vector2 InitialSize => new Vector2(640f, 620f);

        public Dialog_LoadPatients(Building_MedicalPodRack rack)
        {
            this.rack = rack;
            doCloseX = true;
            doCloseButton = true;
            absorbInputAroundWindow = true;
            forcePause = false;
        }

        private void RebuildCandidates()
        {
            candidates.Clear();
            Map map = rack.Map;
            if (map == null)
            {
                return;
            }
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead)
                {
                    continue;
                }
                if (!rack.CanEverAcceptPawn(p).Accepted && !rack.Contains(p) && !rack.IsQueued(p))
                {
                    continue;
                }
                if (!search.NullOrEmpty()
                    && p.LabelShortCap.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                candidates.Add(p);
            }
            candidates.SortBy(p => p.LabelShortCap);
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (rack == null || rack.Destroyed || !rack.Spawned)
            {
                Close();
                return;
            }

            RebuildCandidates();

            float y = 0f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, inRect.width, 32f), "MB_Dialog_LoadTitle".Translate());
            Text.Font = GameFont.Small;
            y += 36f;

            Widgets.Label(new Rect(0f, y, inRect.width, 40f), "MB_Dialog_LoadHint".Translate());
            y += 42f;

            Rect searchRect = new Rect(0f, y, inRect.width - 220f, 28f);
            search = Widgets.TextField(searchRect, search);
            if (Widgets.ButtonText(new Rect(inRect.width - 214f, y, 104f, 28f), "MB_QueueAll".Translate()))
            {
                foreach (Pawn p in candidates)
                {
                    if (rack.CanEverAcceptPawn(p).Accepted)
                    {
                        rack.SetQueued(p, true);
                    }
                }
            }
            if (Widgets.ButtonText(new Rect(inRect.width - 104f, y, 104f, 28f), "MB_QueueNone".Translate()))
            {
                foreach (Pawn p in candidates)
                {
                    rack.SetQueued(p, false);
                }
            }
            y += 34f;

            Rect outRect = new Rect(0f, y, inRect.width, inRect.height - y - 42f);
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, candidates.Count * RowHeight + 4f);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);

            float rowY = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                DrawRow(new Rect(0f, rowY, viewRect.width, RowHeight), candidates[i], i);
                rowY += RowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawRow(Rect rect, Pawn pawn, int index)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(rect);
            }
            Widgets.DrawHighlightIfMouseover(rect);

            Widgets.InfoCardButton(rect.x + 2f, rect.y + 6f, pawn);

            bool inside = rack.Contains(pawn);
            AcceptanceReport report = rack.CanEverAcceptPawn(pawn);

            Rect labelRect = new Rect(rect.x + 30f, rect.y, rect.width - 300f, rect.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, pawn.LabelShortCap + " (" + pawn.def.label + ")");

            Rect statusRect = new Rect(rect.xMax - 260f, rect.y, 200f, rect.height);
            GUI.color = Color.gray;
            if (inside)
            {
                GUI.color = ColorLibrary.Green;
                Widgets.Label(statusRect, "MB_StatusInside".Translate());
            }
            else if (!report.Accepted)
            {
                GUI.color = ColorLibrary.RedReadable;
                Widgets.Label(statusRect, report.Reason);
            }
            else if (rack.IsQueued(pawn))
            {
                GUI.color = ColorLibrary.Yellow;
                Widgets.Label(statusRect, "MB_StatusQueued".Translate());
            }
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            if (inside)
            {
                return;
            }

            Rect checkRect = new Rect(rect.xMax - 34f, rect.y + 5f, 24f, 24f);
            bool queued = rack.IsQueued(pawn);
            bool before = queued;
            Widgets.Checkbox(checkRect.position, ref queued, 24f, !report.Accepted);
            if (queued != before)
            {
                rack.SetQueued(pawn, queued);
            }
        }
    }
}
