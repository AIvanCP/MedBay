using RimWorld;
using UnityEngine;
using Verse;

namespace Medbay
{
    public class MedbaySettings : ModSettings
    {
        public int triageCapacity = 0;        // 0 = unlimited
        public int dialysisCapacity = 4;
        public int detoxCapacity = 0;
        public int vaccinationCapacity = 0;

        public float treatmentFactor = 1f;
        public float medicineFactor = 1f;
        public float diffuserBufferHours = 60f;

        public bool autoReleaseWhenDone = true;
        public bool releaseToBed = true;
        public bool workWithoutMedicine = true;
        public bool allowGlitterworld = false;
        public bool detoxLuciferium = false;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref triageCapacity, "triageCapacity", 0);
            Scribe_Values.Look(ref dialysisCapacity, "dialysisCapacity", 4);
            Scribe_Values.Look(ref detoxCapacity, "detoxCapacity", 0);
            Scribe_Values.Look(ref vaccinationCapacity, "vaccinationCapacity", 0);
            Scribe_Values.Look(ref treatmentFactor, "treatmentFactor", 1f);
            Scribe_Values.Look(ref medicineFactor, "medicineFactor", 1f);
            Scribe_Values.Look(ref diffuserBufferHours, "diffuserBufferHours", 60f);
            Scribe_Values.Look(ref autoReleaseWhenDone, "autoReleaseWhenDone", true);
            Scribe_Values.Look(ref releaseToBed, "releaseToBed", true);
            Scribe_Values.Look(ref workWithoutMedicine, "workWithoutMedicine", true);
            Scribe_Values.Look(ref allowGlitterworld, "allowGlitterworld", false);
            Scribe_Values.Look(ref detoxLuciferium, "detoxLuciferium", false);
        }
    }

    public class MedbayMod : Mod
    {
        private static MedbaySettings settings;
        private Vector2 scroll;

        public static MedbaySettings Settings => settings ?? (settings = new MedbaySettings());

        public MedbayMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<MedbaySettings>();
        }

        public override string SettingsCategory() => "Medbay";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 720f);
            Widgets.BeginScrollView(inRect, ref scroll, viewRect);

            Listing_Standard list = new Listing_Standard();
            list.Begin(viewRect);

            list.Label("MB_Setting_TriageCap".Translate(Cap(Settings.triageCapacity)));
            Settings.triageCapacity = Mathf.RoundToInt(list.Slider(Settings.triageCapacity, 0f, 30f));

            list.Label("MB_Setting_DialysisCap".Translate(Cap(Settings.dialysisCapacity)));
            Settings.dialysisCapacity = Mathf.RoundToInt(list.Slider(Settings.dialysisCapacity, 0f, 20f));

            list.Label("MB_Setting_DetoxCap".Translate(Cap(Settings.detoxCapacity)));
            Settings.detoxCapacity = Mathf.RoundToInt(list.Slider(Settings.detoxCapacity, 0f, 30f));

            list.Label("MB_Setting_VaccCap".Translate(Cap(Settings.vaccinationCapacity)));
            Settings.vaccinationCapacity = Mathf.RoundToInt(list.Slider(Settings.vaccinationCapacity, 0f, 30f));

            list.GapLine();
            list.Label("MB_Setting_Treatment".Translate(Settings.treatmentFactor.ToStringPercent()));
            Settings.treatmentFactor = Mathf.Round(list.Slider(Settings.treatmentFactor, 0.1f, 4f) * 20f) / 20f;

            list.Label("MB_Setting_Medicine".Translate(Settings.medicineFactor.ToStringPercent()));
            Settings.medicineFactor = Mathf.Round(list.Slider(Settings.medicineFactor, 0f, 3f) * 20f) / 20f;

            // MB_Setting_DiffuserBuffer slider intentionally removed: the diffuser now only
            // hauls once empty (see WorkGiver_HaulToVaporDiffuser), so diffuserBufferHours is
            // no longer read anywhere. The field and its ExposeData line are kept so old save
            // files with a stored value still load without a Scribe warning.

            list.GapLine();
            list.CheckboxLabeled("MB_Setting_AutoRelease".Translate(), ref Settings.autoReleaseWhenDone,
                "MB_Setting_AutoRelease_Tip".Translate());
            list.CheckboxLabeled("MB_Setting_ReleaseToBed".Translate(), ref Settings.releaseToBed,
                "MB_Setting_ReleaseToBed_Tip".Translate());
            list.CheckboxLabeled("MB_Setting_WorkWithoutMedicine".Translate(), ref Settings.workWithoutMedicine,
                "MB_Setting_WorkWithoutMedicine_Tip".Translate());
            list.CheckboxLabeled("MB_Setting_AllowGlitter".Translate(), ref Settings.allowGlitterworld,
                "MB_Setting_AllowGlitter_Tip".Translate());
            list.CheckboxLabeled("MB_Setting_DetoxLuci".Translate(), ref Settings.detoxLuciferium,
                "MB_Setting_DetoxLuci_Tip".Translate());

            list.Gap();
            if (list.ButtonText("MB_Setting_Reset".Translate(), null, 0.35f))
            {
                settings = new MedbaySettings();
            }

            DrawUninstallSection(list);
            list.End();
            Widgets.EndScrollView();
        }

        private static string Cap(int value)
        {
            return value == 0 ? "MB_Unlimited".Translate().ToString() : value.ToString();
        }

        /// <summary>
        /// The mod cannot protect its patients from being uninstalled - once the assembly
        /// is gone the saved building, and everyone nested inside it, is dropped by the
        /// loader. So the protection has to be a button pressed while the mod is here.
        /// </summary>
        private static void DrawUninstallSection(Listing_Standard list)
        {
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
            {
                return;
            }

            int inside = PodRelease.OccupantsEverywhere();
            list.GapLine();
            GUI.color = inside > 0 ? ColorLibrary.Orange : Color.gray;
            list.Label("MB_Setting_UninstallWarning".Translate(inside));
            GUI.color = Color.white;

            if (list.ButtonText("MB_Setting_Uninstall".Translate(), null, 0.6f))
            {
                if (inside == 0)
                {
                    Messages.Message("MB_UninstallNothingToDo".Translate(), MessageTypeDefOf.NeutralEvent, false);
                }
                else
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "MB_ConfirmUninstall".Translate(inside),
                        delegate
                        {
                            int freed = PodRelease.ReleaseEverywhere();
                            Messages.Message("MB_UninstallDone".Translate(freed),
                                MessageTypeDefOf.PositiveEvent, false);
                        },
                        false));
                }
            }
        }
    }
}
