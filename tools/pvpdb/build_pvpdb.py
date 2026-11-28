"""Build The Norns PvP database (pvp_db.json) from EVE static data (SDE, FSD JSON dump).

Usage:
    python -I build_pvpdb.py <sde_dir> <out_file>

<sde_dir> holds fsd_built/*.json (types, groups, categories, typedogma, dogmaattributes,
metagroups) and phobos/metadata.0.json. The data is CCP's; no code of any third-party
tool is used here. Only published types of the needed categories and only the needed
attributes go into the output.

Output layout (all records are keyed by typeID as a string):
    meta      source build, dump time, counts, limits
    ships     hull: group, race, meta, sig, speed, cap, hp [shield, armor, hull],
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
    tank      modules and rigs that change resists or HP (for the fit paste)
    names     name -> typeID for every SDE language (only the types above)
    fallback  group keyword -> kind, for names that are not in the DB (mutated, NPC)
"""
import glob
import json
import os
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
    hp_bonus = {}   # % to the HP of armor plates ("plate") and shield extenders ("ext"), mostly battleship role bonuses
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
                    for b in block.get("bonuses", []):
                        text = re.sub(r"<[^>]+>", "", b.get("text", "")).strip()
                        m = layers_re.search(text)
                        if b.get("number") and "while" not in text and re.match(r"bonus to (Armor Plate|Shield Extender|Armor Plates and Shield Extenders)( hitpoints)?$", text, re.I):
                            pct = float(b["number"].rstrip("%")) * (5 if sec == "skills" else 1)
                            hpb = hp_bonus.setdefault(str(t["typeID"]), {})
                            for word, key in (("armor plate", "plate"), ("shield extender", "ext")):
                                if word in text.lower():
                                    hpb[key] = round(hpb.get(key, 0) + pct, 2)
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

    ships, weapons, charges, drones, ewar, reps, tank = {}, {}, {}, {}, {}, {}, {}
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
                 "explosiveDamageResistanceBonus", "armorHPBonusAdd", "capacityBonus", "armorHPMultiplier",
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
            r["hp"] = [rnd(A(t, "shieldCapacity", 0)), rnd(A(t, "armorHP", 0)), rnd(A(t, "hp", 0))]
            r["res"] = {l: res(t, l) for l in ("sh", "ar", "hu")}
            if k in hull_bonus:
                r["resBonus"] = hull_bonus[k]  # % to all resists of a layer, skills at V, not stacking penalized
            if k in hp_bonus:
                r["hpBonus"] = hp_bonus[k]  # % to the HP that plates / extenders add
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

    # one name can belong to several types: keep a fixed priority (what a log line most likely
    # means), then the lowest typeID, so every build gives the same map
    prio = {}
    for rank, table in enumerate((ships, weapons, drones, ewar, reps, charges, tank)):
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

    db = {
        "meta": {
            "source": "EVE static data (CCP), FSD dump",
            "client_build": md.get("client_build"),
            "dump_time": time.strftime("%Y-%m-%d", time.gmtime(md.get("dump_time", 0))),
            "built": time.strftime("%Y-%m-%d"),
            "counts": {"ships": len(ships), "weapons": len(weapons), "charges": len(charges), "drones": len(drones),
                       "ewar": len(ewar), "reps": len(reps), "tank": len(tank), "names": len(names)},
            "limits": [
                "Values are base values: no skills, no implants, no heat, no fit bonuses.",
                "Ship resists 'res' are hull base. 'resBonus' = hull bonus to all resists of a layer from the traits, "
                "skills at V (role bonus as is, per-level x5); mode bonuses and misc penalties are not included.",
                "'hpBonus' = % to the HP that armor plates ('plate') and shield extenders ('ext') add (traits); "
                "the extra Reinforced Bulkhead bonus is not included.",
                "Turret damage type is a set of possible types: the log has no ammo name.",
                "Do not use DB amounts as the nominal for cap-empty checks: compare with the largest amount seen in the fight.",
                "Rebuild after each expansion. Input must be the Phobos-style FSD JSON dump (fsd_built/*.json, "
                "typeName['en-us']); CCP's official SDE uses another layout and needs an input adapter.",
                "Name collisions: priority ships > weapons > drones > ewar > reps > charges > tank, then lowest typeID.",
            ],
            "name_collisions": len(collisions),
            "missing_attributes": sorted(missing),
        },
        "dmgTypes": list(DT),
        "ships": ships, "weapons": weapons, "charges": charges, "drones": drones,
        "ewar": ewar, "reps": reps, "tank": tank,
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
