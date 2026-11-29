using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TheNorns
{
    // Raw damage of my weapons from the pasted fit (owner, 28.11.2026): the damage before the target's resists, with the
    // pilot's skills and implants from ESI (EsiPilot), else all skills at V and no implants; no boosters, no heat. Everything comes from pvp_db.json (the SDE): the weapon's and the
    // charge's class, the ship's damage / rate of fire traits (dmgBonus), the damage modules and rigs (dmgmods). No ship
    // or weapon name is in this code: it works for any fit.
    // The log's damage is after the target's resists and after application, so log / raw = (1 - resist) x application:
    // Applied % in the recap, and the target's resists ("≈") from single-type sources.
    sealed class RawWeapon
    {
        public string Name;          // the row's name: the fit's launcher / turret, or the drone
        public bool Drone, Missile;
        public int Count = 1;        // weapons of this name in the fit (drones: 1, one hit per log line)
        public double Cycle;         // s, one weapon
        public double[] Alpha = new double[4];   // one weapon's volley, em th ki ex
        public bool Spool;           // an entropic disintegrator: counted at its full spool
        public double AlphaSum { get { return Alpha.Sum(); } }
        public double Dps { get { return Cycle > 0 ? AlphaSum * Count / Cycle : 0; } }
        public int SingleType { get { int k = -1, n = 0; for (int i = 0; i < 4; i++) if (Alpha[i] > 0) { k = i; n++; } return n == 1 ? k : -1; } }
    }

    // a pilot's skills and implants (ESI); Levels null = every skill at V, no implants
    sealed class PilotSkills
    {
        public Dictionary<int, int> Levels;
        public List<int> Implants = new List<int>();
        public string Key { get { return Levels == null ? "V" : string.Join(",", Levels.OrderBy(x => x.Key).Select(x => x.Key + ":" + x.Value)) + "|" + string.Join(",", Implants.OrderBy(x => x)); } }
        public int Level(int skill) { int l; return Levels == null ? 5 : Levels.TryGetValue(skill, out l) ? l : 0; }
        public static readonly PilotSkills AllV = new PilotSkills();
    }

    static class PvpDamage
    {
        // the skills' and implants' modifiers on an item (pvp_db.json "skillmods" / "implants"): those for the skills the
        // item requires ("req"), or for its group. kinds: "dmg" / "rof" on a weapon or drone, "mdmg" / em th ki ex on a
        // missile charge. Skills: v x level; implants: v. No stacking penalty for skills and implants
        static double[] SkillFactors(PilotSkills ps, Dictionary<string, object> item, bool charge, out double rof)
        {
            var f = new double[] { 1, 1, 1, 1 }; rof = 1; double r = 1;
            var d = PvpDb.Get();
            if (d == null || item == null) return f;
            var req = new HashSet<int>(L(item.ContainsKey("req") ? item["req"] : null).Select(x => Convert.ToInt32(x, CultureInfo.InvariantCulture)));
            string grp = S(item, "g");
            Action<object, double> apply = (modsObj, scale) =>
            {
                foreach (var o in L(modsObj))
                {
                    var m = o as Dictionary<string, object>;
                    if (m == null || S(m, "op") != "%") continue;
                    bool hit = m.ContainsKey("sk") ? req.Contains(Convert.ToInt32(m["sk"], CultureInfo.InvariantCulture)) : m.ContainsKey("g") && S(m, "g") == grp;
                    if (!hit) continue;
                    double v = 1 + PvpDb.Num(m, "v") * scale / 100;
                    string a = S(m, "a");
                    if (charge)
                    {
                        int k = Array.IndexOf(new[] { "em", "th", "ki", "ex" }, a);
                        if (a == "mdmg") for (int i = 0; i < 4; i++) f[i] *= v;
                        else if (k >= 0) f[k] *= v;
                    }
                    else if (a == "dmg") for (int i = 0; i < 4; i++) f[i] *= v;
                    else if (a == "rof") r *= v;
                }
            };
            var sm = d.ContainsKey("skillmods") ? d["skillmods"] as Dictionary<string, object> : null;
            if (sm != null)
                foreach (var kv in sm)
                {
                    int lv = ps.Level(int.Parse(kv.Key, CultureInfo.InvariantCulture));
                    if (lv > 0) apply((kv.Value as Dictionary<string, object>)["mods"], lv);
                }
            var im = d.ContainsKey("implants") ? d["implants"] as Dictionary<string, object> : null;
            if (im != null)
                foreach (var id in ps.Implants)
                {
                    object rec;
                    if (im.TryGetValue(id.ToString(CultureInfo.InvariantCulture), out rec)) apply((rec as Dictionary<string, object>)["mods"], 1);
                }
            rof = r;
            return f;
        }

        static List<object> L(object v)
        {
            var a = v as object[]; if (a != null) return a.ToList();
            var l = v as System.Collections.ArrayList; if (l != null) return l.Cast<object>().ToList();
            return new List<object>();
        }
        static string S(Dictionary<string, object> r, string k) { object v; return r != null && r.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null; }

        // a trait phrase ("heavy assault missile", "medium hybrid turret", "missile", "drone", "xl cruise") names a class
        static bool Names(string phrase, string cls, bool drone, bool missile)
        {
            if (string.IsNullOrEmpty(phrase) || string.IsNullOrEmpty(cls)) return false;
            if (drone)
                return phrase == "drone" || phrase == cls + " drone" || phrase == cls + " combat drone";
            if (phrase == "missile") return missile;
            if (phrase == "turret") return cls.EndsWith(" turret", StringComparison.Ordinal);
            return cls == phrase || cls.StartsWith(phrase + " ", StringComparison.Ordinal);
        }

        // the ship's traits for a class: stat dmg -> a multiplier per type; rof -> a cycle multiplier
        static void ShipBonus(PilotSkills ps, Dictionary<string, object> ship, string stat, string cls, bool drone, bool missile, double[] perType, ref double rof)
        {
            if (ship == null || !ship.ContainsKey("dmgBonus")) return;
            foreach (var o in L(ship["dmgBonus"]))
            {
                var b = o as Dictionary<string, object>;
                if (b == null || S(b, "s") != stat) continue;
                if (!L(b["w"]).Any(w => Names(Convert.ToString(w), cls, drone, missile))) continue;
                double p = (b.ContainsKey("sk") && b.ContainsKey("pl") ? PvpDb.Num(b, "pl") * ps.Level(Convert.ToInt32(b["sk"], CultureInfo.InvariantCulture)) : PvpDb.Num(b, "p")) / 100;
                if (stat == "rof") { rof *= Math.Max(0.05, 1 - p); continue; }
                var types = b.ContainsKey("t") ? L(b["t"]).Select(x => Convert.ToString(x)).ToList() : null;
                string[] keys = { "em", "th", "ki", "ex" };
                for (int k = 0; k < 4; k++) if (types == null || types.Contains(keys[k])) perType[k] *= 1 + p;
            }
        }

        // the fit's damage modules and rigs for a family: damage and cycle multipliers, with the stacking penalty
        static void Mods(FitInput fit, string family, out double dmg, out double rof)
        {
            var d = new List<double>(); var r = new List<double>();
            foreach (var l in fit.Lines)
            {
                if (l.Offline || l.Stack) continue;
                string t; var m = PvpDb.Find(l.Name, out t);
                if (t != "dmgmods" || m == null || S(m, "for") != family) continue;
                for (int i = 0; i < Math.Max(1, l.Count); i++)
                {
                    if (family == "drone") { if (m.ContainsKey("drone")) d.Add(1 + PvpDb.Num(m, "drone") / 100); }
                    else if (m.ContainsKey("dmg")) d.Add(PvpDb.Num(m, "dmg"));
                    if (m.ContainsKey("rof")) r.Add(PvpDb.Num(m, "rof"));
                }
            }
            dmg = PvpFit.Penalized(d); rof = PvpFit.Penalized(r);
        }

        static string Family(Dictionary<string, object> w)
        {
            string kind = S(w, "kind"), cls = S(w, "cls") ?? "";
            if (kind == "launcher") return "missile";
            if (kind == "vorton") return "vorton";
            if (cls.Contains("entropic")) return "precursor";
            foreach (var f in new[] { "energy", "hybrid", "projectile" }) if (cls.Contains(" " + f + " ")) return f;
            return null;
        }

        static readonly Dictionary<string, RawWeapon> cache = new Dictionary<string, RawWeapon>(StringComparer.OrdinalIgnoreCase);
        static string cacheFit;

        // the raw weapon for a log line's weapon name (a turret or vorton by its module, a missile by its charge, a drone
        // by itself); null: no fit, not my fit's weapon, a turret with no charge in the fit ("Module, Charge"), a smartbomb
        public static RawWeapon For(string fitText, string logWeapon, PilotSkills ps = null)
        {
            if (string.IsNullOrWhiteSpace(fitText) || string.IsNullOrEmpty(logWeapon) || !PvpDb.Loaded) return null;
            ps = ps ?? PilotSkills.AllV;
            string ck = fitText + "\n" + ps.Key;
            if (cacheFit != ck) { cacheFit = ck; cache.Clear(); }
            RawWeapon r;
            if (cache.TryGetValue(logWeapon, out r)) return r;
            try { r = Calc(PvpFit.Parse(fitText), logWeapon, ps); } catch { r = null; }
            cache[logWeapon] = r;
            return r;
        }

        static RawWeapon Calc(FitInput fit, string logWeapon, PilotSkills ps)
        {
            string st; var ship = PvpDb.Find(fit.Ship, out st);
            if (st != "ships") ship = null;
            string table; var rec = PvpDb.Find(logWeapon, out table);
            if (rec == null) return null;
            if (table == "drones")
            {
                var dd = PvpDb.Nums(rec.ContainsKey("dmg") ? rec["dmg"] : null);
                if (dd == null || !rec.ContainsKey("rof_ms")) return null;
                string cls = S(rec, "cls") ?? "light";
                var raw = new RawWeapon { Name = logWeapon, Drone = true, Cycle = PvpDb.Num(rec, "rof_ms") / 1000 };
                double sr; var sf = SkillFactors(ps, rec, false, out sr);
                double m = PvpDb.Num(rec, "mult", 1) * sf[0];
                double md, mr; Mods(fit, "drone", out md, out mr);
                var per = new double[] { 1, 1, 1, 1 }; double unused = 1;
                ShipBonus(ps, ship, "dmg", cls, true, false, per, ref unused);
                for (int k = 0; k < 4 && k < dd.Length; k++) raw.Alpha[k] = dd[k] * m * md * per[k];
                return raw;
            }
            Dictionary<string, object> weapon = null, charge = null; string wname = null; int count = 0;
            if (table == "weapons") { weapon = rec; wname = logWeapon; }
            else if (table == "charges")
            {
                charge = rec;
                string g = S(rec, "g");
                foreach (var l in fit.Lines)
                {
                    if (l.Offline || l.Stack) continue;
                    string t; var w = PvpDb.Find(l.Name, out t);
                    if (t == "weapons" && w != null && w.ContainsKey("chargeGroups") && L(w["chargeGroups"]).Any(x => string.Equals(Convert.ToString(x), g, StringComparison.OrdinalIgnoreCase)))
                    { weapon = w; wname = l.Name; break; }
                }
            }
            if (weapon == null) return null;
            foreach (var l in fit.Lines)
                if (!l.Offline && !l.Stack && string.Equals(l.Name, wname, StringComparison.OrdinalIgnoreCase))
                {
                    count += Math.Max(1, l.Count);
                    if (charge == null && !string.IsNullOrEmpty(l.Charge)) { string ct; var c = PvpDb.Find(l.Charge, out ct); if (ct == "charges") charge = c; }
                }
            if (count == 0 || charge == null) return null;   // not in the fit, or a turret with no loaded charge
            string fam = Family(weapon), wcls = S(weapon, "cls"), ccls = S(charge, "cls");
            if (fam == null || !weapon.ContainsKey("rof_ms")) return null;
            var cd = PvpDb.Nums(charge.ContainsKey("dmg") ? charge["dmg"] : null);
            if (cd == null) return null;
            bool missile = fam == "missile";
            // skills and implants: the weapon's damage multiplier and cycle; a missile's damage on the charge
            double wrof, crof; var wf = SkillFactors(ps, weapon, false, out wrof); var cf = SkillFactors(ps, charge, true, out crof);
            double cyc = PvpDb.Num(weapon, "rof_ms") / 1000 * wrof, mult = missile ? 1 : PvpDb.Num(weapon, "mult", 1) * wf[0];
            double mdmg, mrof; Mods(fit, fam, out mdmg, out mrof);
            cyc *= mrof;
            var perT = new double[] { 1, 1, 1, 1 }; double shipRof = 1, xr = 1;
            // missiles: the damage traits name the charge, the rate of fire traits the launcher
            ShipBonus(ps, ship, "dmg", missile ? (ccls ?? wcls) : wcls, false, missile, perT, ref xr);
            if (missile && ccls != wcls) { var p2 = new double[] { 1, 1, 1, 1 }; ShipBonus(ps, ship, "dmg", wcls, false, true, p2, ref xr); for (int k = 0; k < 4; k++) perT[k] = Math.Max(perT[k], p2[k]); }
            ShipBonus(ps, ship, "rof", wcls, false, missile, new double[4], ref shipRof);
            cyc *= shipRof;
            var raw2 = new RawWeapon { Name = wname, Missile = missile, Count = count, Cycle = cyc };
            double spool = 1;
            if (weapon.ContainsKey("spool")) { var sp = weapon["spool"] as Dictionary<string, object>; spool = 1 + PvpDb.Num(sp, "max"); raw2.Spool = true; }
            for (int k = 0; k < 4 && k < cd.Length; k++) raw2.Alpha[k] = cd[k] * mult * (missile ? cf[k] : 1) * mdmg * perT[k] * spool;
            return raw2;
        }

        // the turret / drone hit quality as a damage multiplier (the client's bands; Wrecks x3)
        public static double QualityFactor(string q)
        {
            switch (q)
            {
                case "Wrecks": return 3.0;
                case "Smashes": return 1.35;
                case "Penetrates": return 1.15;
                case "Hits": return 0.95;
                case "Glances Off": return 0.75;
                case "Grazes": return 0.55;
                default: return 1;
            }
        }
    }
}
