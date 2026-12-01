"""Build The Norns PvP database (pvp_db.json) from EVE static data (SDE, FSD JSON dump).

Usage:
    python -I build_pvpdb.py <sde_dir> <out_file>

<sde_dir> holds fsd_built/*.json (types, groups, categories, typedogma, dogmaattributes,
metagroups) and phobos/metadata.0.json. The data is CCP's; no code of any third-party
tool is used here. Only published types of the needed categories and only the needed
attributes go into the output.

Output layout (all records are keyed by typeID as a string):
    meta      source build, dump time, counts, limits
    ships     hull: group, race, meta, sig, speed, cap, rech (capacitor recharge time, ms), capBonus (traits, skills
              at V: % to capacity, % to recharge time), hp [shield, armor, hull],
              res {sh, ar, hu}: [em, th, ki, ex] resist in % (hull base, no skills/fit)
    weapons   turrets, launchers, smart bombs, vorton, breacher: kind, range data,
              charge groups + size, possible damage types (from the compatible charges),
              spool (Triglavian)
    charges   ammo, crystals, missiles, exotic plasma: dmg [em, th, ki, ex], multipliers,
              missile flight / explosion data
    drones    dmg, multiplier, range, tracking, speed, ewar effect if any
    ewar      kind (scram, point, web, grapple, neut, nos, ecm, burst_jammer, damp,
              weapon_disruptor, painter, bubble, shield_disruptor), range, cycle, strength
    reps      kind (remote_shield, remote_armor, remote_hull, remote_cap), amount, cycle, range
    tank      modules and rigs that change resists, HP or the capacitor (capacity, recharge time) (for the fit paste)
    names     name -> typeID for every SDE language (only the types above)
    fallback  group keyword -> kind, for names that are not in the DB (mutated, NPC)
"""
import glob
import io
import json
import os
import re
import sys
import time

DT = ("em", "th", "ki", "ex")
LANGS = ("en-us", "de", "fr", "ja", "ru", "zh", "ko", "es")
RACES = {1: "Caldari", 2: "Minmatar", 4: "Amarr", 8: "Gallente", 16: "Jove", 32: "Pirate",
         128: "ORE", 135: "Triglavian", 168: "EDENCOM"}


def load(sde, pattern):
    out = {}
    for f in sorted(glob.glob(os.path.join(sde, "fsd_built", pattern))):
        with open(f, encoding="utf-8") as h:
            out.update(json.load(h))
    return out


def rnd(v, n=4):
    if v is None:
        return None
    r = round(float(v), n)
    return int(r) if r == int(r) else r


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    sde, out_file = sys.argv[1], sys.argv[2]
    t0 = time.time()
    types = load(sde, "types.*.json")
    groups = load(sde, "groups.*.json")
    cats = load(sde, "categories.*.json")
    tdog = load(sde, "typedogma.*.json")
    attrs = load(sde, "dogmaattributes.*.json")
    metas = load(sde, "metagroups.*.json")
    with open(os.path.join(sde, "phobos", "metadata.0.json"), encoding="utf-8") as h:
        md = {r["field_name"]: r["field_value"] for r in json.load(h)}

    # hull resist bonuses from the ship traits (English text): role bonus as is, per-level bonus x5
    # (all skills at V). Mode bonuses ("while ... Mode") and misc penalties are left out.
    hull_bonus = {}
    cap_bonus = {}  # capacitor traits, skills at V: "cap" % to capacity, "rech" % to recharge time (minus: faster)
    hp_bonus = {}   # % to the HP of armor plates ("plate") and shield extenders ("ext"), mostly battleship role bonuses
    dmg_bonus = {}  # weapon damage / rate of fire traits, skills at V: [{"s": dmg|rof, "p": %, "w": [weapon phrases], "t": [types]}]

    def weapon_trait(text):
        # "bonus to kinetic Light Missile, Heavy Missile and Heavy Assault Missile damage" -> dmg, [light missile, ...], [ki]
        low = text.lower().strip()
        if not low.startswith("bonus to ") or any(x in low for x in ("while", "per cycle", "maximum damage multiplier", "security status")):
            return None
        stat = "rof" if "rate of fire" in low else "dmg" if re.search(r"\bdamage\b", low) else None
        if not stat:
            return None
        body = low[len("bonus to "):]
        body = re.sub(r"\b(rate of fire|damage|hitpoints|tracking speed|tracking|optimal range|ore mining yield|mining yield)\b", " ", body)
        types_ = [k for w, k in (("em", "em"), ("thermal", "th"), ("kinetic", "ki"), ("explosive", "ex")) if re.search(r"\b" + w + r"\b", body)]
        body = re.sub(r"\b(em|thermal|kinetic|explosive)\b", " ", body)
        out = []
        for ph in re.split(r",\s*(?:and\s+)?|\s+and\s+", body):
            ph = re.sub(r"\s+", " ", ph).strip(" ,")
            ph = re.sub(r"\s+launchers?$", "", ph)
            ph = re.sub(r"(missile|rocket|drone|torpedo|turret)s$", r"\1", ph)
            if ph:
                out.append(ph)
        if not out:
            return None
        r = {"s": stat, "w": out}
        if types_ and len(types_) < 4:
            r["t"] = types_
        return r
    tpath = os.path.join(sde, "phobos", "traits.0.json")
    if os.path.exists(tpath):
        import re
        layers_re = re.compile(r"bonus to all ((?:shield|armor|hull|,| and |\s)+) resistances$", re.I)
        with open(tpath, encoding="utf-8") as h:
            traits = json.load(h)
        for t in traits:
            en = t["traits"].get("en-us", {})
            for sec, v in en.items():
                if sec not in ("role", "skills"):
                    continue
                for block in (v if isinstance(v, list) else [v]):
                    hdr = re.sub(r"\s+bonuses.*$", "", block.get("header", "") or "", flags=re.I).strip() if sec == "skills" else None
                    for b in block.get("bonuses", []):
                        text = re.sub(r"<[^>]+>", "", b.get("text", "")).strip()
                        m = layers_re.search(text)
                        if b.get("number") and "while" not in text and re.match(r"bonus to (Armor Plate|Shield Extender|Armor Plates and Shield Extenders)( hitpoints)?$", text, re.I):
                            pct = float(b["number"].rstrip("%")) * (5 if sec == "skills" else 1)
                            hpb = hp_bonus.setdefault(str(t["typeID"]), {})
                            for word, key in (("armor plate", "plate"), ("shield extender", "ext")):
                                if word in text.lower():
                                    hpb[key] = round(hpb.get(key, 0) + pct, 2)
                        low = text.lower()
                        wt = weapon_trait(text) if b.get("number") else None
                        if wt:
                            wt["p"] = round(float(b["number"].rstrip("%")) * (5 if sec == "skills" else 1), 2)
                            if sec == "skills" and hdr:
                                wt["pl"] = round(float(b["number"].rstrip("%")), 4)   # per level of the skill "skn"
                                wt["skn"] = hdr
                            dmg_bonus.setdefault(str(t["typeID"]), []).append(wt)
                        if b.get("number") and "while" not in low and "capacitor" in low and "gj" not in low:
                            pct = abs(float(b["number"].rstrip("%"))) * (5 if sec == "skills" else 1)
                            key = sign = None
                            if re.match(r"bonus to (ship )?capacitor capacity$", low):
                                key, sign = "cap", 1
                            elif re.match(r"(reduction in|bonus to) (ship )?capacitor recharge (time|rate)$", low):
                                key, sign = "rech", -1
                            elif re.match(r"penalty to (ship )?capacitor recharge time$", low):
                                key, sign = "rech", 1
                            if key:
                                cb = cap_bonus.setdefault(str(t["typeID"]), {})
                                cb[key] = round(cb.get(key, 0) + sign * pct, 2)
                        if not m or "while" in text or not b.get("number"):
                            continue
                        pct = float(b["number"].rstrip("%")) * (5 if sec == "skills" else 1)
                        hb = hull_bonus.setdefault(str(t["typeID"]), {})
                        for word, key in (("shield", "sh"), ("armor", "ar"), ("hull", "hu")):
                            if word in m.group(1).lower():
                                hb[key] = round(hb.get(key, 0) + pct, 2)

    aid = {a["name"]: int(k) for k, a in attrs.items()}
    missing = set()

    def A(t, name, default=None):
        i = aid.get(name)
        if i is None:
            missing.add(name)
            return default
        return t["_a"].get(i, default)

    # attach dogma attributes to types
    for k, t in types.items():
        d = tdog.get(k)
        t["_a"] = {x["attributeID"]: x["value"] for x in d["dogmaAttributes"]} if d else {}

    gname = {int(k): g["groupName"]["en-us"] for k, g in groups.items()}
    gcat = {int(k): g["categoryID"] for k, g in groups.items()}
    mname = {int(k): m.get("name", {}).get("en-us", "") if isinstance(m.get("name"), dict) else m.get("name", "")
             for k, m in metas.items()}

    def pub(t):
        return t.get("published") == 1 and gcat.get(t["groupID"]) is not None

    def base(t):
        r = {"g": gname.get(t["groupID"], "?"), "n": t["typeName"].get("en-us", "")}
        if t.get("metaGroupID"):
            r["meta"] = mname.get(t["metaGroupID"], "")
        return r

    def dmg(t):
        return [rnd(A(t, n, 0), 2) for n in ("emDamage", "thermalDamage", "kineticDamage", "explosiveDamage")]

    def res(t, layer):
        names = {"sh": ("shieldEmDamageResonance", "shieldThermalDamageResonance", "shieldKineticDamageResonance", "shieldExplosiveDamageResonance"),
                 "ar": ("armorEmDamageResonance", "armorThermalDamageResonance", "armorKineticDamageResonance", "armorExplosiveDamageResonance"),
                 "hu": ("emDamageResonance", "thermalDamageResonance", "kineticDamageResonance", "explosiveDamageResonance")}[layer]
        return [rnd((1 - A(t, n, 1)) * 100, 1) for n in names]

    ships, weapons, charges, drones, ewar, reps, tank, dmgmods = {}, {}, {}, {}, {}, {}, {}, {}
    # damage modules and rigs -> the weapon family they act on
    DMG_FOR = {"Ballistic Control system": "missile", "Ballistic Control System": "missile", "Launcher": "missile",
               "Gyrostabilizer": "projectile", "Projectile Weapon": "projectile", "Heat Sink": "energy", "Energy Weapon": "energy",
               "Magnetic Field Stabilizer": "hybrid", "Hybrid Weapon": "hybrid", "Entropic Radiation Sink": "precursor",
               "Precursor Weapon": "precursor", "Drone Damage Modules": "drone", "Drones": "drone",
               "Vorton Projector Upgrade": "vorton"}
    keep = set()

    TURRET = {"Energy Weapon", "Projectile Weapon", "Hybrid Weapon", "Precursor Weapon"}
    EWAR_G = {"Stasis Web": "web", "Stasis Grappler": "grapple", "Energy Neutralizer": "neut",
              "Energy Nosferatu": "nos", "ECM": "ecm", "Burst Jammer": "burst_jammer",
              "Sensor Dampener": "damp", "Weapon Disruptor": "weapon_disruptor",
              "Target Painter": "painter", "Warp Disrupt Field Generator": "bubble",
              "Interdiction Sphere Launcher": "bubble", "Shield Disruptor": "shield_disruptor"}
    REP_G = {"Remote Shield Booster": "remote_shield", "Ancillary Remote Shield Booster": "remote_shield",
             "Remote Armor Repairer": "remote_armor", "Ancillary Remote Armor Repairer": "remote_armor",
             "Mutadaptive Remote Armor Repairer": "remote_armor", "Remote Hull Repairer": "remote_hull",
             "Remote Capacitor Transmitter": "remote_cap"}
    TANK_ATTR = ("emDamageResistanceBonus", "thermalDamageResistanceBonus", "kineticDamageResistanceBonus",
                 "explosiveDamageResistanceBonus", "capacitorBonus", "capacitorCapacityMultiplier",
                 "capacitorRechargeRateMultiplier", "capRechargeBonus", "capacitorCapacityBonus", "armorHPBonusAdd", "capacityBonus", "armorHPMultiplier",
                 "shieldCapacityMultiplier", "structureHPMultiplier", "resistanceShiftAmount", "signatureRadiusAdd",
                 "armorHpBonus", "shieldCapacityBonus", "hullHpBonus", "resistanceMultiplier") + tuple(
        p + d + "DamageResonance" for p in ("shield", "armor", "hull") for d in ("Em", "Thermal", "Kinetic", "Explosive"))

    # charges first: weapons need them for the possible damage types
    charge_by_group = {}
    for k, t in types.items():
        if not pub(t) or gcat[t["groupID"]] != 8:
            continue
        d = dmg(t)
        if not any(d):
            continue
        r = base(t)
        r["dmg"] = d
        r["size"] = rnd(A(t, "chargeSize"))
        for key, name in (("rangeMult", "weaponRangeMultiplier"), ("falloffMult", "fallofMultiplier"),
                          ("trackMult", "trackingSpeedMultiplier")):
            v = A(t, name)
            if v not in (None, 1, 1.0):
                r[key] = rnd(v)
        if A(t, "aoeCloudSize"):
            r["missile"] = {"velocity": rnd(A(t, "maxVelocity")), "flight_ms": rnd(A(t, "explosionDelay")),
                            "er": rnd(A(t, "aoeCloudSize")), "ev": rnd(A(t, "aoeVelocity")),
                            "drf": rnd(A(t, "aoeDamageReductionFactor"))}
        cg = gname.get(t["groupID"], "")
        if r.get("missile") is not None:
            r["cls"] = re.sub(r"^(advanced|auto-targeting) ", "", cg.lower())
        charges[k] = r
        charge_by_group.setdefault(t["groupID"], []).append((k, r))
        keep.add(k)

    for k, t in types.items():
        if not pub(t):
            continue
        cat, g = gcat[t["groupID"]], gname[t["groupID"]]
        if cat == 6:
            r = base(t)
            r["race"] = RACES.get(t.get("raceID"), "Other")
            r["sig"] = rnd(A(t, "signatureRadius"))
            r["speed"] = rnd(A(t, "maxVelocity"))
            r["cap"] = rnd(A(t, "capacitorCapacity"))
            r["rech"] = rnd(A(t, "rechargeRate"))
            if k in cap_bonus:
                r["capBonus"] = cap_bonus[k]
            r["hp"] = [rnd(A(t, "shieldCapacity", 0)), rnd(A(t, "armorHP", 0)), rnd(A(t, "hp", 0))]
            r["res"] = {l: res(t, l) for l in ("sh", "ar", "hu")}
            if k in hull_bonus:
                r["resBonus"] = hull_bonus[k]  # % to all resists of a layer, skills at V, not stacking penalized
            if k in hp_bonus:
                r["hpBonus"] = hp_bonus[k]  # % to the HP that plates / extenders add
            if k in dmg_bonus:
                r["dmgBonus"] = dmg_bonus[k]
            ships[k] = r
        elif cat == 87:  # fighters: damage sits on the attack abilities
            r = base(t)
            r["fighter"] = True
            for key, pre in (("dmg", "fighterAbilityAttackMissileDamage"), ("dmg2", "fighterAbilityMissilesDamage")):
                d = [rnd(A(t, pre + s, 0), 2) for s in ("EM", "Therm", "Kin", "Exp")]
                if any(d):
                    r[key] = d
            r["speed"] = rnd(A(t, "maxVelocity"))
            r["sig"] = rnd(A(t, "signatureRadius"))
            drones[k] = r
        elif cat == 18:
            r = base(t)
            d = dmg(t)
            if any(d):
                r["dmg"] = d
                r["mult"] = rnd(A(t, "damageMultiplier"))
                r["optimal"] = rnd(A(t, "maxRange"))
                r["falloff"] = rnd(A(t, "falloff"))
                r["tracking"] = rnd(A(t, "trackingSpeed"))
                r["rof_ms"] = rnd(A(t, "speed"))
                vol = t.get("volume") or 0
                size = "sentry" if (A(t, "maxVelocity") or 0) < 1 else "light" if vol <= 5 else "medium" if vol <= 10 else "heavy"
                r["cls"] = size
                if A(t, "techLevel") == 2:
                    r["t2"] = 1   # the drone specialization skill acts on T2 drones only
            r["speed"] = rnd(A(t, "maxVelocity"))
            r["sig"] = rnd(A(t, "signatureRadius"))
            for kind, name in (("neut", "energyNeutralizerAmount"), ("web", "speedFactor")):
                v = A(t, name)
                if v and g in ("Energy Neutralizer Drone", "Stasis Webifying Drone"):
                    r["ewar"] = {"kind": kind, "amount": rnd(v)}
            drones[k] = r
        elif cat == 7:
            r = base(t)
            cycle = A(t, "speed") or A(t, "duration")
            if g in TURRET or g.startswith("Missile Launcher") or g in ("Smart Bomb", "Vorton Projector", "Breacher Pod Launchers", "Super Weapon"):
                r["kind"] = ("turret" if g in TURRET else "launcher" if g.startswith("Missile Launcher")
                             else "smartbomb" if g == "Smart Bomb" else "vorton" if g == "Vorton Projector"
                             else "doomsday" if g == "Super Weapon" else "breacher")
                for key, name in (("optimal", "maxRange"), ("falloff", "falloff"), ("tracking", "trackingSpeed"),
                                  ("mult", "damageMultiplier"), ("size", "chargeSize")):
                    v = A(t, name)
                    if v:
                        r[key] = rnd(v)
                if cycle:
                    r["rof_ms"] = rnd(cycle)
                # the class the traits and skills name: "medium hybrid turret", "heavy assault missile", "light entropic disintegrator"
                if g in ("Energy Weapon", "Hybrid Weapon", "Projectile Weapon") and A(t, "chargeSize"):
                    r["cls"] = {1: "small", 2: "medium", 3: "large", 4: "capital"}.get(int(A(t, "chargeSize")), "?") + " " + g.split()[0].lower() + " turret"
                elif g == "Precursor Weapon":
                    m = re.search(r"\b(light|heavy|supratidal|ultratidal)\b", r["n"].lower())
                    if m:
                        r["cls"] = m.group(1) + " entropic disintegrator"
                elif r.get("kind") == "vorton":
                    m = re.search(r"\b(small|medium|large|capital)\b", r["n"].lower())
                    if m:
                        r["cls"] = m.group(1) + " vorton projector"
                elif g.startswith("Missile Launcher"):
                    r["cls"] = {"Rocket": "rocket", "Light": "light missile", "Rapid Light": "rapid light missile", "Heavy": "heavy missile",
                                "Heavy Assault": "heavy assault missile", "Rapid Heavy": "rapid heavy missile", "Cruise": "cruise missile",
                                "Torpedo": "torpedo", "Rapid Torpedo": "rapid torpedo", "XL Torpedo": "xl torpedo",
                                "XL Cruise": "xl cruise missile"}.get(g[len("Missile Launcher "):], g.lower())
                if A(t, "techLevel") == 2:
                    r["t2"] = 1   # the weapon specialization skill acts on T2 weapons only
                cg = [int(A(t, "chargeGroup%d" % i)) for i in range(1, 6) if A(t, "chargeGroup%d" % i)]
                if cg:
                    r["chargeGroups"] = [gname.get(x, str(x)) for x in cg]
                    possible = set()
                    for x in cg:
                        for ck, cr in charge_by_group.get(x, []):
                            if r.get("size") is None or cr.get("size") in (None, r.get("size")):
                                possible.update(DT[i] for i, v in enumerate(cr["dmg"]) if v)
                    r["types"] = [x for x in DT if x in possible]
                d = dmg(t)
                if any(d):  # smart bombs, vorton carry their own damage
                    r["dmg"] = d
                    r["types"] = [DT[i] for i, v in enumerate(d) if v]
                per, mx = A(t, "damageMultiplierBonusPerCycle"), A(t, "damageMultiplierBonusMax")
                if per:
                    r["spool"] = {"perCycle": rnd(per), "max": rnd(mx)}
                weapons[k] = r
            elif g in EWAR_G or g == "Warp Scrambler":
                if g == "Warp Scrambler":
                    kind = "scram" if "Scrambl" in r["n"] else "point"
                else:
                    kind = EWAR_G[g]
                r["kind"] = kind
                for key, name in (("range", "maxRange"), ("falloff", "falloffEffectiveness"),
                                  ("strength", "warpScrambleStrength"), ("amount", "energyNeutralizerAmount"),
                                  ("drain", "powerTransferAmount"), ("speedFactor", "speedFactor"),
                                  ("sigBonus", "signatureRadiusBonus"), ("lockRangeBonus", "maxTargetRangeBonus"),
                                  ("scanResBonus", "scanResolutionBonus"), ("optimalBonus", "maxRangeBonus"),
                                  ("falloffBonus", "falloffBonus"), ("trackingBonus", "trackingSpeedBonus"),
                                  ("missileVelBonus", "missileVelocityBonus"), ("explVelBonus", "aoeVelocityBonus"),
                                  ("radius", "empFieldRange"),
                                  ("ecmGrav", "scanGravimetricStrengthBonus"), ("ecmLadar", "scanLadarStrengthBonus"),
                                  ("ecmMagn", "scanMagnetometricStrengthBonus"), ("ecmRadar", "scanRadarStrengthBonus")):
                    v = A(t, name)
                    if v:
                        r[key] = rnd(v)
                if cycle:
                    r["cycle_ms"] = rnd(cycle)
                ewar[k] = r
            elif g in DMG_FOR or (g.startswith("Rig ") and DMG_FOR.get(g[4:])):
                fam = DMG_FOR.get(g) or DMG_FOR.get(g[4:])
                mods = {}
                for key, name in (("dmg", "damageMultiplier"), ("dmg", "missileDamageMultiplierBonus"), ("rof", "speedMultiplier"),
                                  ("drone", "droneDamageBonus")):
                    v = A(t, name)
                    if v not in (None, 0, 1, 1.0):
                        mods[key] = rnd(v)
                if not mods:
                    continue
                r["for"] = fam
                r.update(mods)
                r["slot"] = "rig" if g.startswith("Rig ") else "module"
                dmgmods[k] = r
            elif g in REP_G:
                r["kind"] = REP_G[g]
                for key, name in (("amount", {"remote_shield": "shieldBonus", "remote_armor": "armorDamageAmount",
                                              "remote_hull": "structureDamageAmount", "remote_cap": "powerTransferAmount"}[REP_G[g]]),
                                  ("range", "maxRange"), ("falloff", "falloffEffectiveness")):
                    v = A(t, name)
                    if v:
                        r[key] = rnd(v)
                if cycle:
                    r["cycle_ms"] = rnd(cycle)
                reps[k] = r
            else:
                mods = {}
                for name in TANK_ATTR:
                    v = A(t, name)
                    if v not in (None, 0, 0.0) and not (name.endswith("Resonance") and v == 1):
                        mods[name] = rnd(v)
                if mods:
                    r["mods"] = mods
                    if "resistanceMultiplier" in mods:   # Assault Damage Control: the active mode
                        r["active_ms"] = rnd(A(t, "duration", 0))
                        r["cooldown_ms"] = rnd(A(t, "moduleReactivationDelay", 0))
                    r["slot"] = "rig" if g.startswith("Rig ") else "module"
                    tank[k] = r
                else:
                    continue
        else:
            continue
        keep.add(k)

    # mutated drones (owner, 01.12.2026): a mutaplasmid makes a "<Size> Mutated Drone" from a drone of one size. The
    # result type has no damage of its own in the SDE, so it takes the size its source drones share; no damage type (the
    # sources mix EM, thermal, kinetic, explosive). dynamicitemattributes: mutaplasmid -> applicable types -> result type.
    for mp in load(sde, "dynamicitemattributes.*.json").values():
        for iom in mp.get("inputOutputMapping", []):
            res = str(iom.get("resultingType"))
            if res not in drones or "cls" in drones[res]:
                continue
            sizes = {drones[str(a)].get("cls") for a in iom.get("applicableTypes", []) if str(a) in drones}
            sizes.discard(None)
            if len(sizes) == 1:
                drones[res]["cls"] = sizes.pop()
                drones[res]["mutated"] = True

    # one name can belong to several types: keep a fixed priority (what a log line most likely
    # means), then the lowest typeID, so every build gives the same map
    prio = {}
    for rank, table in enumerate((ships, weapons, drones, ewar, reps, charges, tank, dmgmods)):
        for k in table:
            prio.setdefault(k, rank)
    names, collisions = {}, {}
    for k in sorted(keep, key=lambda x: (prio.get(x, 9), int(x))):
        for lang in LANGS:
            n = types[k]["typeName"].get(lang)
            if not n:
                continue
            if n in names and names[n] != int(k):
                collisions.setdefault(n, {names[n]}).add(int(k))
            names.setdefault(n, int(k))

    fallback = [
        ["Wreck", "wreck"], ["Energy Neutralizer", "neut"], ["Energy Nosferatu", "nos"],
        ["Warp Scrambler", "scram"], ["Warp Disruptor", "point"], ["Stasis Webifier", "web"],
        ["Stasis Grappler", "grapple"], ["ECM", "ecm"], ["Sensor Dampener", "damp"],
        ["Tracking Disruptor", "weapon_disruptor"], ["Guidance Disruptor", "weapon_disruptor"],
        ["Target Painter", "painter"], ["Remote Armor Repairer", "remote_armor"],
        ["Remote Shield Booster", "remote_shield"], ["Remote Hull Repairer", "remote_hull"],
        ["Entropic Disintegrator", "turret"], ["Blaster", "turret"], ["Railgun", "turret"],
        ["AutoCannon", "turret"], ["Artillery", "turret"], ["Laser", "turret"], ["Launcher", "launcher"],
    ]


    # --- skills and implants (owner, 28.11.2026: real skills from ESI) ---
    byname = {t["typeName"].get("en-us"): int(k) for k, t in types.items() if isinstance(t.get("typeName"), dict) and gcat.get(t["groupID"]) == 16}
    unresolved = set()
    for r in ships.values():
        for b in r.get("dmgBonus", []):
            n = b.pop("skn", None)
            if n:
                if n in byname:
                    b["sk"] = byname[n]
                else:
                    unresolved.add(n)
    def reqs(t):
        return [int(A(t, "requiredSkill%d" % i)) for i in range(1, 7) if A(t, "requiredSkill%d" % i)]
    for table in (weapons, charges, drones):
        for k, r in table.items():
            rq = reqs(types[k])
            if rq:
                r["req"] = rq
    # the modifiers that change a weapon's damage / cycle, a missile's damage, a drone's damage: from the SDE effects
    # (modifierInfo), and for the effects pyfa runs as code (no modifierInfo) from pyfa's eos/effects.py handlers
    effects = load(sde, "dogmaeffects.*.json")
    an = {int(k): a["name"] for k, a in attrs.items()}
    KEY = {"damageMultiplier": "dmg", "speed": "rof", "emDamage": "em", "thermalDamage": "th", "kineticDamage": "ki", "explosiveDamage": "ex"}
    py = {}
    epath = os.path.join(os.path.dirname(os.path.abspath(sde)), "eos", "effects.py")
    if os.path.exists(epath):
        src = io.open(epath, encoding="utf-8").read()
        for m in re.finditer(r'class Effect\d+\(BaseEffect\):\n    """\n    (\w+)\n(.*?)(?=\nclass Effect|\Z)', src, re.S):
            mods = []
            for h in re.finditer(r"\.(?:modules|drones)\.filtered(?:Charge|Item)Boost\(\s*lambda \w+: \w+\.(?:charge|item)\.requiresSkill\((skill|'[^']+')\),\s*'(\w+)',\s*\w+\.getModifiedItemAttr\('(\w+)'\)(\s*\*\s*\w+\.level)?", m.group(2)):
                if h.group(2) in KEY:
                    mods.append((h.group(1), KEY[h.group(2)], h.group(3), bool(h.group(4))))
            if mods:
                py[m.group(1)] = mods
    skillmods, implants = {}, {}
    for k, t in types.items():
        cat = gcat.get(t["groupID"])
        if cat not in (16, 20) or not t.get("published"):
            continue
        out = []
        for e in (tdog.get(k) or {}).get("dogmaEffects", []):
            E = effects.get(str(e["effectID"]), {})
            mi = E.get("modifierInfo") or []
            for m in mi:
                a = KEY.get(an.get(m.get("modifiedAttributeID")))
                f = m.get("func")
                if not a or f not in ("LocationRequiredSkillModifier", "OwnerRequiredSkillModifier", "LocationGroupModifier"):
                    continue
                v = t["_a"].get(m.get("modifyingAttributeID"))
                if v in (None, 0) or m.get("operation") not in (4, 6):
                    continue
                o = {"a": a, "v": rnd(v, 4), "op": "%" if m["operation"] == 6 else "x"}
                if f == "LocationGroupModifier":
                    o["g"] = gname.get(m.get("groupID"), "?")
                else:
                    o["sk"] = int(m.get("skillTypeID") or 0)
                out.append(o)
            if not mi:
                for who, a, src_attr, per_level in py.get(E.get("effectName"), []):
                    v = t["_a"].get(aid.get(src_attr))
                    if v in (None, 0):
                        continue
                    o = {"a": a, "v": rnd(v, 4), "op": "%"}
                    if who == "skill":
                        o["sk"] = int(k)
                    else:
                        o["sk"] = byname.get(who.strip("'"), 0)
                    out.append(o)
        if not out:
            continue
        # the 4 missile damage types alike: one "mdmg"
        for key in {(o.get("sk"), o.get("g"), o["v"], o["op"]) for o in out}:
            same = [o for o in out if (o.get("sk"), o.get("g"), o["v"], o["op"]) == key and o["a"] in ("em", "th", "ki", "ex")]
            if len(same) == 4:
                for o in same[1:]:
                    out.remove(o)
                same[0]["a"] = "mdmg"
        if cat == 16:
            skillmods[k] = {"n": t["typeName"].get("en-us", ""), "mods": out}   # v per skill level
        else:
            implants[k] = {"n": t["typeName"].get("en-us", ""), "mods": out}
    if unresolved:
        print("trait skills not found:", sorted(unresolved))
    db = {
        "meta": {
            "source": "EVE static data (CCP), FSD dump",
            "client_build": md.get("client_build"),
            "dump_time": time.strftime("%Y-%m-%d", time.gmtime(md.get("dump_time", 0))),
            "built": time.strftime("%Y-%m-%d"),
            "counts": {"ships": len(ships), "weapons": len(weapons), "charges": len(charges), "drones": len(drones),
                       "ewar": len(ewar), "reps": len(reps), "tank": len(tank), "dmgmods": len(dmgmods), "names": len(names)},
            "limits": [
                "Values are base values: no skills, no implants, no heat, no fit bonuses.",
                "Ship resists 'res' are hull base. 'resBonus' = hull bonus to all resists of a layer from the traits, "
                "skills at V (role bonus as is, per-level x5); mode bonuses and misc penalties are not included.",
                "'hpBonus' = % to the HP that armor plates ('plate') and shield extenders ('ext') add (traits); "
                "the extra Reinforced Bulkhead bonus is not included.",
                "Turret damage type is a set of possible types: the log has no ammo name.",
                "'tank' also holds the capacitor modules and rigs: capacitorBonus (GJ), capacitorCapacityMultiplier, "
                "capacitorRechargeRateMultiplier, capRechargeBonus (%), capacitorCapacityBonus (%); 'capBonus' on a ship = "
                "its capacitor traits, skills at V (T3 subsystem GJ bonuses are not included).",
                "Do not use DB amounts as the nominal for cap-empty checks: compare with the largest amount seen in the fight.",
                "'dmgBonus' on a ship = its weapon damage / rate of fire traits, skills at V: s (dmg|rof), p (%), w (weapon "
                "phrases as the traits name them: 'heavy assault missile', 'medium hybrid turret', 'drone', 'missile'), t (damage "
                "types, when the bonus is for some only). 'cls' on weapons / charges / drones = the class those phrases name. "
                "'dmgmods' = damage modules and rigs: for (missile, projectile, energy, hybrid, precursor, drone), dmg (damage "
                "multiplier), rof (rate of fire multiplier), drone (% drone damage).",
                "'req' on weapons / charges / drones = the skills they require (direct, as dogma matches them). 'skillmods' "
                "(by skill typeID, v per level) and 'implants' (by typeID, v as is): modifiers a (dmg: damageMultiplier, rof: "
                "speed, em/th/ki/ex or mdmg (all 4): charge damage), op (% or x), on the items that require sk, or of group g. "
                "'dmgBonus' p = at V; pl = per level of the skill sk (role bonuses: p only).",
                "Rebuild after each expansion. Input must be the Phobos-style FSD JSON dump (fsd_built/*.json, "
                "typeName['en-us']); CCP's official SDE uses another layout and needs an input adapter.",
                "Name collisions: priority ships > weapons > drones > ewar > reps > charges > tank, then lowest typeID.",
            ],
            "name_collisions": len(collisions),
            "missing_attributes": sorted(missing),
        },
        "dmgTypes": list(DT),
        "ships": ships, "weapons": weapons, "charges": charges, "drones": drones,
        "ewar": ewar, "reps": reps, "tank": tank, "dmgmods": dmgmods, "skillmods": skillmods, "implants": implants,
        "names": names, "fallback": fallback,
    }
    os.makedirs(os.path.dirname(os.path.abspath(out_file)), exist_ok=True)
    with open(out_file, "w", encoding="utf-8") as h:
        json.dump(db, h, ensure_ascii=False, separators=(",", ":"), sort_keys=True)
    print("written", out_file, os.path.getsize(out_file), "bytes in", round(time.time() - t0, 1), "s")
    for n, ids in sorted(collisions.items())[:30]:
        print("collision:", n, sorted(ids), "->", names[n])
    print(json.dumps(db["meta"], ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
