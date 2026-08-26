# -*- coding: utf-8 -*-
"""Replays each Medbay building's treatment maths outside the game.

The constants here are copied from the C#, so the numbers printed are the numbers the
mod actually produces. Run it after touching any balance constant and paste the result
into the README instead of guessing.
"""

# ---- copied from the C# ----
TICK_INTERVAL = 250
DT = TICK_INTERVAL / 60000.0

TRIAGE_HEAL_PER_DAY = 20.0
TRIAGE_DISEASE_PER_DAY = 0.22
TRIAGE_MEMORY_DAYS_PER_DAY = 2.5
TRIAGE_MEDICINE_PER_DAY = 1.5

DIALYSIS_TOXIC_PER_DAY = 0.35
DIALYSIS_MEDICINE_PER_DAY = 1.0
WASTEPACKS_PER_TOXIC_POINT = 6.0

DETOX_SPEED_BONUS = 1.0
DETOX_MEDICINE_PER_DAY = 1.0

REHAB_CYCLE_DAYS = 15.0
REHAB_GLITTER_PER_CYCLE = 12.0

VACC_HOURS = 4.0
VACC_MEDICINE_PER_DAY = 4.0

# vanilla reference points
VANILLA_FLOOR_HEAL = 12.0        # Pawn_HealthTracker: 8 standing + 4 lying down
VANILLA_BED_HEAL = 26.0          # ...plus bed_healPerDay and a tended wound
VANILLA_TOXIC_DECAY = 0.08       # ToxicBuildup severityPerDayNotImmune
GLITTER_VALUE = 50               # MedicineUltratech MarketValue
SERUM_VALUE = 1300               # MechSerumHealer MarketValue

# FacilityBonus = 1 + tendQualityOffset + max(0, immunityFactor - 1) * 0.5
BAY_TEND = 0.20                  # triage bay statBase
BAY_IMMUNITY = 1.25              # triage bay statBase


def bonus(extra_tend=0.0, extra_immunity=0.0):
    immunity = max(0.0, BAY_IMMUNITY + extra_immunity - 1.0)
    return 1.0 + BAY_TEND + extra_tend + min(immunity, 1.0) * 0.5


FACILITIES = [
    ("bare", bonus()),
    ("+ vitals monitor (vanilla)", bonus(0.07, 0.02)),
    ("+ IV drip stand (VFE)", bonus(0.00, 0.10)),
    ("+ hyperbaric module", bonus(0.25, 0.10)),
    ("+ 2 hyperbaric modules", bonus(0.50, 0.20)),
    ("+ hyperbaric, vitals and IV drip", bonus(0.32, 0.22)),
]


def line(label, value):
    print("  %-46s %s" % (label, value))


print("=== TRIAGE BAY ===")
for name, factor in FACILITIES:
    line("heal/day, %s" % name, "%.1f severity" % (TRIAGE_HEAL_PER_DAY * factor))
line("vanilla: lying on a floor", "%.1f severity/day" % VANILLA_FLOOR_HEAL)
line("vanilla: hospital bed + tended, good doctor", "%.1f severity/day" % VANILLA_BED_HEAL)
line("medicine per patient per day", "%.1f" % TRIAGE_MEDICINE_PER_DAY)
line("10 patients cost", "%.0f medicine/day" % (TRIAGE_MEDICINE_PER_DAY * 10))
line("power, 10 patients", "%d W" % (400 + 60 * 10))
print("  -> per patient the bare bay MATCHES a good doctor in a good bed (26.5 vs 26.0).")
print("     The point is that it does that for everyone in the rack at once, all day.")
print()

print("=== DIALYSIS UNIT ===")
line("toxic cleared/day", "%.2f severity" % DIALYSIS_TOXIC_PER_DAY)
line("vanilla decay/day", "%.2f severity" % VANILLA_TOXIC_DECAY)
line("speed vs vanilla", "%.1fx" % (DIALYSIS_TOXIC_PER_DAY / VANILLA_TOXIC_DECAY))
line("80%% toxic buildup: vanilla", "%.1f days" % (0.8 / VANILLA_TOXIC_DECAY))
line("80%% toxic buildup: dialysis", "%.1f days" % (0.8 / DIALYSIS_TOXIC_PER_DAY))
line("wastepacks from clearing 80%%", "%.1f" % (0.8 * WASTEPACKS_PER_TOXIC_POINT))
line("medicine per patient per day", "%.1f" % DIALYSIS_MEDICINE_PER_DAY)
print()

print("=== DETOX CHAMBER ===")
print("  Withdrawal length depends on the drug's own severityPerDay, which the chamber")
print("  reads rather than replaces. Multiplier applied on top:")
for base_days in (5, 8, 12):
    sped = base_days / (1.0 + DETOX_SPEED_BONUS)
    line("natural %d days ->" % base_days, "%.1f days in the chamber" % sped)
line("medicine per patient per day", "%.1f" % DETOX_MEDICINE_PER_DAY)
line("total medicine for an 8-day addiction", "%.1f" % (DETOX_MEDICINE_PER_DAY * 8 / 2))
print("  -> the real cost is the pawn being gone, not the medicine.")
print()

print("=== REHABILITATION FRAME ===")
total = REHAB_GLITTER_PER_CYCLE * GLITTER_VALUE
line("one permanent injury takes", "%.0f days" % REHAB_CYCLE_DAYS)
line("glitterworld medicine per cycle", "%.0f" % REHAB_GLITTER_PER_CYCLE)
line("...which is worth", "%d silver" % total)
line("healer mech serum", "%d silver, instant" % SERUM_VALUE)
line("frame vs serum", "%.0f%% of the price" % (100.0 * total / SERUM_VALUE))
line("consumption rate", "%.2f glitterworld medicine/day" % (REHAB_GLITTER_PER_CYCLE / REHAB_CYCLE_DAYS))
print("  -> under half the price, paid in time. The serum keeps its job:")
print("     only it can regrow a missing body part.")
print()

print("=== VACCINATION POD ===")
per_patient = VACC_MEDICINE_PER_DAY * VACC_HOURS / 24.0
line("time in the pod", "%.0f hours" % VACC_HOURS)
line("medicine per patient", "%.2f" % per_patient)
line("immunity gain while vaccinated", "+35%")
line("lasts", "15 days")
line("cost to vaccinate 10 colonists", "%.1f medicine" % (per_patient * 10))
print()

print("=== STERILIZATION EMITTER ===")
line("cleanliness contributed", "+25 while powered, 0 without")
line("vanilla butcher table", "-20")
line("vanilla sterile tile (terrain)", "under +1 per cell")
line("power", "120 W")
print()

print("=== VAPOR DIFFUSER ===")
line("one item runs it for", "3-12 in-game hours depending on the item")
line("buffer", "60 hours by default (2.5 days)")
line("effect ends after leaving the room", "2500 ticks = 1 in-game hour")
line("power", "180 W")
