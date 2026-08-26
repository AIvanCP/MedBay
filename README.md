# Medbay

Seven end-game medical buildings for RimWorld 1.6 that treat patients without a doctor
standing over them.

**No DLC required. No Harmony.**

---

## The buildings

| Building | Size | Power | What it does |
|---|---|---|---|
| **Triage bay** | 3×3 | 400 W + 60/patient | tends, heals, cures disease, settles the mind — all at once, for everyone inside |
| **Hyperbaric module** | 1×2 | 350 W | facility; bolts onto a bay and makes it much faster |
| **Dialysis unit** | 3×2 | 250 W + 50/patient | clears toxic buildup and drug tolerances; makes wastepacks |
| **Detox chamber** | 3×3 | 250 W + 60/patient | cures addiction without the mood spiral |
| **Rehabilitation frame** | 3×2 | 500 W + 150 | undoes one permanent injury per 15 days |
| **Vaccination pod** | 2×2 | 150 W + 40/patient | 4 hours in, 15 days of primed immunity |
| **Sterilization emitter** | 1×1 | 120 W | the room reads as sterile while it has power |
| **Vapor diffuser** | 2×2 | 180 W | load it with something, everyone in the room breathes the result |

Research: **clinical automation** (Spacer, 3500) for most of it, **reconstructive medicine**
(Ultra, 7000) for the hyperbaric module and the rehabilitation frame.

---

## Measured numbers

All produced by `Tools/simulate_medbay.py`, which replays the same constants as the C#.

### Triage bay

| | Heal per day |
|---|---|
| Vanilla: lying on a floor | 12.0 |
| Vanilla: hospital bed, tended, good doctor | 26.0 |
| **Bay, bare** | **26.5** |
| Bay + IV drip stand (VFE) | 27.5 |
| Bay + vitals monitor | 28.1 |
| Bay + hyperbaric module | 32.5 |
| Bay + hyperbaric, vitals and IV drip | 35.1 |
| Bay + 2 hyperbaric modules | 38.5 |

So per patient the bare bay **matches** a good doctor in a good bed. The point is that it
does that for **everyone in the rack at once, all day, with nobody attending**.

### Attaching things to a bay

The hyperbaric module is an ordinary **facility**, exactly like a vitals monitor or VFE's
intravenous drip stand: place it near the bay and a link line appears.

| | |
|---|---|
| Size | 1×2, rotatable |
| Range | 3.9 cells, needs line of sight |
| Per bay | up to **2** |
| Offers | `MedicalTendQualityOffset` +0.25, `ImmunityGainSpeedFactor` +0.10 |
| Power | 350 W each |

Both stats are read by the rack:

```
FacilityBonus = 1 + tendQualityOffset + max(0, immunityFactor - 1) × 0.5
```

Immunity is weighted at half because it is a Factor stat sitting on a base of about 1
rather than an offset sitting on 0. Counting only tend quality would have let VFE's IV drip
stand — which offers **only** immunity gain — link to a bay and then do nothing at all.

It also cures disease at 0.22 severity/day and burns off bad memories 2.5× faster — the
psychiatric half. Cost: **1.5 medicine per patient per day**, so ten patients is 15
medicine/day and 1000 W.

Its `MedicalTendQualityOffset` is **0.20**, above the best hospital bed any furniture mod
ships, and that number is not decoration: the rack reads it to set its own speed.

### Dialysis unit

| | |
|---|---|
| Vanilla `ToxicBuildup` decay | 0.08 severity/day |
| Dialysis | **0.35 severity/day — 4.4×** |
| 80% toxic buildup, vanilla | 10.0 days |
| 80% toxic buildup, dialysis | **2.3 days** |
| Wastepacks produced clearing that 80% | 4.8 |

There is **no recipe, item or building in vanilla that touches toxic buildup at all** — the
only cure is waiting. Drug tolerances come down at 0.25/day alongside it.

The toxins do not vanish. They become wastepacks, and those are now your problem.

### Detox chamber

Reads each addiction's own `severityPerDay` rather than replacing it, then doubles it:

| Natural withdrawal | In the chamber |
|---|---|
| 5 days | 2.5 days |
| 8 days | 4.0 days |
| 12 days | 6.0 days |

**Vanilla has no recipe to cure an addiction at all.** The only answer is cold turkey and
the mood collapse that comes with it — which is precisely what this fixes: the patient is
held, so the breaks cannot happen.

Cost is about **4 medicine for an 8-day addiction**. The real price is the pawn being gone
for several days. Takes colonists, prisoners and slaves alike.

**Luciferium is refused** by default. It was designed as a permanent trap and a machine
that walked people out of it would erase the point of the drug. There is a setting.

### Rehabilitation frame

| | |
|---|---|
| One permanent injury, scar or chronic condition | **15 days** |
| Glitterworld medicine per cycle | **12** (600 silver) |
| Healer mech serum | 1300 silver, instant |
| **Frame vs serum** | **46% of the price** |

Under half the price, paid in time. Consumption is 0.80 glitterworld medicine/day — a
trickle, not a drain.

The frame **cannot regrow a missing body part**. That stays the serum's job, so the serum
keeps a reason to exist.

### Vaccination pod

4 hours in the pod, **0.67 medicine per patient**, and 15 days of +35% immunity gain.
Vaccinating ten colonists costs under 7 medicine. This is the only preventive medicine in
the game — build it before the plague season, not during it.

### Sterilization emitter

Contributes **+25 cleanliness while powered, 0 without**. For scale, a butcher table is −20
and the cleanest vanilla terrain is under +1 per cell.

This needed no new system, because room cleanliness is already a live stat lookup:

```csharp
// RoomStatWorker_Cleanliness.GetScore
num += (float)thing.stackCount * thing.GetStatValue(StatDefOf.Cleanliness);
```

A `StatPart` zeroes the contribution when the power is out — there is no tick where a comp
could have intervened.

### Vapor diffuser

One item runs it for **3–12 in-game hours** depending on what it is; the buffer holds 60
hours by default. The hediff is refreshed while a pawn is in the room and expires **one
in-game hour after they leave**.

That short linger is the whole design. If the buff survived a walk across the base, a pawn
could drop in for a second and leave — instead you have to build the room around it.

| In | Out |
|---|---|
| Herbal / industrial medicine | antiseptic vapour: +25% immunity gain |
| Glitterworld medicine, penoxycyline | prophylactic vapour: +40% immunity gain |
| Beer | calming vapour: −15% pain, −0.10 consciousness |
| Smokeleaf joint | haze: −40% pain, −0.15 consciousness, −10% work speed |
| Flake / yayo | stimulant vapour: +15% work speed, +35% rest fall, +0.05 consciousness |

Items with no recipe are simply refused, so there is no "burns your stuff for nothing"
failure. Other mods can add their own with one XML file:

```xml
<VaporRecipeDef MayRequire="some.mod.id">
  <defName>MyMod_Vapor_Whatever</defName>
  <item>SomeDrug</item>
  <hediff>SomeHediff</hediff>
  <hoursPerItem>6</hoursPerItem>
</VaporRecipeDef>
```

---

## How patients get in and out

**In:** the *Admit patients* gizmo lists everyone eligible with a tick box. A colonist with
**Doctor** work enabled carries them over. The building itself is never reserved, so two
doctors can load two patients into the same bay at once.

**Inside:** occupants are **suspended**. Hediffs, needs and mood are all frozen, and
everything that happens to them is applied on purpose by the machine. Nobody bleeds out,
starves or breaks down waiting their turn — that is the safety guarantee, not a side effect.

A pawn who went in mid-breakdown has that mental state ended when they come out, since it
was frozen the whole time and never had a chance to resolve.

**Out:** automatic when treatment finishes (there is a setting), into a free **medical bed**
where one exists — prisoners to a prisoner bed — rather than onto the floor.

---

## What happens when a building is destroyed

`Building_MedicalPodRack.DeSpawn` releases every occupant alive **before** the base
despawn runs, and then drops anything else the container held:

```csharp
public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
{
    if (mode != DestroyMode.WillReplace)
    {
        ReleaseAll(true);
        if (Spawned) innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
    }
    base.DeSpawn(mode);
}
```

`Thing.Destroy` calls `DeSpawn` internally, so deconstruction, a raider's explosion and a
map-edge despawn all take the same path. `WillReplace` is excluded because that is a
same-tick rebuild, not a removal.

Other cases that are handled:

| Case | Behaviour |
|---|---|
| Occupant dies inside | dropped on the next interval by `DropInvalidOccupants` |
| Building loses power | treatment pauses; nothing decays, nobody is at risk |
| Medicine runs out | treatment continues at 25% (setting) or stops; patients are never in danger |
| Occupants window open when the building is destroyed | the window closes itself |
| Vapor diffuser destroyed | its loaded items drop on the floor |
| **Whole mod removed mid-save** | patients are deleted with the building — see below |

**Before uninstalling**, use the **Prepare for uninstall** button in mod settings. It empties
every pod on every map in one click. No mod can make this automatic: once the assembly is
gone, none of its code runs, and RimWorld drops the saved building with everything nested
inside it.

---

## Compatibility

**Vitals monitors and modded medical facilities link straight on.** Facility linking is
one-directional at load time — a facility's `linkableBuildings` is rebuilt from whoever
listed *it* — so a modded monitor would never connect to a building it has not heard of.
`FacilityCompat` finds them by **which stats they offer** (`MedicalTendQualityOffset`,
`ImmunityGainSpeedFactor`, `SurgerySuccessChanceFactor`), adds them, and re-runs
`ResolveReferences` so the reverse list updates. Vanilla's own vitals monitor is picked up
by the same rule — there is no hardcoded list.

`CompProperties_Facility` has a `canLinkToMedBedsOnly` flag that *would* exclude anything
that is not a `Building_Bed`. No vanilla def sets it, so it is left alone rather than
patched around.

**Quality mods**: if anything gives these buildings a quality rating, treatment speed
scales with it (Awful 0.80 → Legendary 1.30). If nothing does, the factor is exactly 1 and
nothing changes.

**Other medical mods**: this sits on the automation axis, not the furniture axis. Bed and
hospital-furniture mods add better beds for doctors to work in; these buildings work when
there is no doctor free. They do not overlap.

---

## Files

| Path | What it is |
|---|---|
| `Source/Medbay/Building_MedicalPodRack.cs` | the shared rack: container, power, medicine, admit/release |
| `Source/Medbay/Buildings.cs` | triage bay, dialysis, detox, rehab frame, vaccination pod |
| `Source/Medbay/MedicalTreatment.cs` | tend / heal / cure / memory relief, anchored to vanilla rates |
| `Source/Medbay/Building_SterilizationEmitter.cs` | the emitter and its Cleanliness StatPart |
| `Source/Medbay/Building_VaporDiffuser.cs` | the diffuser and `VaporRecipeDef` |
| `Source/Medbay/FacilityCompat.cs` | links medical facilities from any mod |
| `Source/Medbay/PodRelease.cs` | where a released patient lands, and the uninstall sweep |
| `Tools/mb_art.py` | regenerates every texture and the preview |
| `Tools/simulate_medbay.py` | replays the balance maths; run it after changing a constant |
| `Tools/validate_mb.py` | static checks: def refs, patch xpaths, class names, translation keys, DefOf |

Build with `dotnet build -c Release` from `Source/Medbay`.
