"""Check pvp_db.json against known names and against real gamelogs.

Usage:
    python -I check_pvpdb.py <pvp_db.json> [<gamelogs_dir>]
"""
import glob
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")
DB = json.load(open(sys.argv[1], encoding="utf-8"))
TABLES = ("ships", "weapons", "charges", "drones", "ewar", "reps", "tank")


def find(name):
    tid = DB["names"].get(name)
    if tid is not None:
        for t in TABLES:
            r = DB[t].get(str(tid))
            if r:
                return t, r
    for key, kind in DB["fallback"]:
        if key.lower() in name.lower():
            return "fallback", {"kind": kind}
    return None, None


def show(name):
    t, r = find(name)
    if r is None:
        return "%-45s UNRESOLVED" % name
    info = {k: r[k] for k in ("g", "kind", "types", "dmg", "spool", "res", "amount", "drain", "strength") if k in r}
    return "%-45s %-8s %s" % (name, t, json.dumps(info, ensure_ascii=False))


EXPECT = ["Kikimora", "Sabre", "Oneiros", "Deimos", "Wolf", "Gnosis", "Ibis", "Typhoon",
          "125mm Gatling AutoCannon II", "Light Entropic Disintegrator II", "Heavy Electron Blaster II",
          "Heavy Neutron Blaster II", "200mm AutoCannon II", "150mm Light AutoCannon I",
          "Vespa II", "Infiltrator II", "Hobgoblin II",
          "Small Gremlin Compact Energy Neutralizer", "Medium Infectious Scoped Energy Neutralizer",
          "Heavy Infectious Scoped Energy Neutralizer", "Small Ghoul Compact Energy Nosferatu", "Warp Scrambler II",
          "Medium Remote Armor Repairer II", "Large Remote Armor Repairer II",
          "Caldari Rookie ship Wreck", "Scourge Heavy Missile", "Heavy Missile Launcher II"]
print("== expected names")
for n in EXPECT:
    print(show(n))

if len(sys.argv) > 2:
    hit = re.compile(r"\(combat\) .*?\d+ (?:to|from) (.+?)\[[^\]]*\]\((.+?)\) - (.+?) - ")
    ew = re.compile(r"\(combat\) .*?(?:energy neutralized|energy drained (?:from|to)|remote \w+ (?:repaired|boosted) (?:by|to)) (.+?) <[^>]*>\((.+?)\) - (.+?)$")
    seen = {}
    for f in glob.glob(os.path.join(sys.argv[2], "*.txt")):
        for line in open(f, encoding="utf-8", errors="replace"):
            line = re.sub(r"<(?:color|font|b|/b|/font|/color)[^>]*>", "", line).replace("&lt;", "<").replace("&gt;", ">").strip()
            m = hit.search(line) or ew.search(line)
            if m:
                for n in (m.group(2), m.group(3)):
                    seen[n] = seen.get(n, 0) + 1
    print("\n== names in gamelogs:", len(seen))
    bad = [n for n in seen if find(n)[1] is None]
    print("unresolved:", len(bad))
    for n in sorted(bad, key=lambda x: -seen[x])[:40]:
        print("  %5d  %s" % (seen[n], n))
