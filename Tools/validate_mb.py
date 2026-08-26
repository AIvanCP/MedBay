# -*- coding: utf-8 -*-
"""Static checks for Medbay that would otherwise only show up in Player.log.

Checks, in order:
  1. every mod XML file parses
  2. Patches/ files use <Patch> as the root element (a <Defs> root silently does nothing)
  3. every patch xpath resolves against the merged pre-inheritance document
  4. every def reference resolves (MayRequire-guarded nodes are trusted and skipped)
  5. every texPath the defs mention exists on disk
  6. every class named in XML exists, either in Assembly-CSharp or in the mod's own DLL
  7. every "MB_..."-style translation key used from C# exists in the Keyed file, and
     every key in the Keyed file is actually used
  8. every field of MB_DefOf has a matching def

Exit code is non-zero when anything failed.
"""
import io
import os
import re
import sys
import glob
import subprocess
import xml.etree.ElementTree as ET

DATA = r"D:/Game/Rimworld/Data"
MOD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSEMBLY_CSHARP = r"D:/Game/Rimworld/RimWorldWin64_Data/Managed/Assembly-CSharp.dll"
MOD_DLL = os.path.join(MOD, "Assemblies", "Medbay.dll")
SOURCE = os.path.join(MOD, "Source", "Medbay")

failures = []


def fail(msg):
    failures.append(msg)
    print("  FAIL  " + msg)


def xml_files(root, skip_about=True):
    out = []
    for dirpath, _, names in os.walk(root):
        if skip_about and (os.sep + "About") in dirpath:
            continue
        if (os.sep + "obj") in dirpath or (os.sep + "bin") in dirpath:
            continue
        for n in names:
            if n.lower().endswith(".xml"):
                out.append(os.path.join(dirpath, n))
    return out


def parse(path):
    try:
        with io.open(path, encoding="utf-8-sig") as f:
            return ET.parse(f).getroot()
    except Exception as e:
        return e


def parents_of(root):
    m = {}
    for parent in root.iter():
        for child in parent:
            m[child] = parent
    return m


def guarded(el, parents):
    """True when this node, or anything above it, is behind a MayRequire."""
    cur = el
    while cur is not None:
        if cur.get("MayRequire") or cur.get("MayRequireAnyOf"):
            return True
        cur = parents.get(cur)
    return False


# ---------------------------------------------------------------- 0. index
known = set()


def index(root_dir, label):
    n = 0
    for p in xml_files(root_dir):
        r = parse(p)
        if isinstance(r, Exception):
            continue
        for el in r.iter():
            if el.get("Name"):
                known.add(el.get("Name"))
            if el.tag == "defName" and el.text:
                known.add(el.text.strip())
                n += 1
    print("indexed %d defNames from %s" % (n, label))


index(DATA, "vanilla Data + DLC")
index(MOD, "Medbay")

mod_files = [f for f in xml_files(MOD) if os.sep + "Languages" + os.sep not in f]

# ---------------------------------------------------------------- 1. well-formedness
print("\n--- XML well-formedness ---")
for p in xml_files(MOD, skip_about=False):
    r = parse(p)
    if isinstance(r, Exception):
        fail("%s does not parse: %s" % (os.path.relpath(p, MOD), r))
if not failures:
    print("  all mod XML files parse cleanly")

# ---------------------------------------------------------------- 2. patch roots
print("\n--- Patches/ root element ---")
patch_files = sorted(glob.glob(os.path.join(MOD, "Patches", "*.xml")))
if not patch_files:
    print("  (no patch files)")
for p in patch_files:
    r = parse(p)
    tag = r.tag if not isinstance(r, Exception) else "?"
    if tag != "Patch":
        fail("%s root is <%s>, must be <Patch>" % (os.path.basename(p), tag))
    else:
        print("  %-30s root=<Patch> OK" % os.path.basename(p))

# ---------------------------------------------------------------- 3. patch xpaths
# Patches run on the raw XML BEFORE ParentName inheritance, so an xpath aimed at an
# inherited node matches nothing. Resolve them here the same way.
print("\n--- patch xpath resolution ---")
merged = ET.Element("Defs")
for p in xml_files(DATA) + [f for f in mod_files if os.sep + "Patches" + os.sep not in f]:
    r = parse(p)
    if isinstance(r, Exception) or r.tag != "Defs":
        continue
    for child in r:
        merged.append(child)


def et_xpath(expr):
    e = expr.strip()
    if not e.startswith("Defs/"):
        return None
    e = e[len("Defs/"):].replace('"', "'")
    if any(tok in e for tok in (" or ", " and ", "not(", "contains(", "text()", "..")):
        return None
    return e


any_xpath = False
for p in patch_files:
    r = parse(p)
    if isinstance(r, Exception):
        continue
    for xp in r.iter("xpath"):
        if not xp.text:
            continue
        any_xpath = True
        conv = et_xpath(xp.text)
        if conv is None:
            print("  SKIP (too complex to check here)  %s" % xp.text.strip())
            continue
        try:
            hits = merged.findall(conv)
        except SyntaxError as e:
            print("  SKIP (%s)  %s" % (e, xp.text.strip()))
            continue
        if hits:
            print("  %-64s OK, %d match(es)" % (xp.text.strip(), len(hits)))
        else:
            fail("patch xpath matches nothing: %s" % xp.text.strip())
if not any_xpath:
    print("  (no xpaths)")

# ---------------------------------------------------------------- 4. cross-references
REF_TAGS = {
    "researchPrerequisite", "requiredResearchBuilding", "thingDef", "product",
    "hediff", "def", "capacity", "designationCategory", "workType", "chemical",
    "addictionHediff", "toleranceHediff", "workSpeedStat",
}
REF_LIST_TAGS = {
    "prerequisites", "researchPrerequisites", "requiredResearchFacilities",
    "requiredCapacities", "races", "xenotypes", "categories", "disallowedCategories",
    "disallowedThingDefs", "thingCategories", "nullifyingTraits", "products",
}
STAT_CONTAINERS = {"statBases", "costList", "statOffsets", "statFactors"}
# Element names inside these that are not defs.
NON_DEF_TAGS = {"li", "filter", "specialFiltersToDisallow"}

print("\n--- cross-reference check ---")
found_problem = False
for p in mod_files:
    if os.sep + "Patches" + os.sep in p:
        continue
    r = parse(p)
    if isinstance(r, Exception):
        continue
    rel = os.path.relpath(p, MOD)
    parents = parents_of(r)
    for el in r.iter():
        if guarded(el, parents):
            continue
        if el.tag in REF_TAGS and el.text and el.text.strip():
            v = el.text.strip()
            if v not in known:
                fail("%s  <%s> -> %s does not exist" % (rel, el.tag, v))
                found_problem = True
        if el.tag in REF_LIST_TAGS:
            for li in el.findall("li"):
                if guarded(li, parents):
                    continue
                if li.text and li.text.strip() and li.text.strip() not in known:
                    fail("%s  <%s><li> -> %s does not exist" % (rel, el.tag, li.text.strip()))
                    found_problem = True
        if el.tag in STAT_CONTAINERS:
            for child in el:
                if child.tag in NON_DEF_TAGS or guarded(child, parents):
                    continue
                if child.tag not in known:
                    fail("%s  <%s><%s> is not a known stat/thing" % (rel, el.tag, child.tag))
                    found_problem = True
if not found_problem:
    print("  every def reference resolves")

# ---------------------------------------------------------------- 5. textures
print("\n--- texture paths ---")
missing = []
for p in mod_files:
    r = parse(p)
    if isinstance(r, Exception):
        continue
    for el in r.iter():
        if el.tag in ("texPath", "uiIconPath", "iconPath") and el.text:
            v = el.text.strip()
            f = os.path.join(MOD, "Textures", v.replace("/", os.sep) + ".png")
            if not os.path.exists(f):
                missing.append((os.path.relpath(p, MOD), v))
for rel, v in missing:
    fail("texture missing: %s  (%s)" % (v, rel))
if not missing:
    print("  all texPaths present")

# Icons the C# loads by hand are not in any def, so check them separately.
print("\n--- ContentFinder paths used from C# ---")
cs_sources = glob.glob(os.path.join(SOURCE, "*.cs"))
cs_text = ""
for p in cs_sources:
    with io.open(p, encoding="utf-8") as f:
        cs_text += f.read()
for m in re.finditer(r'ContentFinder<Texture2D>\.Get\("([^"]+)"', cs_text):
    v = m.group(1)
    f = os.path.join(MOD, "Textures", v.replace("/", os.sep) + ".png")
    if os.path.exists(f):
        print("  %-46s OK" % v)
    else:
        fail("C# icon missing: %s" % v)

# ---------------------------------------------------------------- 6. class names
print("\n--- class references ---")


def dll_strings(path):
    """Identifier tokens present in an assembly.

    Type names are not always stored as their own run - the metadata heap holds things
    like "$RimWorld|CompProperties_AttachPoints" in one piece - so each printable run is
    split on non-identifier characters. Comparing whole runs produced false "class not
    found" failures for classes that plainly exist.
    """
    if not os.path.exists(path):
        return set()
    with open(path, "rb") as f:
        blob = f.read()
    tokens = set()
    for run in re.findall(rb"[\x20-\x7e]{3,}", blob):
        for tok in re.split(rb"[^A-Za-z0-9_]+", run):
            if len(tok) >= 3:
                tokens.add(tok)
    return tokens


core_strings = dll_strings(ASSEMBLY_CSHARP)
mod_strings = dll_strings(MOD_DLL)
if not mod_strings:
    fail("Assemblies/Medbay.dll not found - build the project first")

CLASS_TAGS = {"thingClass", "driverClass", "giverClass", "workerClass", "hediffClass",
              "thoughtClass", "compClass", "needClass"}
checked = set()
for p in mod_files:
    r = parse(p)
    if isinstance(r, Exception):
        continue
    for el in r.iter():
        vals = []
        if el.tag in CLASS_TAGS and el.text:
            vals.append(el.text.strip())
        if el.get("Class"):
            vals.append(el.get("Class").strip())
        for v in vals:
            if v in checked:
                continue
            checked.add(v)
            short = v.split(".")[-1].encode()
            if short in core_strings or short in mod_strings:
                print("  %-52s OK" % v)
            else:
                fail("class not found in any assembly: %s" % v)

# inspectorTabs entries are class names too
for p in mod_files:
    r = parse(p)
    if isinstance(r, Exception):
        continue
    for el in r.iter("inspectorTabs"):
        for li in el.findall("li"):
            if not li.text:
                continue
            v = li.text.strip()
            if v in checked:
                continue
            checked.add(v)
            if v.split(".")[-1].encode() in core_strings or v.split(".")[-1].encode() in mod_strings:
                print("  %-52s OK" % v)
            else:
                fail("inspector tab class not found: %s" % v)

# ---------------------------------------------------------------- 7. translation keys
print("\n--- translation keys ---")
keyed_path = os.path.join(MOD, "Languages", "English", "Keyed", "Medbay.xml")
keyed = set()
kr = parse(keyed_path)
if isinstance(kr, Exception):
    fail("Keyed file does not parse: %s" % kr)
else:
    for el in kr:
        keyed.add(el.tag)
    print("  %d keys defined" % len(keyed))

used = set(re.findall(r'"(MB_[A-Za-z0-9_]+)"\s*\.\s*Translate', cs_text))
for k in sorted(used):
    if k not in keyed:
        fail("C# uses translation key %s which is not in the Keyed file" % k)
unused = sorted(keyed - used)
for k in unused:
    print("  note: key %s is defined but never used from C#" % k)
if not (used - keyed):
    print("  every key used from C# is defined")

# ---------------------------------------------------------------- 8. DefOf fields
print("\n--- MB_DefOf fields ---")
defof_path = os.path.join(SOURCE, "MB_DefOf.cs")
if os.path.exists(defof_path):
    with io.open(defof_path, encoding="utf-8") as f:
        defof = f.read()
    for m in re.finditer(r"public static \w+ (\w+);", defof):
        name = m.group(1)
        if name in known:
            print("  %-34s OK" % name)
        else:
            fail("MB_DefOf.%s has no matching def" % name)

# ---------------------------------------------------------------- summary
print("\n=====================================================")
if failures:
    print("%d PROBLEM(S):" % len(failures))
    for f_ in failures:
        print("  - " + f_)
    sys.exit(1)
print("all checks passed")
sys.exit(0)
