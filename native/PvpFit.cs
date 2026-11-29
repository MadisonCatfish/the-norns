// PvpFit.cs - PvP mode: the player's own ship from a pasted fit (EFT text) and its resists and HP.
// The data comes from pvp_db.json (tools/pvpdb/build_pvpdb.py, EVE static data), embedded as
// TheNorns.pvp_db.json and loaded only when it is needed (PvpDb.Get).
//
// The calculation is our own simplified one (owner, 28.11.2026), not a full dogma engine:
//   resonance r = 1 - resist
//   r = hull base r                                  (db ships.res)
//     x (1 - hull bonus)                             (db ships.resBonus: traits, skills at V; no penalty)
//     x Damage Control resonance                     (no stacking penalty)
//     x every resist module and rig, stacking penalized per layer and damage type:
//         strongest first, effect_i = effect x exp(-(i / 2.67)^2)
//       a module's bonus x 1.25 for the passive modules boosted by the compensation skills
//       (Shield Resistance Amplifier, Armor Coating, Energized Armor Membrane) at level V
//   HP: shield (hull + extenders) x 1.25 (Shield Management V) x shield rigs,
//       armor (hull + plates) x 1.25 (Hull Upgrades V) x armor rigs,
//       plates and extenders x the hull bonus to their HP (db ships.hpBonus, e.g. battleships +50 % / +100 %),
//       hull x 1.25 (Mechanics V) x hull rigs x bulkheads (stacking penalized); HP rigs not penalized
// Not counted: other skills, implants, boosters, fleet boosts, heat, T3 subsystems, mode bonuses,
// scripts of the flex hardeners, the Reactive Armor Hardener's shifting (it stays at its start profile),
// the extra Reinforced Bulkhead bonus of some hulls, hull bonuses to module strength (e.g. Damnation, Vulture),
// the rolled values of mutated (abyssal) modules: the base module is used.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace TheNorns
{
    // pvp_db.json, loaded once on first use
    static class PvpDb
    {
        static Dictionary<string, object> db;
        static readonly object gate = new object();
        public static string PathOverride;   // the self-test may read a file instead of the embedded copy

        public static Dictionary<string, object> Get()
        {
            lock (gate)
            {
                if (db != null) return db;
                string json;
                if (PathOverride != null) json = File.ReadAllText(PathOverride, Encoding.UTF8);
                else
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.pvp_db.json"))
                    {
                        if (s == null) return null;
                        using (var r = new StreamReader(s, Encoding.UTF8)) json = r.ReadToEnd();
                    }
                db = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>;
                return db;
            }
        }

        // PvP mode's HUD: the database is read once off the UI thread (1.7 MB of JSON); the HUD waits for Loaded
        public static bool Loaded { get { return db != null; } }
        public static bool Failed;   // the load ended with no database (missing from the build, or not JSON)
        static bool loading;
        public static void BeginLoad()
        {
            if (db != null || loading) return;
            loading = true;
            Action load = () => { try { Get(); } catch { } Failed = db == null; };
            if (DpsForm.SelfTesting) { load(); return; }
            new System.Threading.Thread(() => load()) { IsBackground = true }.Start();
        }

        static readonly string[] Tables = { "ships", "weapons", "drones", "ewar", "reps", "charges", "tank", "dmgmods" };

        // the record of a name (any client language): its table and its fields, or null
        public static Dictionary<string, object> Find(string name, out string table)
        {
            table = null;
            var d = Get();
            if (d == null || string.IsNullOrEmpty(name)) return null;
            var names = d["names"] as Dictionary<string, object>;
            object id;
            if (!names.TryGetValue(name.Trim(), out id)) return null;
            string key = Convert.ToString(id, CultureInfo.InvariantCulture);
            foreach (var t in Tables)
            {
                var tab = d[t] as Dictionary<string, object>;
                object rec;
                if (tab != null && tab.TryGetValue(key, out rec)) { table = t; return rec as Dictionary<string, object>; }
            }
            return null;
        }

        // a name's typeID (any client language), 0: unknown
        public static int IdOf(string name)
        {
            var d = Get();
            object id;
            if (d == null || string.IsNullOrEmpty(name) || !(d["names"] as Dictionary<string, object>).TryGetValue(name.Trim(), out id)) return 0;
            return Convert.ToInt32(id, CultureInfo.InvariantCulture);
        }
        // a ship's English name by its typeID, null: not in the database
        public static string NameOf(int typeId)
        {
            var d = Get();
            object rec;
            var ships = d == null ? null : d["ships"] as Dictionary<string, object>;
            if (ships == null || !ships.TryGetValue(typeId.ToString(CultureInfo.InvariantCulture), out rec)) return null;
            return Convert.ToString((rec as Dictionary<string, object>)["n"]);
        }

        public static double Num(Dictionary<string, object> rec, string key, double fallback = 0)
        {
            object v;
            return rec != null && rec.TryGetValue(key, out v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback;
        }

        public static double[] Nums(object v)
        {
            var a = v as object[];
            if (a == null) { var l = v as System.Collections.ArrayList; if (l != null) a = l.ToArray(); }
            return a == null ? null : a.Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToArray();
        }
    }

    sealed class FitLine
    {
        public string Name, Charge;
        public int Count = 1;
        public bool Offline;
        public bool Stack;   // "Name xN": drones, fighters, cargo, implants - never a fitted module
    }

    sealed class FitInput
    {
        public string Ship, Title;
        public readonly List<FitLine> Lines = new List<FitLine>();
    }

    sealed class FitResult
    {
        public string Ship, ShipGroup, ShipRace, Title;
        public bool ShipFound;
        public readonly double[][] Resist = { new double[4], new double[4], new double[4] };   // shield, armor, hull; em, th, ki, ex in %, exact
        public readonly int[][] ResistShown = { new int[4], new int[4], new int[4] };          // as the client shows it (see Shown)
        public readonly double[] Hp = new double[3];      // exact; the client shows it rounded down
        public readonly double[] Ehp = new double[3];     // uniform damage, from the exact HP (as the client)
        public double EhpTotal;                           // exact; the client shows it rounded down (EhpShown)
        public long EhpShown { get { return (long)Math.Floor(EhpTotal + 1e-9); } }
        public bool DcActive;                             // calculated with the Assault Damage Control active
        public bool HasActiveDc;                          // the fit has an Assault Damage Control (Calc(fit, true) gives its active state)
        public double DcActiveMs, DcCooldownMs;
        public readonly List<string> Used = new List<string>();      // modules that change the tank
        public readonly List<string> Unknown = new List<string>();   // lines not in the database (no tank effect known)
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Offline = new List<string>();   // fitted /OFFLINE: not counted
        public bool T3;                                               // a T3 subsystem in the fit: not counted
        public double CapMax, CapTauMs;                               // capacitor: capacity (GJ) and recharge time (ms), skills at V
    }

    static class PvpFit
    {
        static readonly string[] DmgWords = { "Em", "Thermal", "Kinetic", "Explosive" };
        static readonly string[] Layers = { "shield", "armor", "hull" };
        static readonly string[] LayerKeys = { "sh", "ar", "hu" };
        static readonly HashSet<string> ShieldGroups = new HashSet<string> { "Shield Hardener", "Shield Resistance Amplifier", "Flex Shield Hardener", "Rig Shield" };
        static readonly HashSet<string> ArmorGroups = new HashSet<string> { "Armor Hardener", "Armor Coating", "Energized Armor Membrane", "Flex Armor Hardener", "Rig Armor" };
        static readonly HashSet<string> SkillBoosted = new HashSet<string> { "Shield Resistance Amplifier", "Armor Coating", "Energized Armor Membrane" };
        const double SkillV = 1.25;   // +5 % per level, level V

        // EFT: "[Ship, Fit name]", then one module per line ("Name, Charge", "Name /OFFLINE",
        // "[Empty Low slot]"), drones and cargo as "Name x5"; blank lines between the racks
        public static FitInput Parse(string text)
        {
            var fit = new FitInput();
            if (string.IsNullOrWhiteSpace(text)) return fit;
            var head = new Regex(@"^\[\s*([^,\]]+?)\s*(?:,\s*(.*?)\s*)?\]$");
            var count = new Regex(@"^(.*\S)\s+x(\d+)$");
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var h = head.Match(line);
                if (fit.Ship == null && h.Success) { fit.Ship = h.Groups[1].Value; fit.Title = h.Groups[2].Value; continue; }
                if (line.StartsWith("[")) continue;   // [Empty High slot] and the like
                var l = new FitLine();
                if (line.EndsWith("/OFFLINE", StringComparison.OrdinalIgnoreCase)) { l.Offline = true; line = line.Substring(0, line.Length - 8).Trim(); }
                var c = count.Match(line);
                if (c.Success) { line = c.Groups[1].Value; l.Count = int.Parse(c.Groups[2].Value, CultureInfo.InvariantCulture); l.Stack = true; }
                // a mutated module from Pyfa: "Damage Control II [1]" - counted as the base module
                line = Regex.Replace(line, @"\s+\[\d+\]$", "");
                int comma = line.IndexOf(", ", StringComparison.Ordinal);
                if (comma > 0) { l.Charge = line.Substring(comma + 2).Trim(); line = line.Substring(0, comma).Trim(); }
                l.Name = line;
                fit.Lines.Add(l);
            }
            return fit;
        }

        // dcActive: the Assault Damage Control is on. Its "resistanceMultiplier" (0.25) then replaces
        // the passive bonus on every layer and type (checked against the client, 28.11.2026)
        public static FitResult Calc(FitInput fit, bool dcActive = false)
        {
            var res = new FitResult { Ship = fit.Ship, Title = fit.Title };
            string table;
            var ship = PvpDb.Find(fit.Ship, out table);
            if (ship == null || table != "ships") { res.Notes.Add("ship not found: " + fit.Ship); return res; }
            res.ShipFound = true;
            res.ShipGroup = ship["g"] as string;
            res.ShipRace = ship.ContainsKey("race") ? ship["race"] as string : "";

            // start: hull base resonance and the hull bonus
            var r = new double[3][];
            var baseRes = ship["res"] as Dictionary<string, object>;
            var bonus = ship.ContainsKey("resBonus") ? ship["resBonus"] as Dictionary<string, object> : null;
            for (int l = 0; l < 3; l++)
            {
                var b = PvpDb.Nums(baseRes[LayerKeys[l]]);
                double hb = bonus != null ? PvpDb.Num(bonus, LayerKeys[l]) : 0;
                r[l] = b.Select(x => (1 - x / 100.0) * (1 - hb / 100.0)).ToArray();
            }
            var penal = new List<double>[3, 4];
            for (int l = 0; l < 3; l++) for (int t = 0; t < 4; t++) penal[l, t] = new List<double>();
            double shAdd = 0, arAdd = 0, shMul = 1, arMul = 1, huRig = 1;
            // the capacitor (owner, 28.11.2026: MY SHIP shows it): batteries add GJ, then multipliers; none of these is
            // stacking penalized (SDE: stackable). Skills at V: Capacitor Management +25 % capacity, Capacitor Systems
            // Operation -25 % recharge time
            double capAdd = 0, capMul = 1, rechMul = 1;
            var huMul = new List<double>();

            foreach (var line in fit.Lines)
            {
                var rec = PvpDb.Find(line.Name, out table);
                if (rec == null) { res.Unknown.Add(line.Name); continue; }
                if (table != "tank") continue;   // weapons, ewar, drones and charges do not change the tank
                if (line.Stack) continue;         // a spare in the cargo, not fitted
                if (line.Offline) { res.Notes.Add("offline, not counted: " + line.Name); res.Offline.Add(line.Name); continue; }
                var g = rec["g"] as string;
                var mods = rec["mods"] as Dictionary<string, object>;
                {
                    bool used = false;
                    double adc = PvpDb.Num(mods, "resistanceMultiplier", 1);
                    if (adc != 1)
                    {
                        res.HasActiveDc = true;
                        res.DcActiveMs = PvpDb.Num(rec, "active_ms");
                        res.DcCooldownMs = PvpDb.Num(rec, "cooldown_ms");
                    }
                    bool adcOn = dcActive && adc != 1;
                    if (adcOn) res.DcActive = true;
                    // resist bonus in % (negative = stronger): the layer comes from the module group
                    int layer = ShieldGroups.Contains(g) ? 0 : ArmorGroups.Contains(g) ? 1 : -1;
                    double sf = SkillBoosted.Contains(g) ? SkillV : 1;
                    for (int t = 0; t < 4; t++)
                    {
                        double v = PvpDb.Num(mods, DmgWords[t].ToLowerInvariant() + "DamageResistanceBonus");
                        if (v != 0 && layer >= 0) { penal[layer, t].Add(1 + v * sf / 100.0); used = true; }
                        for (int l = 0; l < 3; l++)
                        {
                            double rv = adcOn ? adc : PvpDb.Num(mods, Layers[l] + DmgWords[t] + "DamageResonance", 1);
                            if (rv == 1) continue;
                            if (g == "Damage Control") r[l][t] *= rv; else penal[l, t].Add(rv);
                            used = true;
                        }
                    }
                    double cap = PvpDb.Num(mods, "capacityBonus"), plate = PvpDb.Num(mods, "armorHPBonusAdd");
                    double sm = PvpDb.Num(mods, "shieldCapacityMultiplier", 1), am = PvpDb.Num(mods, "armorHPMultiplier", 1), hm = PvpDb.Num(mods, "structureHPMultiplier", 1);
                    if (cap != 0) { shAdd += cap; used = true; }
                    if (plate != 0) { arAdd += plate; used = true; }
                    if (sm != 1) { shMul *= sm; used = true; }
                    if (am != 1) { arMul *= am; used = true; }
                    if (hm != 1) { huMul.Add(hm); used = true; }
                    // rigs: HP bonus in %, no stacking penalty
                    double shp = PvpDb.Num(mods, "shieldCapacityBonus"), ahp = PvpDb.Num(mods, "armorHpBonus"), hhp = PvpDb.Num(mods, "hullHpBonus");
                    if (shp != 0) { shMul *= 1 + shp / 100.0; used = true; }
                    if (ahp != 0) { arMul *= 1 + ahp / 100.0; used = true; }
                    if (hhp != 0) { huRig *= 1 + hhp / 100.0; used = true; }
                    double cb = PvpDb.Num(mods, "capacitorBonus"), cm = PvpDb.Num(mods, "capacitorCapacityMultiplier", 1), rm = PvpDb.Num(mods, "capacitorRechargeRateMultiplier", 1);
                    double cpct = PvpDb.Num(mods, "capacitorCapacityBonus"), rpct = PvpDb.Num(mods, "capRechargeBonus");
                    capAdd += cb; capMul *= cm * (1 + cpct / 100.0); rechMul *= rm * (1 + rpct / 100.0);
                    if (used) res.Used.Add(line.Name);
                }
            }

            for (int l = 0; l < 3; l++)
                for (int t = 0; t < 4; t++)
                {
                    r[l][t] *= Penalized(penal[l, t]);
                    res.Resist[l][t] = Math.Round((1 - r[l][t]) * 100, 1);
                    res.ResistShown[l][t] = Shown(r[l][t]);
                }
            // hull bonus to the HP that plates and extenders add (battleship role bonus and the like)
            var hpb = ship.ContainsKey("hpBonus") ? ship["hpBonus"] as Dictionary<string, object> : null;
            if (hpb != null) { shAdd *= 1 + PvpDb.Num(hpb, "ext") / 100.0; arAdd *= 1 + PvpDb.Num(hpb, "plate") / 100.0; }
            res.Hp[0] = (HpOf(ship, 0) + shAdd) * SkillV * shMul;
            res.Hp[1] = (HpOf(ship, 1) + arAdd) * SkillV * arMul;
            res.Hp[2] = HpOf(ship, 2) * SkillV * huRig * Penalized(huMul);
            for (int l = 0; l < 3; l++)
            {
                res.Ehp[l] = res.Hp[l] / r[l].Average();
                res.EhpTotal += res.Ehp[l];
            }
            var shipCap = ship.ContainsKey("capBonus") ? ship["capBonus"] as Dictionary<string, object> : null;
            res.CapMax = (PvpDb.Num(ship, "cap") + capAdd) * capMul * 1.25 * (1 + (shipCap != null ? PvpDb.Num(shipCap, "cap") : 0) / 100.0);
            res.CapTauMs = PvpDb.Num(ship, "rech") * rechMul * 0.75 * (1 + (shipCap != null ? PvpDb.Num(shipCap, "rech") : 0) / 100.0);
            if (fit.Lines.Any(x => { string tb; var rc = PvpDb.Find(x.Name, out tb); return rc == null && x.Name.Contains("Subsystem"); }))
            { res.Notes.Add("T3 subsystems are not counted"); res.T3 = true; }
            return res;
        }

        // the client shows a resist as 100 - floor(resonance x 100): 53.1 % shows as 54 %
        public static int Shown(double resonance)
        {
            return 100 - (int)Math.Floor(resonance * 100 + 1e-9);
        }

                static double HpOf(Dictionary<string, object> ship, int layer)
        {
            var hp = PvpDb.Nums(ship["hp"]);
            return hp != null && hp.Length == 3 ? hp[layer] : 0;
        }

        // the product of multipliers with the EVE stacking penalty: the strongest first,
        // the i-th one counts exp(-(i / 2.67)^2) of its effect; bonuses (<1) and penalties (>1) apart
        public static double Penalized(List<double> m)
        {
            double p = 1;
            foreach (var side in new[] { m.Where(x => x < 1).OrderBy(x => x).ToList(), m.Where(x => x > 1).OrderByDescending(x => x).ToList() })
                for (int i = 0; i < side.Count; i++)
                    p *= 1 + (side[i] - 1) * Math.Exp(-Math.Pow(i / 2.67, 2));
            return p;
        }

        // TheNorns.exe --selftest-pvpfit <pvp_db.json|-> <fits.txt> <out.txt>: every fit of the file
        // (fits split by a line "---") parsed and calculated, the result as text
        public static void SelfTest(string dbPath, string fitsFile, string outFile)
        {
            if (dbPath != "-") PvpDb.PathOverride = dbPath;
            var sb = new StringBuilder();
            var all = File.ReadAllText(fitsFile, Encoding.UTF8).Replace("\r", "");
            foreach (var block in Regex.Split(all, @"\n---\n"))
            {
                if (string.IsNullOrWhiteSpace(block)) continue;
                var fit = Parse(block);
                var r = Calc(fit);
                Write(sb, r);
                if (r.HasActiveDc) Write(sb, Calc(fit, true));
                sb.AppendLine("  used: " + string.Join("; ", r.Used));
                if (r.Unknown.Count > 0) sb.AppendLine("  unknown: " + string.Join("; ", r.Unknown));
                foreach (var n in r.Notes) sb.AppendLine("  note: " + n);
            }
            File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
        }

        static void Write(StringBuilder sb, FitResult r)
        {
            var ic = CultureInfo.InvariantCulture;
            sb.AppendLine("FIT " + r.Ship + " | " + r.Title + " | found=" + r.ShipFound + " | " + r.ShipGroup + " | " + r.ShipRace
                + (r.DcActive ? " | ADC ACTIVE " + (r.DcActiveMs / 1000).ToString("0.###", ic) + " s, cooldown " + (r.DcCooldownMs / 1000).ToString("0", ic) + " s" : ""));
            for (int l = 0; l < 3; l++)
                sb.AppendLine("  " + LayerKeys[l] + " res " + string.Join(" ", r.Resist[l].Select(x => x.ToString("0.0", ic)))
                    + " shown " + string.Join(" ", r.ResistShown[l])
                    + " hp " + r.Hp[l].ToString("0.##", ic) + " shown " + Math.Floor(r.Hp[l]).ToString(ic) + " ehp " + r.Ehp[l].ToString("0", ic));
            sb.AppendLine("  ehp total " + Math.Round(r.EhpTotal).ToString(ic) + " shown " + r.EhpShown.ToString(ic));
        }
    }
}
