// PvpHud.cs - PvP mode: the main screen's HUD (owner, 28.11.2026; Figma "The Norn", section 10 "PvP mode").
// The three modules give way to three blocks: MY SHIP (the fit's resists of one tank layer against the damage types
// hitting it), TARGET (the last ship shot: its hull base resists and the types to shoot) and APPLICATION (hit
// quality per weapon). Compact: my resists and the target's bars only (frame "PvP / Mini").
// One log, one window (owner): the character picked when PvP mode starts; with one log followed it is that one.
// Incoming damage types come from the weapon's name (pvp_db.json). Certain for drones, smartbombs, Vorton, named
// missiles, and a turret's types that all its charges deal (laser EM, hybrid THM + KIN, Entropic THM + EXP,
// projectile KIN); the other possible types (no ammo in the log) show dimmed and never raise the alarm (owner, 28.11.2026). Kills (owner, 29.11.2026): ONLY from an EVE killmail (Esi.KillsFor), never from the log. The log has no "destroyed"
// line; a shot on "Wreck of: <Ship> - ..." is only shown as what it is (a shot on a wreck), and its damage is left out.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace TheNorns
{
    // one fight in one log: the picked character's events, the ship it shoots, the kill
    sealed class PvpFight
    {
        // the times and limits are in Tuning, pages PvP HUD and PvP damage (owner, 29.11.2026; Tune.cs)
        public static double GapS { get { return Tune.PvpGapS.V; } }        // no combat line for this long: the next one starts a new fight
        public static double IncomingS { get { return Tune.PvpTypesS.V; } } // the damage types hitting me / my target: the last 3 s
        public static double PodS { get { return Tune.PvpPodS.V; } }        // an EWAR pod shows the sources of the last 20 s (Figma 10)
        public static double CapS { get { return Tune.PvpCapS.V; } }        // neut / nos / reps per second: the last 10 s
        public static double RecapS { get { return Tune.PvpRecapS.V; } }    // no line for this long: the fight is over, the recap card shows
        public static double IdleS { get { return Tune.PvpIdleS.V; } }      // no line for this long: the modules show their placeholders
        // a weapon stopped: no shot for StopCycles of its cycles, StopMinS at least
        public static double StopWin(double cycle) { return Math.Max(Tune.PvpStopMinS.V, Tune.PvpStopCycles.V * cycle); }
        static double CapDry { get { return Tune.PvpCapDryPct.V / 100.0; } }
        public readonly List<DmgEvent> Events = new List<DmgEvent>();
        public readonly List<PvpEvent> Others = new List<PvpEvent>();   // tackle, neut, nos, reps, capacitor
        public DateTime Last = DateTime.MinValue, First = DateTime.MinValue;
        public string Target, TargetShip, TargetName;   // the last ship shot, as the log names it
        // the last ship with a pilot shot ("Name[TICK](Ship)"): the recap and the killmail match. Shots at drones come
        // after it in a real log (29.11.2026: four misses on a Hornet II ended a fight on an Exequror Navy Issue)
        public string Foe, FoeShip, FoeName;
        public DateTime? WreckAt;                        // my last shots hit a wreck: the first of them (not a kill)
        public string WreckOf; public int WreckVolleys;
        // the kills of this fight from EVE killmails (CheckKills); TargetKill: the one of the last ship shot
        public Esi.KillState KillState = Esi.KillState.Unknown;
        public List<Esi.Kill> Kills = new List<Esi.Kill>();
        public Esi.Kill TargetKill;
        public Esi.Kill Loss;                            // my own ship's killmail in this fight (owner, 29.11.2026)

        public void Clear() { Events.Clear(); Others.Clear(); Last = First = DateTime.MinValue; Target = TargetShip = TargetName = Foe = FoeShip = FoeName = WreckOf = null; WreckAt = null; WreckVolleys = 0; dronePeak.Clear(); KillState = Esi.KillState.Unknown; Kills = new List<Esi.Kill>(); TargetKill = null; Loss = null; LeftAt = null; LeftHow = null; clock.Clear(); }

        // the killmails of this fight's pilot from its first to its last line; the target's: its ship type and, when the
        // killmail names a character, the pilot's name as the log writes it
        public void CheckKills(DateTime now)
        {
            var me = Events.FirstOrDefault(e => e.Out);
            List<Esi.Kill> ks;
            KillState = Esi.KillsFor(me != null ? me.Pilot : null, First, Last, now, out ks);
            Loss = ks.LastOrDefault(k => k.Mine);
            Kills = ks.Where(k => !k.Mine).ToList();
            // only my loss so far: the enemy's kill is still looked for (in the watch time), or there is none
            if (KillState == Esi.KillState.Found && Kills.Count == 0)
                KillState = (now - Last).TotalMinutes < Esi.KillWatchMin ? Esi.KillState.Checking : Esi.KillState.None;
            int tid = PvpDb.IdOf(FoeShip);
            TargetKill = Kills.LastOrDefault(k => k.ShipType == tid && tid > 0 && (k.Victim == null || FoeName == null || string.Equals(k.Victim, FoeName, StringComparison.OrdinalIgnoreCase)));
        }
        // a kill row's right column: my damage on it (from the killmail) and FB when I dealt the final blow
        public static string KillRight(Esi.Kill k)
        {
            if (k.MyDamage <= 0 && !k.FinalBlow) return null;
            return (k.MyDamage > 0 ? k.MyDamage.ToString("N0", CultureInfo.InvariantCulture).Replace(",", " ") : "") + (k.FinalBlow ? (k.MyDamage > 0 ? " · " : "") + L.T("FB") : "");
        }
        public static string KillWho(Esi.Kill k) { return (k.Victim ?? "?") + " (" + (PvpDb.NameOf(k.ShipType) ?? "#" + k.ShipType) + ")"; }

        void Touch(DateTime t)
        {
            if (!Whole && Last != DateTime.MinValue && (LeftAt != null && t > LeftAt.Value || (t - Last).TotalSeconds > QuietS)) Clear();
            if (First == DateTime.MinValue || t < First) First = t;
            if (t > Last) Last = t;
        }

        // a fleet warp ("Following X in warp", a WarpFollowEvent for the anomaly tracker) as a PvP line: the grid is left
        public static PvpEvent AsPvp(object o)
        {
            var pe = o as PvpEvent;
            if (pe != null) return pe;
            var w = o as WarpFollowEvent;
            return w == null ? null : new PvpEvent { T = w.T, Pilot = w.Pilot, Kind = "warp", Dir = -1, Other = w.Leader };
        }

        // the fight's end (owner, 29.11.2026, the INIT. fleet fight of 28.11): a gate jump or a fleet warp / regroup leaves
        // the grid: the fight is over at once, the next hostile line starts a new one. Else no hostile line for the quiet
        // time: Tuning "New fight after" (30 s) or that many cycles of the slowest weapon, the longer (720mm artillery
        // fires each 10 s or so: 30 s was 3 volleys)
        public DateTime? LeftAt; public string LeftHow;
        // a past battle or a time picked on the calendar (PvpHistory.cs): one recap whatever the warps and pauses; the
        // fleet warps and gate jumps are timeline rows
        public bool Whole;
        readonly CycleClock clock = new CycleClock();
        public double QuietS { get { return Math.Max(GapS, Tune.PvpGapCycles.V * clock.Slowest()); } }
        // a ship with a pilot, or an NPC (no brackets); not a structure or a deployable ("Highway[ARTOS](Ansiblex Jump
        // Bridge)", "Mobile Large Warp Disruptor I[F4L5E](...)"): its type is no ship in pvp_db, or its name is its type
        public static bool NotAShip(string other)
        {
            var ship = ShipOf(other);
            if (ship == null || IsWreck(other)) return false;
            if (!IsShipLabel(other) && string.Equals(NameOf(other), ship, StringComparison.OrdinalIgnoreCase)) return true;
            if (!PvpDb.Loaded) return false;
            string table; PvpDb.Find(ship, out table);
            return table != "ships";
        }

        // a grid line keeps the fight: one is on, the grid not left, within the quiet time
        public bool GridLineKeeps(DateTime t) { return Last != DateTime.MinValue && (Whole || LeftAt == null && t >= Last && (t - Last).TotalSeconds <= QuietS); }

        public void Add(PvpEvent e)
        {
            if (e.Kind == "warp" || e.Kind == "jump")
            {
                if (Whole) { if (Last != DateTime.MinValue) Others.Add(e); return; }
                if (Last != DateTime.MinValue && LeftAt == null && e.T >= Last) { LeftAt = e.T; LeftHow = e.Kind; }
                return;
            }
            if (e.Kind == "drones_back") { dronePeak.Clear(); return; }   // recalled: the next drones are counted anew
            // one pilot's tackle on another on the grid (fleet fights): the fight goes on while the fleets fight, but such a
            // line does not start one (owner's log 28.11: 33 s between my volleys, the grid's scrams all along)
            if (e.Dir == 0 && (e.Kind == "scram" || e.Kind == "point") && GridLineKeeps(e.T)) { if (e.T > Last) Last = e.T; return; }
            if (e.Dir == 0) return;                                        // one fleet member on another, or a neut without colour
            // remote reps and capacitor are friendly: they neither start nor keep a fight (owner's log 28.11: the fleet's
            // logi repaired for 2 min after the warp, and a new "fight" replaced the recap); in a fight they count
            if (e.Kind == "rep" || e.Kind == "cap") { if (GridLineKeeps(e.T) || Last != DateTime.MinValue && LeftAt == null && e.T <= Last) Others.Add(e); return; }
            Touch(e.T);
            Others.Add(e);
        }

        public void Add(DmgEvent e)
        {
            // an enemy drone's miss: "Praetor II belonging to Pilot misses you completely" (the weapon is the drone)
            if (!e.Out && string.IsNullOrEmpty(e.Weapon) && (e.Other ?? "").Contains(" belonging to "))
            {
                int i = e.Other.IndexOf(" belonging to ", StringComparison.Ordinal);
                e = new DmgEvent { T = e.T, Pilot = e.Pilot, Out = false, Amount = e.Amount, Quality = e.Quality, Weapon = e.Other.Substring(0, i).Trim(), Other = e.Other.Substring(i + 14).Trim() };
            }
            // a miss names its weapon after " - " (DmgEvent.MissWeapon); the drone's own miss line names the drone
            if (string.IsNullOrEmpty(e.Weapon) && !string.IsNullOrEmpty(e.MissWeapon))
                e = new DmgEvent { T = e.T, Pilot = e.Pilot, Out = e.Out, Amount = e.Amount, Quality = e.Quality, Weapon = e.MissWeapon, Other = e.Other };
            if (NotAShip(e.Other)) return;   // a structure or a deployable: no PvP fight
            Touch(e.T);
            Events.Add(e);
            if (e.Out && !IsWreck(e.Other) && !string.IsNullOrEmpty(e.Weapon)) clock.Add(IsDrone(e.Weapon) ? e.Weapon : WeaponGroup(e.Weapon), e.T);
            if (!e.Out || string.IsNullOrEmpty(e.Other)) return;
            if (IsWreck(e.Other))
            {
                var ship = WreckShip(e.Other);
                if (WreckAt == null || WreckOf != ship) { WreckAt = e.T; WreckOf = ship; WreckVolleys = 0; }
                WreckVolleys++;
                return;
            }
            Target = e.Other; TargetShip = ShipOf(e.Other); TargetName = NameOf(e.Other); WreckAt = null; WreckOf = null;
            if (TargetShip != null) { Foe = Target; FoeShip = TargetShip; FoeName = TargetName; }
        }

        // the fit in Settings is not the ship in the log (owner, 29.11.2026, a replay: Maller lasers in the fit, 220mm
        // Vulcan AutoCannon II and an X-Large Ancillary Shield Booster in the log). My weapons that hit or missed (a missile
        // as its launcher, WeaponGroup) and my modules that did not start for no capacitor, not on a fitted line of the fit.
        // Drones are not checked: a fit is often pasted without its drone bay
        public List<string> NotInFit(string fitText)
        {
            var r = new List<string>();
            if (string.IsNullOrWhiteSpace(fitText)) return r;
            int n = Events.Count + Others.Count;
            if (notFitFor == fitText && notFitN == n) return notFit;
            var fitted = new HashSet<string>(PvpFit.Parse(fitText).Lines.Where(l => !l.Stack && !l.Offline && !string.IsNullOrEmpty(l.Name)).Select(l => l.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var w in Events.Where(e => e.Out && !IsWreck(e.Other) && !string.IsNullOrEmpty(e.Weapon) && !IsDrone(e.Weapon)).Select(e => e.Weapon).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string table, grp = WeaponGroup(w);
                if (fitted.Contains(w) || fitted.Contains(grp)) continue;
                PvpDb.Find(w, out table);
                if (table != "weapons" && table != "charges") continue;   // not a weapon the database knows: no claim
                if (!r.Contains(grp, StringComparer.OrdinalIgnoreCase)) r.Add(grp);
            }
            foreach (var m in Others.Where(e => e.Kind == "capempty" && !string.IsNullOrEmpty(e.Module)).Select(e => e.Module).Distinct(StringComparer.OrdinalIgnoreCase))
                if (!fitted.Contains(m) && !r.Contains(m, StringComparer.OrdinalIgnoreCase)) r.Add(m);
            notFitFor = fitText; notFitN = n; notFit = r;
            return r;
        }
        string notFitFor; int notFitN = -1; List<string> notFit = new List<string>();

        public static bool IsWreck(string other) { return (other ?? "").StartsWith("Wreck of:", StringComparison.OrdinalIgnoreCase); }
        // "Pilot-A[TICK](Gnosis)": the ship is in the last brackets; an NPC has none
        public static string ShipOf(string other)
        {
            var m = Regex.Match(other ?? "", @"\(([^()]+)\)\s*$");
            if (m.Success) return m.Groups[1].Value.Trim();
            m = ShipLabel.Match(other ?? "");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
        // "Gnosis [ALLY]": the neut, nos and tackle lines name the ship and its ticker, no character (code review 1.8.1,
        // C21); its name is then the ship's
        static readonly Regex ShipLabel = new Regex(@"^([^\[\]()<>]+?)\s+\[[^\[\]()]+\]\s*$");
        public static bool IsShipLabel(string other) { return ShipLabel.IsMatch(other ?? ""); }
        public static string NameOf(string other)
        {
            var s = other ?? "";
            int i = s.IndexOfAny(new[] { '[', '(', '<' });
            return (i > 0 ? s.Substring(0, i) : s).Trim();
        }
        // "Wreck of: Ibis - Pilot[TICK](Caldari Rookie ship Wreck)" -> Ibis
        public static string WreckShip(string other)
        {
            var s = other.Substring(9).Trim();
            int i = s.IndexOf(" - ", StringComparison.Ordinal);
            return (i >= 0 ? s.Substring(0, i) : s).Trim();
        }

        // the damage types of a weapon: 0 no, 1 possible (a turret or launcher: no ammo in the log), 2 exact
        static readonly Dictionary<string, int[]> typesOf = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
        static readonly string[] TypeKeys = { "em", "th", "ki", "ex" };
        public static int[] TypesOf(string weapon, string attacker)
        {
            string key = (weapon ?? "") + "|" + (attacker ?? "");
            int[] r;
            if (typesOf.TryGetValue(key, out r)) return r;
            r = new int[4];
            string table;
            var rec = PvpDb.Find(weapon, out table);
            // an enemy drone may name itself as the attacker (format not seen in a log yet)
            if (rec == null) { rec = PvpDb.Find(ShipOf(attacker) ?? attacker, out table); if (table != "drones") rec = null; }
            if (rec != null)
            {
                var dmg = PvpDb.Nums(rec.ContainsKey("dmg") ? rec["dmg"] : null);
                string kind = rec.ContainsKey("kind") ? Convert.ToString(rec["kind"]) : null;
                if ((table == "drones" || table == "charges" || kind == "smartbomb") && dmg != null)
                    for (int k = 0; k < 4 && k < dmg.Length; k++) { if (dmg[k] > 0) r[k] = 2; }
                else if (table == "weapons")
                {
                    var types = rec.ContainsKey("types") ? rec["types"] as object[] : null;
                    if (types == null && rec.ContainsKey("types")) { var l = rec["types"] as System.Collections.ArrayList; if (l != null) types = l.ToArray(); }
                    if (types != null)
                        foreach (var t in types) { int k = Array.IndexOf(TypeKeys, Convert.ToString(t)); if (k >= 0) r[k] = kind == "vorton" ? 2 : 1; }
                    // a type every compatible charge deals is certain without the ammo (owner, 28.11.2026): lasers EM,
                    // hybrids THM + KIN, Entropic THM + EXP, projectiles KIN
                    var always = AlwaysTypes(rec);
                    for (int k = 0; k < 4; k++) if (always[k]) r[k] = 2;
                }
            }
            typesOf[key] = r;
            return r;
        }

        // a missile line names the charge, not the launcher (owner, 28.11.2026: Mjolnir and Nova Rage Heavy Assault Missile
        // were two rows of one launcher). A charge is grouped under the fit's launcher that takes its charge group, else
        // under the group ("Advanced " dropped: T1 and T2 missiles of one size are one row)
        // the UI thread and the history scan (a worker thread) both call it: one lock (code review 1.8.1, C17)
        static string groupFit; static readonly Dictionary<string, string> groupOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly object groupLock = new object();
        public static string WeaponGroup(string name)
        {
            if (string.IsNullOrEmpty(name) || !PvpDb.Loaded) return name;
            lock (groupLock) return WeaponGroupLocked(name);
        }
        static string WeaponGroupLocked(string name)
        {
            string fit = DpsForm.PvpFitText ?? "";
            if (groupFit != fit) { groupFit = fit; groupOf.Clear(); }
            string r;
            if (groupOf.TryGetValue(name, out r)) return r;
            r = name;
            try
            {
                string table;
                var c = PvpDb.Find(name, out table);
                if (table == "charges" && c != null && c.ContainsKey("g"))
                {
                    string g = Convert.ToString(c["g"]);
                    r = g.StartsWith("Advanced ", StringComparison.Ordinal) ? g.Substring(9) : g;
                    if (fit.Length > 0)
                        foreach (var l in PvpFit.Parse(fit).Lines)
                        {
                            if (l.Offline || l.Stack || string.IsNullOrEmpty(l.Name)) continue;
                            string t2;
                            var w = PvpDb.Find(l.Name, out t2);
                            if (t2 != "weapons" || w == null) continue;
                            object gs; w.TryGetValue("chargeGroups", out gs);
                            var groups = gs as object[] ?? (gs is System.Collections.ArrayList ? ((System.Collections.ArrayList)gs).ToArray() : new object[0]);
                            if (groups.Any(x => string.Equals(Convert.ToString(x), g, StringComparison.OrdinalIgnoreCase))) { r = l.Name; break; }
                        }
                }
            }
            catch { r = name; }
            groupOf[name] = r;
            return r;
        }

        // the types that every charge of the weapon's charge groups deals (none when it has no charges with damage)
        static Dictionary<string, List<double[]>> chargesByGroup;
        static bool[] AlwaysTypes(Dictionary<string, object> weapon)
        {
            var r = new bool[4];
            if (chargesByGroup == null)
            {
                var by = new Dictionary<string, List<double[]>>(StringComparer.OrdinalIgnoreCase);
                var tab = PvpDb.Get()["charges"] as Dictionary<string, object>;
                foreach (var v in tab.Values)
                {
                    var c = v as Dictionary<string, object>;
                    var dmg = c != null && c.ContainsKey("dmg") ? PvpDb.Nums(c["dmg"]) : null;
                    if (dmg == null || dmg.Length < 4 || dmg.Sum() <= 0 || !c.ContainsKey("g")) continue;
                    var g = Convert.ToString(c["g"]);
                    List<double[]> l;
                    if (!by.TryGetValue(g, out l)) by[g] = l = new List<double[]>();
                    l.Add(dmg);
                }
                chargesByGroup = by;
            }
            object gs; weapon.TryGetValue("chargeGroups", out gs);
            var groups = gs as object[] ?? (gs is System.Collections.ArrayList ? ((System.Collections.ArrayList)gs).ToArray() : new object[0]);
            var all = new List<double[]>();
            foreach (var g in groups) { List<double[]> l; if (chargesByGroup.TryGetValue(Convert.ToString(g), out l)) all.AddRange(l); }
            if (all.Count == 0) return r;
            for (int k = 0; k < 4; k++) r[k] = all.All(d => d[k] > 0);
            return r;
        }

        // the types I hit my target with in the last IncomingS (0 no, 1 possible, 2 exact), as Incoming for me
        public int[] Outgoing(DateTime now)
        {
            var r = new int[4];
            foreach (var e in Events)
            {
                if (!e.Out || e.Amount <= 0 || IsWreck(e.Other) || (now - e.T).TotalSeconds > IncomingS || e.T > now) continue;
                var t = TypesOf(e.Weapon, null);
                for (int k = 0; k < 4; k++) r[k] = Math.Max(r[k], t[k]);
            }
            return r;
        }

        // the types hitting the pilot in the last IncomingS: the strongest state of each
        public int[] Incoming(DateTime now)
        {
            var r = new int[4];
            foreach (var e in Events)
            {
                if (e.Out || e.Amount <= 0 || (now - e.T).TotalSeconds > IncomingS || e.T > now) continue;
                var t = TypesOf(e.Weapon, e.Other);
                for (int k = 0; k < 4; k++) r[k] = Math.Max(r[k], t[k]);
            }
            return r;
        }

        // hit quality, best first, as the log names it; anything else counts as Hits
        public static readonly string[] Qualities = { "Wrecks", "Smashes", "Penetrates", "Hits", "Glances Off", "Grazes", "Misses" };
        public static int QualityOf(string q)
        {
            q = (q ?? "").Trim();
            for (int i = 0; i < Qualities.Length; i++) if (q.StartsWith(Qualities[i].Split(' ')[0], StringComparison.OrdinalIgnoreCase)) return i;
            return 3;
        }
        public sealed class Weapon
        {
            public string Name; public int[] Count = new int[7]; public int Shots { get { return Count.Sum(); } }
            public int[] Recent = new int[7]; public bool Active;   // with now: the last AppS of shots; still shooting
            public DateTime Last;
        }
        // APPLICATION on the screen (owner, 28.11.2026: it kept the old shots long after the guns stopped): the shots of
        // the last AppS; a weapon stops when no shot came for 3 of its cycles (seen between its shots), 6 s at least
        public static double AppS { get { return Tune.PvpAppS.V; } }
        // the pilot's shots of this fight per weapon (not the ones on a wreck), the most used first
        public List<Weapon> Application(bool noDrones = false, DateTime? now = null)
        {
            var by = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
            var times = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Events)
            {
                if (!e.Out || IsWreck(e.Other) || (noDrones && IsDrone(e.Weapon))) continue;
                if (now != null && e.T > now.Value) continue;
                var name = string.IsNullOrEmpty(e.Weapon) ? "?" : WeaponGroup(e.Weapon);
                Weapon w;
                if (!by.TryGetValue(name, out w)) { by[name] = w = new Weapon { Name = name }; times[name] = new List<DateTime>(); }
                int q = QualityOf(e.Quality);
                w.Count[q]++;
                times[name].Add(e.T);
                if (e.T > w.Last) w.Last = e.T;
                if (now != null && (now.Value - e.T).TotalSeconds <= AppS) w.Recent[q]++;
            }
            if (now != null)
                foreach (var w in by.Values)
                {
                    var ts = times[w.Name].Distinct().OrderBy(t => t).ToList();
                    var gaps = new List<double>();
                    for (int i = 1; i < ts.Count; i++) gaps.Add((ts[i] - ts[i - 1]).TotalSeconds);
                    double cyc = gaps.Count > 0 ? gaps.OrderBy(x => x).ElementAt(gaps.Count / 2) : 2;
                    w.Active = (now.Value - w.Last).TotalSeconds <= StopWin(cyc) && w.Recent.Sum() > 0;
                }
            return by.Values.OrderByDescending(w => w.Shots).ToList();
        }
        // good hits: Wrecks to Hits
        public static double Good(int[] c) { int n = c.Sum(); return n == 0 ? 0 : (double)(c[0] + c[1] + c[2] + c[3]) / n; }

        IEnumerable<PvpEvent> Recent(DateTime now, double s, string kind, int dir)
        {
            return Others.Where(e => e.Kind == kind && e.Dir == dir && e.T <= now && (now - e.T).TotalSeconds <= s);
        }
        public static string Who(string other) { return IsShipLabel(other) ? ShipOf(other) : NameOf(other) + (ShipOf(other) != null ? " (" + ShipOf(other) + ")" : ""); }

        // EWAR pods: the enemy modules on me (Figma 10). Only what the client writes to the log: scram, point, neut, nos.
        // Web, ECM, damp, TD and TP are not in the log (owner's logs 28.11.2026, both sides of a webbed fight): no pod.
        // Neut / nos: N = the modules (pilot and module) in the last PodS. Scram / point: N = the pilots (the log has
        // one line per pilot's module). N shows in the mini pod (owner, 01.12.2026); Item3, the pilots, is not shown. The client writes
        // the line once at the module's start (14:10:08, then 14:11:53 for one point), so the pod stays while that pilot
        // still acts on me (a hit, a neut, a nos, a tackle line) in the last PodS
        public static readonly string[] PodKinds = { "scram", "point", "neut", "nos" };
        // a drone's pod kind: "drone:<size>:<damage type>" from the DB - size: cls (light, medium, heavy, sentry) or
        // fighter; damage type: the largest of EM, thermal, kinetic, explosive (0..3), -1 none in the DB; null = a drone
        // that deals no damage of its own
        public static string DroneKind(string name)
        {
            string table; var rec = PvpDb.Find(name, out table);
            if (rec == null || table != "drones") return null;
            string size = rec.ContainsKey("fighter") ? "fighter" : rec.ContainsKey("cls") ? Convert.ToString(rec["cls"]) : null;
            if (size == null) return null;
            // fighters: the main attack's damage, else the missile ability's (light fighters Equite / Locust / Satyr / Gram
            // have only that one). Mutated drones: the size only, no damage type (the DB: cls, "mutated")
            var dmg = PvpDb.Nums(rec.ContainsKey("dmg") ? rec["dmg"] : rec.ContainsKey("dmg2") ? rec["dmg2"] : null);
            int top = -1;
            if (dmg != null) for (int k = 0; k < 4 && k < dmg.Length; k++) if (dmg[k] > 0 && (top < 0 || dmg[k] > dmg[top])) top = k;
            return "drone:" + size + ":" + top + (rec.ContainsKey("mutated") ? ":mutated" : "");
        }
        public List<Tuple<string, int, int>> Pods(DateTime now)
        {
            var r = new List<Tuple<string, int, int>>();
            var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Others) if (e.Dir == 1 && e.Kind != "lands" && e.T <= now && (now - e.T).TotalSeconds <= PodS) active.Add(NameOf(e.Other));
            foreach (var e in Events) if (!e.Out && e.T <= now && (now - e.T).TotalSeconds <= PodS && e.Other != null) active.Add(NameOf(e.Other));
            foreach (var k in PodKinds)
            {
                int n, pilots;
                if (k == "scram" || k == "point")
                    n = pilots = Others.Where(e => e.Kind == k && e.Dir == 1 && e.T <= now && active.Contains(NameOf(e.Other)))
                        .Select(e => NameOf(e.Other)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                else
                {
                    var es = Recent(now, PodS, k, 1).ToList();
                    n = es.Select(e => NameOf(e.Other) + "|" + (e.Module ?? "")).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                    pilots = es.Select(e => NameOf(e.Other)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                }
                if (n > 0) r.Add(Tuple.Create(k, n, pilots));
            }
            // enemy drones and fighters hitting me (owner, 30.11.2026): one pod per size and damage type, the drones now (in
            // the mini pod)
            foreach (var g in Drones(now, false).Where(d => d.Active && d.Now > 0).GroupBy(d => DroneKind(d.Name)).Where(g => g.Key != null))
                r.Add(Tuple.Create(g.Key, g.Sum(d => d.Now), 0));
            return r;
        }

        // capacitor pressure on me, GJ/s: per module (pilot and module) its largest amount over its cycle, the cycle seen
        // between its lines (a 12 s neut in a 10 s window gave half its rate, owner's Tholos fight 28.11); a module counts
        // while its next line is due (1.5 cycles + 2 s). Sources: the pilots
        public double CapIn(DateTime now, out int sources)
        {
            double sum = 0;
            var pilots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var es = Others.Where(e => (e.Kind == "neut" || e.Kind == "nos") && e.Dir == 1 && e.T <= now && (now - e.T).TotalSeconds <= 60).ToList();
            foreach (var grp in es.GroupBy(e => NameOf(e.Other) + "|" + (e.Module ?? ""), StringComparer.OrdinalIgnoreCase))
            {
                var ts = grp.Select(e => e.T).OrderBy(t => t).ToList();
                double cyc = 0;
                if (ts.Count >= 2)
                {
                    var gaps = new List<double>();
                    for (int i = 1; i < ts.Count; i++) { double d = (ts[i] - ts[i - 1]).TotalSeconds; if (d >= 1) gaps.Add(d); }
                    if (gaps.Count > 0) cyc = gaps.OrderBy(d => d).ElementAt(gaps.Count / 2);
                }
                if (cyc <= 0) cyc = CapS;   // one line yet: as before, its amount over CapS
                if ((now - ts[ts.Count - 1]).TotalSeconds > 1.5 * cyc + 2) continue;
                sum += grp.Max(e => e.Amount) / cyc;
                pilots.Add(NameOf(grp.First().Other));
            }
            sources = pilots.Count;
            return sum;
        }
        // my capacitor ran dry: a module did not start (notify) in the last CapS
        public PvpEvent CapEmpty(DateTime now) { return Recent(now, CapS, "capempty", 1).LastOrDefault(); }
        // my capacitor is empty: an enemy neut on me took a quarter of its amount or less (owner's log 27.11: 5 and 2 of 50)
        public PvpEvent CapDryByNeut(DateTime now, out double nominal)
        {
            nominal = 0;
            var last = Recent(now, CapS, "neut", 1).LastOrDefault();
            if (last == null) return null;
            // the nominal: the most this pilot's module took this fight (the DB amount has no skills and no neut resist:
            // 50 in the DB, 28 on the owner's Tholos); one line only: the DB amount
            var same = Others.Where(e => e.Kind == "neut" && e.Dir == 1 && e.T <= now && e.Module == last.Module && string.Equals(NameOf(e.Other), NameOf(last.Other), StringComparison.OrdinalIgnoreCase)).ToList();
            nominal = same.Count > 1 ? same.Max(e => e.Amount) : NeutAmount(last.Module);
            return nominal > 0 && last.Amount <= nominal * CapDry ? last : null;
        }
        static double NeutAmount(string module)
        {
            string table; var rec = PvpDb.Find(module, out table);
            return rec != null && table == "ewar" && rec.ContainsKey("amount") ? Convert.ToDouble(rec["amount"], CultureInfo.InvariantCulture) : 0;
        }
        // the target's capacitor is empty: my last neut on it gave 25 % of its amount or less (falloff alone gives more:
        // 114 of 165 GJ in the owner's log; an empty capacitor gave 5 and 2 of 50)
        public PvpEvent TargetCapEmpty(DateTime now, out double nominal)
        {
            nominal = 0;
            if (Target == null) return null;
            var last = Recent(now, 12, "neut", -1).Where(e => string.Equals(NameOf(e.Other), TargetName, StringComparison.OrdinalIgnoreCase)).LastOrDefault();
            if (last == null) return null;
            string table; var rec = PvpDb.Find(last.Module, out table);
            if (rec == null || table != "ewar" || !rec.ContainsKey("amount")) return null;
            nominal = Convert.ToDouble(rec["amount"], CultureInfo.InvariantCulture);
            return nominal > 0 && last.Amount <= nominal * CapDry ? last : null;
        }

        // remote reps on me (HP/s of the last CapS, the sources, the layer) and remote capacitor on me (GJ/s)
        public double RepsIn(DateTime now, out List<string> by, out string layer)
        {
            var es = Recent(now, CapS, "rep", 1).ToList();
            by = es.Select(e => Who(e.Other)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            layer = es.Count > 0 ? es[es.Count - 1].Layer : null;
            return es.Sum(e => e.Amount) / CapS;
        }
        public double RemoteCapIn(DateTime now) { return Recent(now, CapS, "cap", 1).Sum(e => e.Amount) / CapS; }
        // my reps: the last one repaired, HP/s; full = every rep of the last CapS was 0 (its armor / shield is not touched)
        public double RepsOut(DateTime now, out string to, out string layer, out bool full)
        {
            var es = Recent(now, CapS, "rep", -1).ToList();
            to = es.Count > 0 ? Who(es[es.Count - 1].Other) : null; layer = es.Count > 0 ? es[es.Count - 1].Layer : null;
            string who = to;
            var mine = es.Where(e => Who(e.Other) == who).ToList();
            full = mine.Count > 0 && mine.All(e => e.Amount <= 0);
            return mine.Sum(e => e.Amount) / CapS;
        }

        // damage per second of the last s seconds before t: taken (in) or dealt (out, not on a wreck)
        // DPS by the weapons' own cycles (owner, 28.11.2026: a 5 s window held 1 or 2 volleys of a 3 s launcher, 78 or 156
        // for a steady 130). Per weapon (a launcher group, a turret, a drone type): the damage of each log second (a group's
        // volley, or the drones' hits of that second) averaged over its last 3 cycles (6 s at least), divided by the
        // median gap between its seconds (its last 10). A weapon that stopped (no line for 3 cycles, 6 s at least): 0.
        // No fit is needed: the log alone
        public static double RateOf(IEnumerable<DmgEvent> es, DateTime now, out bool active, out double cycle)
        {
            active = false; cycle = 0;
            var secs = es.Where(e => e.T <= now).GroupBy(e => e.T).Select(g => Tuple.Create(g.Key, g.Sum(e => e.Amount))).OrderBy(x => x.Item1).ToList();
            if (secs.Count == 0) return 0;
            var gaps = new List<double>();
            for (int i = Math.Max(1, secs.Count - 10); i < secs.Count; i++) gaps.Add((secs[i].Item1 - secs[i - 1].Item1).TotalSeconds);
            cycle = gaps.Count > 0 ? gaps.OrderBy(x => x).ElementAt(gaps.Count / 2) : 3;
            var last = secs[secs.Count - 1].Item1;
            double win = StopWin(cycle);
            active = (now - last).TotalSeconds <= win;
            if (!active) return 0;
            return secs.Where(x => (last - x.Item1).TotalSeconds < win).Average(x => x.Item2) / Math.Max(1, cycle);
        }
        // my DPS now: the sum of my weapons' (missile charges under their launcher) and drone types' rates
        public double OutDps(DateTime now)
        {
            double sum = 0; bool a; double cyc;
            foreach (var g in Events.Where(e => e.Out && !IsWreck(e.Other)).GroupBy(e => IsDrone(e.Weapon) ? e.Weapon : WeaponGroup(e.Weapon ?? "?"), StringComparer.OrdinalIgnoreCase))
                sum += RateOf(g, now, out a, out cyc);
            return sum;
        }
        // the slowest weapon's cycle this fight (the recap's peak window)
        double SlowestCycle()
        {
            double m = 0, cyc; bool a;
            foreach (var g in Events.Where(e => e.Out && !IsWreck(e.Other)).GroupBy(e => IsDrone(e.Weapon) ? e.Weapon : WeaponGroup(e.Weapon ?? "?"), StringComparer.OrdinalIgnoreCase))
            { RateOf(g, DateTime.MaxValue, out a, out cyc); m = Math.Max(m, cyc); }
            return m;
        }

        public double Dps(DateTime t, bool outgoing, double s = 5)
        {
            double sum = 0;
            foreach (var e in Events)
                if (e.Out == outgoing && e.T <= t && (t - e.T).TotalSeconds < s && !(outgoing && IsWreck(e.Other))) sum += e.Amount;
            return sum / s;
        }
        // the fight goes against me: for the last 10 s the damage taken stayed 1.5 times the damage dealt (a hint: no HP)
        public bool Against(DateTime now)
        {
            for (int i = 0; i <= 10; i += 2)
            {
                var t = now.AddSeconds(-i);
                double a = Dps(t, false), b = Dps(t, true);
                if (a <= 0 || a < 1.5 * b) return false;
            }
            return true;
        }

        // Triglavian spool-up: per weapon on one target, the cycles in a row (no pause of two cycles), bonus = perCycle x
        // (cycles - 1) up to max (pvp_db.json "spool"); In = an enemy's on me
        public sealed class Spool { public string Weapon, Who; public bool In; public double Pct; public int Cycles; }
        public List<Spool> Spools(DateTime now)
        {
            var r = new List<Spool>();
            foreach (var grp in Events.Where(e => e.Amount > 0 && e.T <= now && !string.IsNullOrEmpty(e.Weapon)).GroupBy(e => (e.Out ? ">" : "<") + e.Weapon + "|" + NameOf(e.Other)))
            {
                var first = grp.First();
                string table; var rec = PvpDb.Find(first.Weapon, out table);
                if (rec == null || table != "weapons" || !rec.ContainsKey("spool")) continue;
                var sp = rec["spool"] as Dictionary<string, object>;
                if (sp == null) continue;
                double per = Convert.ToDouble(sp["perCycle"], CultureInfo.InvariantCulture), max = Convert.ToDouble(sp["max"], CultureInfo.InvariantCulture);
                double rof = rec.ContainsKey("rof_ms") ? Convert.ToDouble(rec["rof_ms"], CultureInfo.InvariantCulture) / 1000 : 4;
                double pause = 2 * rof + 1;
                var times = grp.Select(e => e.T).Distinct().OrderBy(t => t).ToList();
                if ((now - times[times.Count - 1]).TotalSeconds > pause) continue;   // stopped: the spool is gone
                int n = 1;
                for (int i = times.Count - 1; i > 0 && (times[i] - times[i - 1]).TotalSeconds <= pause; i--) n++;
                double bonus = Math.Min(max, per * (n - 1));
                r.Add(new Spool { Weapon = first.Weapon, Who = Who(first.Other), In = !first.Out, Pct = max > 0 ? bonus / max : 0, Cycles = n });
            }
            return r.OrderBy(x => x.In ? 0 : 1).ThenByDescending(x => x.Pct).ToList();
        }

        // drones: per drone type, mine (Out) or the enemy's on me. Now = the drones hitting: the most hits in a window of
        // 0.6 x the drone's cycle (each drone hits once in it), the best of the last three cycles; Peak = the most since the
        // drones went out. Fewer than the peak: one was killed or is out of range (the log has no line for a lost drone)
        public sealed class DroneRow { public string Name; public int Now, Peak; public double Dps; public int[] Count = new int[7]; public int[] Types; public bool Active; }
        readonly Dictionary<string, int> dronePeak = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, double> droneRof = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public static double DroneCycle(string weapon)
        {
            double v;
            // the DB not read yet: no answer to keep, or every drone stays "no drone" for the run (code review 1.8.1, C18)
            if (!PvpDb.Loaded) return -1;
            lock (droneRof) if (droneRof.TryGetValue(weapon ?? "", out v)) return v;
            string table; var rec = PvpDb.Find(weapon, out table);
            v = rec != null && table == "drones" ? (rec.ContainsKey("rof_ms") ? Math.Max(1, Convert.ToDouble(rec["rof_ms"], CultureInfo.InvariantCulture) / 1000) : 4) : -1;
            lock (droneRof) droneRof[weapon ?? ""] = v;
            return v;
        }
        public static bool IsDrone(string weapon) { return !string.IsNullOrEmpty(weapon) && DroneCycle(weapon) > 0; }
        public List<DroneRow> Drones(DateTime now, bool mine)
        {
            var r = new List<DroneRow>();
            foreach (var grp in Events.Where(e => e.Out == mine && e.T <= now && IsDrone(e.Weapon) && !(mine && IsWreck(e.Other))).GroupBy(e => e.Weapon, StringComparer.OrdinalIgnoreCase))
            {
                double cyc = DroneCycle(grp.Key), win = 0.6 * cyc;
                var ts = grp.Select(e => e.T).OrderBy(t => t).ToList();
                var last = ts[ts.Count - 1];
                bool active = (now - last).TotalSeconds <= 3 * cyc;
                string key = (mine ? ">" : "<") + grp.Key;
                int cur = 0, peak;
                for (int i = 0; i < ts.Count; i++)
                {
                    int n = 0;
                    for (int j = i; j >= 0 && (ts[i] - ts[j]).TotalSeconds <= win; j--) n++;
                    if (!dronePeak.TryGetValue(key, out peak) || n > peak) dronePeak[key] = n;
                    if ((last - ts[i]).TotalSeconds <= 3 * cyc) cur = Math.Max(cur, n);
                }
                dronePeak.TryGetValue(key, out peak);
                var row = new DroneRow { Name = grp.Key, Now = active ? cur : 0, Peak = peak, Active = active, Dps = DroneRate(grp, now), Types = TypesOf(grp.Key, null) };
                foreach (var e in grp) row.Count[QualityOf(e.Quality)]++;
                r.Add(row);
            }
            return r.OrderByDescending(x => x.Active).ThenByDescending(x => x.Dps).ToList();
        }

        static double DroneRate(IEnumerable<DmgEvent> es, DateTime now) { bool a; double c; return RateOf(es, now, out a, out c); }

        // the fight is over (no line for RecapS) and something was shot: the recap card
        public bool Idle(DateTime now) { return Last != DateTime.MinValue && ((now - Last).TotalSeconds >= IdleS || LeftAt != null && now >= LeftAt.Value); }
        // (and not before the fight's own end, QuietS: a reload pause must not show a card that the next volley takes away;
        // code review 1.8.1, C19)
        public bool Over(DateTime now) { return Last != DateTime.MinValue && ((now - Last).TotalSeconds >= Math.Max(RecapS, QuietS) || LeftAt != null && now >= LeftAt.Value) && Events.Any(e => e.Amount > 0); }
        // the recap's timeline: (time, text, detail), the first of each
        public List<Tuple<DateTime, string, string, string>> Timeline()
        {
            var r = new List<Tuple<DateTime, string, string, string>>();
            var tin = Others.FirstOrDefault(e => (e.Kind == "scram" || e.Kind == "point") && e.Dir == 1);
            var tout = Others.FirstOrDefault(e => (e.Kind == "scram" || e.Kind == "point") && e.Dir == -1);
            var nin = Others.FirstOrDefault(e => (e.Kind == "neut" || e.Kind == "nos") && e.Dir == 1);
            var cap = Others.FirstOrDefault(e => e.Kind == "capempty");
            var hout = Events.FirstOrDefault(e => e.Out && e.Amount > 0 && !IsWreck(e.Other));
            // the enemy that landed last before my first hit (its warp stopped my lock): the start, my reaction from it
            var land = Others.LastOrDefault(e => e.Kind == "lands" && (hout == null || e.T <= hout.T));
            // the client writes the landing a few times (each lock try): its first line
            if (land != null) land = Others.First(e => e.Kind == "lands" && e.Other == land.Other && e.T <= land.T && (land.T - e.T).TotalSeconds <= 10);
            if (land != null) r.Add(Tuple.Create(land.T, L.T("Enemy lands"), Who(land.Other), (string)null));
            if (land == null || land.T > First) r.Add(Tuple.Create(First, L.T("Fight start"), (string)null, (string)null));
            // the damage taken is left out (owner, 28.11.2026): a client can filter it from the log
            if (hout != null) r.Add(Tuple.Create(hout.T, L.T("First hit by you"), Who(hout.Other) + (land != null ? " · " + L.F("{0} s after landing", (int)Math.Round((hout.T - land.T).TotalSeconds)) : ""), (string)null));
            if (tin != null) r.Add(Tuple.Create(tin.T, tin.Kind == "scram" ? L.T("Scrammed") : L.T("Pointed"), Who(tin.Other), (string)null));
            if (tout != null) r.Add(Tuple.Create(tout.T, tout.Kind == "scram" ? L.T("You scrammed") : L.T("You pointed"), Who(tout.Other), (string)null));
            if (nin != null) r.Add(Tuple.Create(nin.T, L.T("Neut on you"), Who(nin.Other), (string)null));
            if (cap != null) r.Add(Tuple.Create(cap.T, L.T("Capacitor empty"), cap.Module, (string)null));
            // a battle (Whole): each fleet warp and gate jump, and my first hit on the next grid
            foreach (var w in Others.Where(e => e.Kind == "warp" || e.Kind == "jump"))
            {
                r.Add(Tuple.Create(w.T, w.Kind == "warp" ? L.T("Fleet warp") : L.T("Gate jump"), w.Kind == "warp" ? w.Other : w.Module + " → " + w.Other, (string)null));
                var next = Events.FirstOrDefault(e => e.Out && e.Amount > 0 && !IsWreck(e.Other) && e.T > w.T);
                if (next != null && !Others.Any(o => (o.Kind == "warp" || o.Kind == "jump") && o.T > w.T && o.T < next.T))
                    r.Add(Tuple.Create(next.T, L.T("First hit on the next grid"), Who(next.Other), (string)null));
            }
            // kills: the killmail's time (CheckKills), never a guess from the log
            foreach (var k in Kills) r.Add(Tuple.Create(k.T < First ? First : k.T, k == TargetKill ? L.T("Target destroyed") : L.T("Kill"), KillWho(k), KillRight(k)));
            if (Loss != null) r.Add(Tuple.Create(Loss.T < First ? First : Loss.T, L.T("Your ship destroyed"), PvpDb.NameOf(Loss.ShipType) ?? "#" + Loss.ShipType, (string)null));
            return r.OrderBy(x => x.Item1).ToList();
        }
        // the recap's table: per weapon (and drone type), my damage, shots, hit quality and biggest hit
        public sealed class WeaponSum { public string Name; public bool Drone; public double Dmg, Max; public int[] Count = new int[7]; }
        public List<WeaponSum> WeaponSums()
        {
            var by = new Dictionary<string, WeaponSum>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Events)
            {
                if (!e.Out || IsWreck(e.Other)) continue;
                var name = string.IsNullOrEmpty(e.Weapon) ? "?" : WeaponGroup(e.Weapon);
                WeaponSum w;
                if (!by.TryGetValue(name, out w)) by[name] = w = new WeaponSum { Name = name, Drone = IsDrone(name) };
                w.Dmg += e.Amount; w.Max = Math.Max(w.Max, e.Amount); w.Count[QualityOf(e.Quality)]++;
            }
            return by.Values.OrderBy(w => w.Drone).ThenByDescending(w => w.Dmg).ToList();
        }
        // raw damage from the fit (PvpDamage, skills at V): per weapon row, the log's damage / the raw damage of the same
        // lines = Applied (resists x application). A log line is one weapon or a group: K weapons per line = the fit's
        // count / the lines per cycle seen (a 5 launcher group: 1 line per cycle, K 5; 5 single launchers: 5 lines, K 1)
        public sealed class AppliedRow { public string Name; public RawWeapon Raw; public int K = 1; public double Log, RawSum; public double Pct { get { return RawSum > 0 ? Log / RawSum : 0; } } }
        public Dictionary<string, AppliedRow> AppliedBy(string fit)
        {
            var r = new Dictionary<string, AppliedRow>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(fit)) return r;
            foreach (var grp in Events.Where(e => e.Out && !IsWreck(e.Other) && !string.IsNullOrEmpty(e.Weapon))
                                      .GroupBy(e => IsDrone(e.Weapon) ? e.Weapon : WeaponGroup(e.Weapon), StringComparer.OrdinalIgnoreCase))
            {
                var lines = grp.OrderBy(e => e.T).ToList();
                var raws = lines.Select(e => PvpDamage.For(fit, e.Weapon, Esi.SkillsFor(e.Pilot))).ToList();
                var first = raws.FirstOrDefault(x => x != null);
                if (first == null) continue;
                var row = new AppliedRow { Name = grp.Key, Raw = first, K = first.Drone ? 1 : GroupSize(lines, first) };
                for (int i = 0; i < lines.Count; i++)
                    if (raws[i] != null) { row.Log += lines[i].Amount; row.RawSum += raws[i].AlphaSum * row.K; }
                r[grp.Key] = row;
            }
            return r;
        }
        static int GroupSize(List<DmgEvent> lines, RawWeapon raw)
        {
            if (raw.Count <= 1) return 1;
            double cyc = raw.Cycle, span = 0; int steps = 0;
            var secs = lines.Select(e => e.T).ToList();
            for (int i = 1; i < secs.Count; i++)
            {
                double gap = (secs[i] - secs[i - 1]).TotalSeconds;
                if (gap > 2 * cyc + 1) continue;   // a pause (reload, out of range): a new streak
                span += gap; steps++;
            }
            if (span <= 0)   // all in one second: one line is the whole group, or each launcher its own line
                return Math.Max(1, (int)Math.Round(raw.Count / (double)Math.Max(1, secs.Count)));
            double perCycle = steps / span * cyc;
            return Math.Max(1, Math.Min(raw.Count, (int)Math.Round(raw.Count / Math.Max(0.01, perCycle))));
        }

        // the target's resists from my hits (owner, 28.11.2026): only lines of one damage type (a missile, a drone, a
        // single-type charge) on this ship; per line log / (raw x the hit quality's multiplier) = (1 - resist) x
        // application, so the resist from the best lines (the 90th percentile: application near 1). 4 lines at least;
        // NaN: not known. Mixed-type charges are left out (they give no one type's resist)
        public double[] TargetResist(string fit, string ship, out int[] samples)
        {
            var res = new double[] { double.NaN, double.NaN, double.NaN, double.NaN };
            samples = new int[4];
            if (string.IsNullOrWhiteSpace(fit) || string.IsNullOrEmpty(ship)) return res;
            var by = AppliedBy(fit);
            var ratios = new List<double>[] { new List<double>(), new List<double>(), new List<double>(), new List<double>() };
            foreach (var e in Events)
            {
                if (!e.Out || e.Amount <= 0 || IsWreck(e.Other) || string.IsNullOrEmpty(e.Weapon) || !string.Equals(ShipOf(e.Other), ship, StringComparison.OrdinalIgnoreCase)) continue;
                var raw = PvpDamage.For(fit, e.Weapon, Esi.SkillsFor(e.Pilot));
                if (raw == null || raw.Spool) continue;
                int k = raw.SingleType; if (k < 0) continue;
                AppliedRow row; by.TryGetValue(IsDrone(e.Weapon) ? e.Weapon : WeaponGroup(e.Weapon), out row);
                double rawLine = raw.AlphaSum * (row != null ? row.K : 1) * (raw.Missile ? 1 : PvpDamage.QualityFactor(e.Quality));
                if (rawLine > 0) ratios[k].Add(e.Amount / rawLine);
            }
            for (int k = 0; k < 4; k++)
            {
                samples[k] = ratios[k].Count;
                if (ratios[k].Count < Tune.PvpResistHits.I) continue;
                var o = ratios[k].OrderBy(x => x).ToList();
                double p90 = o[Math.Min(o.Count - 1, (int)Math.Floor(Tune.PvpResistPct.V / 100.0 * (o.Count - 1) + 0.5))];
                res[k] = Math.Max(0, Math.Min(95, (1 - p90) * 100));
            }
            return res;
        }

        // the recap's peak (owner, 28.11.2026): my best steady rate, all weapons, over a stretch of 2 cycles of the slowest
        // weapon (6 s at least), from one log second to another: the damage after the first second / the time between them.
        // A fixed 5 s window counted 1 or 2 volleys of a 3 s launcher.
        // Every stretch of 2 cycles or more counts, not only the shortest one at each end: a pause longer than the
        // stretch made the shortest one a single volley, and the peak came out below the fight's average (replay of a
        // real log, 29.11.2026: hits at +0, +3, +7, +19 s gave 38/s, the average 83/s). Never below the recap's average
        public double PeakDps()
        {
            var secs = Events.Where(e => e.Out && !IsWreck(e.Other)).GroupBy(e => e.T).Select(g => Tuple.Create(g.Key, g.Sum(e => e.Amount))).OrderBy(x => x.Item1).ToList();
            if (secs.Count < 2) return 0;
            double w = Math.Max(6, 2 * SlowestCycle()), best = 0;
            for (int j = 1; j < secs.Count; j++)
            {
                double sum = 0;
                for (int i = j - 1; i >= 0; i--)
                {
                    sum += secs[i + 1].Item2;
                    double span = (secs[j].Item1 - secs[i].Item1).TotalSeconds;
                    if (span >= w) best = Math.Max(best, sum / span);
                }
            }
            if (best == 0)   // a fight shorter than the stretch: its whole rate
            {
                double span = (secs[secs.Count - 1].Item1 - secs[0].Item1).TotalSeconds;
                if (span > 0) best = secs.Skip(1).Sum(x => x.Item2) / span;
            }
            // the recap's average: all the damage / the fight's length (1 s at least)
            double avg = Events.Where(e => e.Out && !IsWreck(e.Other)).Sum(e => e.Amount) / Math.Max(1, (Last - First).TotalSeconds);
            return Math.Max(best, avg);
        }
        // neut / nos on me: per pilot and module, the GJ taken and the cycles
        public List<Tuple<string, double, int>> CapOnMe()
        {
            return Others.Where(e => (e.Kind == "neut" || e.Kind == "nos") && e.Dir == 1)
                .GroupBy(e => Who(e.Other) + " · " + e.Module, StringComparer.OrdinalIgnoreCase)
                .Select(g => Tuple.Create(g.Key, g.Sum(e => e.Amount), g.Count())).OrderByDescending(x => x.Item2).ToList();
        }

        // damage per weapon (dealt) or per enemy (taken), the most first
        public List<Tuple<string, double>> DamageBy(bool outgoing)
        {
            return Events.Where(e => e.Out == outgoing && e.Amount > 0 && !(outgoing && IsWreck(e.Other)))
                .GroupBy(e => outgoing ? (string.IsNullOrEmpty(e.Weapon) ? "?" : WeaponGroup(e.Weapon)) : Who(e.Other)).Select(g => Tuple.Create(g.Key, g.Sum(e => e.Amount)))
                .OrderByDescending(x => x.Item2).ToList();
        }
    }

    // the slowest weapon's cycle: per weapon (a launcher's charges as the launcher, a drone type) the median of its last
    // 10 gaps between log seconds, as PvpFight.RateOf; one weapon seen once has none yet
    sealed class CycleClock
    {
        readonly Dictionary<string, List<DateTime>> secs = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);
        public void Clear() { secs.Clear(); }
        public void Add(string key, DateTime t)
        {
            List<DateTime> l;
            if (!secs.TryGetValue(key ?? "?", out l)) secs[key ?? "?"] = l = new List<DateTime>();
            if (l.Count > 0 && l[l.Count - 1] >= t) return;
            l.Add(t);
            if (l.Count > 11) l.RemoveAt(0);
        }
        public double Slowest()
        {
            double m = 0;
            foreach (var l in secs.Values)
            {
                if (l.Count < 2) continue;
                var g = new List<double>();
                for (int i = 1; i < l.Count; i++) g.Add((l[i] - l[i - 1]).TotalSeconds);
                g.Sort();
                m = Math.Max(m, g[g.Count / 2]);
            }
            return m;
        }
    }

    partial class DpsForm
    {
        PvpFight pvpFight = new PvpFight();
        // selftest: "now" at the recap, no earlier than the fight's end (Over: RecapS and QuietS, code review 1.8.1, C19)
        public void DemoAtRecap() { var need = pvpFight.Last.AddSeconds(Math.Max(PvpFight.RecapS, pvpFight.QuietS) + 1); if (DemoNow == null || DemoNow.Value < need) DemoNow = need; }
        readonly PvpFight pvpIdle = new PvpFight();   // the modules after the fight: empty, their placeholders
        float pvpContentH;                  // the HUD's height in the last frame: the body follows it (Body.cs DesiredHeight)
        string pvpPilot;                    // the log read in PvP mode (picked when the mode starts)
        DateTime pvpRecapClosed;            // the recap card was closed for the fight that ended at this time
        public List<string> DemoPvpLogs;    // selftest: the logs followed
        // the tank layer of MY SHIP: 0 shield, 1 armor, 2 hull; -1 = the one with the most EHP (owner, 28.11.2026)
        public static int PvpTankLayer = ReadLayer();
        static int ReadLayer() { int v; return int.TryParse(Convert.ToString(AppSetting("pvp_tank_layer"), CultureInfo.InvariantCulture), out v) && v >= 0 && v <= 2 ? v : -1; }

        // the mode switched to PvP: a new pick of the log, a new fight
        void StartPvp() { pvpPilot = null; pvpFight.Clear(); PvpDb.BeginLoad(); }

        List<string> PvpLogs() { return DemoPvpLogs ?? tail.FollowedFiles.Select(f => f.Item1).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList(); }
        string PvpLogPilot()
        {
            var logs = PvpLogs();
            if (pvpPilot != null && logs.Contains(pvpPilot, StringComparer.OrdinalIgnoreCase)) return pvpPilot;
            return logs.Count == 1 ? logs[0] : null;
        }

        // the events of the picked log go to the fight in time order (from the poll and the self-tests): hits and the other
        // PvP lines (tackle, neut, reps, capacitor) of one poll come in two lists
        void FeedPvp(IEnumerable<DmgEvent> es, IEnumerable<PvpEvent> others)
        {
            if (!Pvp) return;
            var p = PvpLogPilot();
            if (p == null) return;
            var all = new List<Tuple<DateTime, object>>();
            if (es != null) foreach (var e in es) if (string.Equals(e.Pilot, p, StringComparison.OrdinalIgnoreCase)) all.Add(Tuple.Create(e.T, (object)e));
            if (others != null) foreach (var e in others) if (string.Equals(e.Pilot, p, StringComparison.OrdinalIgnoreCase)) all.Add(Tuple.Create(e.T, (object)e));
            foreach (var x in all.OrderBy(x => x.Item1))   // a stable sort: the log's order within one second
            {
                var d = x.Item2 as DmgEvent;
                if (d != null) pvpFight.Add(d); else pvpFight.Add((PvpEvent)x.Item2);
            }
        }
        public void DemoPvpLines(string pilot, IEnumerable<string> lines)   // selftest: real log lines through the parser
        {
            pvpFight.Clear(); pvpRecapClosed = DateTime.MinValue;
            var objs = lines.Select(l => GameLogParser.ParseLine(l, pilot)).ToList();
            FeedPvp(objs.OfType<DmgEvent>().ToList(), objs.Select(PvpFight.AsPvp).Where(x => x != null).ToList());
        }

        bool ActivatePvpHud(string id)
        {
            if (id.StartsWith("pvp:log:")) { pvpPilot = id.Substring(8); pvpFight.Clear(); return true; }
            if (id == "pvp:recap:close") { if (pvpView != null) pvpView = null; else pvpRecapClosed = pvpFight.Last; return true; }
            if (id == "pvp:recap:prev") { StepPvpFight(-1); return true; }
            if (id == "pvp:recap:next") { StepPvpFight(1); return true; }
            if (id == "pvp:recap:cal") { OpenPvpCalendar(); return true; }
            if (id == "pvp:history:last") { ShowLastPvpFight(); return true; }
            if (id == "pvp:history:cal") { OpenPvpCalendar(); return true; }
            if (id == "pvp:recap:copy" || id == "pvp:recap:shot")
            {
                var keepLive = pvpFight; if (pvpView != null) pvpFight = pvpView;
                try { if (id == "pvp:recap:copy") CopyRecap(); else SaveRecapShot(); } finally { pvpFight = keepLive; }
                return true;
            }
            if (id.StartsWith("pvp:pods:")) { PvpPodSide = id.Substring(9); SaveApp("pvp_pods", PvpPodSide); return true; }
            if (id.StartsWith("pvp:layer:")) { PvpTankLayer = int.Parse(id.Substring(10), CultureInfo.InvariantCulture); SaveApp("pvp_tank_layer", PvpTankLayer); return true; }
            return false;
        }

        static int PvpLayer(FitResult r)
        {
            if (PvpTankLayer >= 0) return PvpTankLayer;
            int best = 0;
            for (int l = 1; l < 3; l++) if (r.Ehp[l] > r.Ehp[best]) best = l;
            return best;
        }
        static string LayerName(int l) { return L.T(l == 0 ? "Shield" : l == 1 ? "Armor" : "Hull"); }
        static readonly Dmg[] PvpTypes = { Dmg.EM, Dmg.Thermal, Dmg.Kinetic, Dmg.Explosive };
        static readonly string[] PvpTypeLabels = { "EM", "THM", "KIN", "EXP" };

        // the screen in PvP mode, in place of the three modules
        void PaintPvp(Graphics g, RectangleF c, DateTime now)
        {
            spots.Clear();
            vortonFx = sbFx = spawnChip = RectangleF.Empty;   // the modules' keys are not on the screen
            pvpContentH = PaintPvpContent(g, c, now) - c.Top;
        }

        // the HUD from the top of the screen down; the bottom of what it drew (the body grows or shrinks to it)
        float PaintPvpContent(Graphics g, RectangleF c, DateTime now)
        {
            if (!PvpDb.Loaded) { PvpDb.BeginLoad(); return PvpDim(g, c, c.Top, PvpDb.Failed ? L.T("The ship database is missing from this build.") : L.T("Loading the ship database…")); }
            EnsurePvp();
            // a past fight's recap (PvpHistory.cs): until closed, or a live fight starts after it was opened
            if (pvpView != null && pvpFight.Last > pvpViewAt && !pvpFight.Over(now)) pvpView = null;
            if (pvpView != null)
            {
                var keepLive = pvpFight; pvpFight = pvpView;
                try { return PaintPvpRecap(g, c, now); } finally { pvpFight = keepLive; }
            }
            if (PvpLogPilot() == null) return PaintPvpPick(g, c);
            if (!Compact && PvpFightRecap && pvpFight.Over(now) && pvpRecapClosed != pvpFight.Last) return PaintPvpRecap(g, c, now);
            // the fight is over and 30 s passed (owner, 28.11.2026): the modules are drawn from an empty fight, as before
            // the first hit; the fight itself stays (the recap, a fight that goes on within 60 s)
            if (!pvpFight.Idle(now)) return PaintPvpModules(g, c, now);
            var keep = pvpFight; pvpFight = pvpIdle;
            try { return PaintPvpModules(g, c, now); } finally { pvpFight = keep; }
        }

        float PaintPvpModules(Graphics g, RectangleF c, DateTime now)
        {
            float gap = U(6), line = Math.Max(1f, U(0.5f));
            Action<float> sep = ly => { using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, ly, c.Width, line); };
            // MY SHIP is the capacitor (owner, 28.11.2026: the resist bars told nothing about the fight). Optional (Modes ->
            // PvP), and only with a fit read: no fit, no block; the screen starts with the next one
            bool ship = PvpMyShip && PvpShipRead();
            float y = ship ? PaintPvpShip(g, c, c.Top, now) : c.Top;
            if (Compact)
            {
                // mini: my capacitor dry is the one line more (the capacitor block has it already)
                var dry = pvpFight.CapEmpty(now);
                if (dry != null && !ship) y = PvpText(g, c, y, L.F("Capacitor empty: {0} did not start", dry.Module), AlarmRed) - U(2);
                if (y > c.Top) { y += gap; sep(y); y += line + gap; }
                y = PaintPvpTargetBars(g, c, y, true);
                y += gap; sep(y); y += line + gap;
                return PaintPvpApplicationMini(g, c, y, now);
            }
            if (PvpFightLines) y = PaintPvpStatus(g, c, ship ? y + U(3) : y, now, !ship);
            if (y > c.Top) { y += gap; sep(y); y += line + gap; }
            y = PaintPvpTarget(g, c, y, now);
            y += gap; sep(y); y += line + gap;
            y = PaintPvpApplication(g, RectangleF.FromLTRB(c.Left, y, c.Right, c.Bottom + U(400)));
            if (!PvpDronesBar) return y;
            y += gap; sep(y); y += line + gap;
            return PaintPvpDrones(g, c, y, now);
        }

        float PvpTitle(Graphics g, RectangleF c, float y, string text)
        {
            Glow(g, text, TitleFont(text, U(7.2f)), BodyTheme.Ink, c.Left, y);
            return y + U(12);
        }
        void PvpRight(Graphics g, RectangleF c, float y, string text, Color col)
        {
            var f = TitleFont(text, U(5.6f));
            float w = g.MeasureString(text.ToUpperInvariant(), f, 1000, StringFormat.GenericTypographic).Width;
            Glow(g, text, f, col, c.Right - w, y + U(1.2f));
        }

        // no log picked: the followed logs as lamps (frame "PvP / Enable · pick a log")
        float PaintPvpPick(Graphics g, RectangleF c)
        {
            float y = PvpTitle(g, c, c.Top, L.T("PvP mode · pick your log"));
            var logs = PvpLogs();
            if (logs.Count == 0) return PvpDim(g, c, y + U(4), L.T("Waiting for the combat log."));
            y += U(2);
            foreach (var p in logs)
            {
                string id = "pvp:log:" + p;
                bool hot = hotSpot == id;
                var row = new RectangleF(c.Left, y, c.Width, U(15));
                if (hot) using (var rp = Round(row, 6)) using (var b = new SolidBrush(Color.FromArgb(22, BodyTheme.Ink))) g.FillPath(b, rp);
                float d = U(5.5f), ly = row.Top + row.Height / 2;
                Lamp(g, row.Left + U(5), ly, d, false);
                var nf = TextFont(p, U(7.5f));
                using (var b = new SolidBrush(hot ? BodyTheme.Ink : BodyTheme.Label)) g.DrawString(p, nf, b, row.Left + U(5) + d + U(6), ly - nf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                spots.Add(Tuple.Create(id, row));
                y += U(17);
            }
            return PvpDim(g, c, y + U(4), L.T("PvP mode reads one log: the character you pick here. Nothing is sent to the game."));
        }

        bool PvpShipRead() { return PvpFitText.Length > 0 && pvpFor == PvpFitText && pvpRes != null && pvpErr == null && pvpRes.CapMax > 0 && pvpRes.CapTauMs > 0; }

        // MY SHIP: the capacitor (owner, 28.11.2026). The log has no capacitor level and not my own modules' use, so no level
        // is shown: the bar is the pressure, neut / nos on me in GJ/s against my peak recharge (from the fit; the client's
        // peak is at 25 % of the capacity: 2.5 x capacity / recharge time). Under it one line, always there: the exact
        // empty from the log (a module did not start: the level the client wrote; or a neut took a quarter of its amount or
        // less), else "the neuts are stronger", else the capacitor from the fit. Checked on the owner's Tholos fight 28.11:
        // a level model was 350-850 GJ off before the first exact point
        float PaintPvpShip(Graphics g, RectangleF c, float y, DateTime now)
        {
            var r = pvpRes;
            var f = pvpFight;
            double peak = 2.5 * r.CapMax / (r.CapTauMs / 1000.0);
            int src; double drain = f.CapIn(now, out src);
            var dry = f.CapEmpty(now);
            double nom; var drained = f.CapDryByNeut(now, out nom);
            bool empty = dry != null || drained != null, over = drain > peak;
            if (!Compact) y = PvpTitle(g, c, y, L.T("My ship") + " · " + r.Ship);
            // the log shows weapons or modules the fit does not have: the capacitor from the fit is not this ship's, so a
            // warning in place of the bar (owner, 29.11.2026)
            var notFit = f.NotInFit(PvpFitText);
            if (notFit.Count > 0)
            {
                if (!Compact) PvpRight(g, c, y - U(12), L.T("Not this fit"), BodyTheme.Accent);
                float yw = y;
                y = PvpText(g, c, y, L.F("The log shows {0}: not in your fit. Paste the fit you fly in Settings, Modes, PvP.", string.Join(", ", notFit.Take(2)) + (notFit.Count > 2 ? " +" + (notFit.Count - 2) : "")), BodyTheme.Accent);
                Tip("notfit", new RectangleF(c.Left, yw, c.Width, y - yw), L.T("The capacitor and the resists of your ship come from the fit in Settings. The log shows weapons or modules that this fit does not have, so these numbers are not for the ship you fly."));
                return y;
            }
            // the right of the title: the exact empty from the log (the level the client wrote, when it did), else "From fit"
            string right = dry != null ? L.F("Capacitor empty · {0} GJ", dry.Amount.ToString("0.#", CultureInfo.InvariantCulture)) : empty ? L.T("Capacitor empty") : L.T("From fit");
            if (!Compact) PvpRight(g, c, y - U(12), right, empty ? AlarmRed : Color.FromArgb(120, BodyTheme.Ink));
            // the bar: 0 to twice the peak recharge; a tick at the peak; the neut pressure as the fill
            float rowH = U(12.5f), cy = y + rowH / 2, lw = U(28), vw = U(52);
            var lf = NornsFonts.Screen(U(6.2f));
            using (var b = new SolidBrush(empty ? AlarmRed : BodyTheme.Label)) g.DrawString(L.T("CAP"), lf, b, c.Left, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            var track = new RectangleF(c.Left + lw, cy - U(2.6f), c.Width - lw - vw - U(4), U(5.2f));
            using (var b = new SolidBrush(Color.FromArgb(18, BodyTheme.Ink))) g.FillRectangle(b, track);
            float scale = (float)(2 * peak);
            var col = empty || over ? AlarmRed : BodyTheme.Accent;
            if (drain > 0)
                using (var b = new SolidBrush(col)) g.FillRectangle(b, track.Left, track.Top, track.Width * (float)Math.Min(1, drain / scale), track.Height);
            float px = track.Left + track.Width / 2;
            using (var pen = new Pen(ModeGreen, Math.Max(1f, U(0.8f)))) g.DrawLine(pen, px, track.Top - U(1.6f), px, track.Bottom + U(1.6f));
            if (empty || over) using (var pen = new Pen(AlarmRed, Math.Max(1f, U(0.8f)))) g.DrawRectangle(pen, track.Left - U(1), track.Top - U(1), track.Width + U(2), track.Height + U(2));
            var vf = NornsFonts.Screen(U(6.2f));
            var vs = (drain > 0 ? "−" + drain.ToString("0.#", CultureInfo.InvariantCulture) : "0") + " / +" + peak.ToString("0.#", CultureInfo.InvariantCulture);
            float tw = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
            using (var b = new SolidBrush(over || empty ? AlarmRed : BodyTheme.Ink)) g.DrawString(vs, vf, b, c.Right - tw, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            y += rowH;
            return y;   // no line under the bar (owner, 28.11.2026): the DPS line right under it
        }

        // a damage type in a ring. state 0: not hitting me (faint), 1: possible (dim), 2: exact (lit), 3: my resist (lit)
        void PvpTypeIcon(Graphics g, float x, float y, float d, Dmg t, int state, bool alarm)
        {
            var col = DamageColor(t);
            var r = new RectangleF(x, y, d, d);
            int fillA = state >= 2 ? 60 : state == 1 ? 30 : 0, ringA = state >= 2 ? 255 : state == 1 ? 160 : 50, glyphA = state >= 2 ? 255 : state == 1 ? 175 : 60;
            Color ring = state == 0 ? BodyTheme.Ink : col, glyph = state == 0 ? BodyTheme.Ink : col;
            if (fillA > 0) using (var b = new SolidBrush(Color.FromArgb(fillA, col))) g.FillEllipse(b, r);
            using (var pen = new Pen(Color.FromArgb(ringA, ring), Math.Max(1f, U(0.6f)))) g.DrawEllipse(pen, r);
            float ic = d * 0.62f;
            using (var b = new SolidBrush(Color.FromArgb(glyphA, glyph))) MaterialIcon.Draw(g, DamageIcon(t), new RectangleF(x + (d - ic) / 2, y + (d - ic) / 2, ic, ic), b);
            if (alarm) using (var pen = new Pen(AlarmRed, Math.Max(1.2f, U(1)))) g.DrawEllipse(pen, RectangleF.Inflate(r, U(1.2f), U(1.2f)));
        }

        // TARGET: the last ship shot, or its wreck
        float PaintPvpTarget(Graphics g, RectangleF c, float y, DateTime now)
        {
            var f = pvpFight;
            if (f.WreckAt != null) f.CheckKills(now);   // shooting a wreck: a killmail may already say it
            string ship = f.WreckAt != null ? f.WreckOf : f.TargetShip;
            double[] tres; int tl = f.WreckAt == null && ship != null ? TargetLayer(ship, out tres) : -1;
            y = PvpTitle(g, c, y, ship != null ? L.T("Target") + " · " + ship + (tl >= 0 ? " · " + LayerName(tl) : "") : f.Target != null ? L.T("Target") + " · " + f.TargetName : L.T("Target"));
            if (f.WreckAt != null && f.TargetKill == null)
                return PvpText(g, c, y, L.F("You are shooting a wreck · {0} volleys since {1}", f.WreckVolleys, f.WreckAt.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), BodyTheme.Accent);
            if (f.WreckAt != null)
            {
                var band = new RectangleF(c.Left, y, c.Width, U(13));
                using (var p = Round(band, 4))
                {
                    using (var b = new SolidBrush(Color.FromArgb(70, AlarmRed))) g.FillPath(b, p);
                    using (var pen = new Pen(AlarmRed, Math.Max(1f, U(0.7f)))) g.DrawPath(pen, p);
                }
                var bt = L.T("Target destroyed").ToUpperInvariant();
                var bf = TitleFont(bt, U(6.4f));
                var bz = g.MeasureString(bt, bf, 1000, StringFormat.GenericTypographic);
                using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(bt, bf, b, band.Left + (band.Width - bz.Width) / 2, band.Top + (band.Height - bz.Height) / 2, StringFormat.GenericTypographic);
                y = band.Bottom + U(4);
                return PvpText(g, c, y, L.F("You are shooting a wreck · {0} volleys since {1}", f.WreckVolleys, f.WreckAt.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), BodyTheme.Accent);
            }
            if (f.Target == null) return PvpDim(g, c, y + U(2), L.T("No target · waiting for the first hit"));
            y = PaintPvpTargetBars(g, c, y, false);
            // my neut gave a quarter of its amount or less: the target's capacitor is empty
            double nominal; var dry = f.TargetCapEmpty(now, out nominal);
            if (dry != null) y = PvpText(g, c, y, L.F("Target capacitor empty: your neut took {0} of {1} GJ", Rnd(dry.Amount), Rnd(nominal)), BodyTheme.Accent);
            return y;
        }

        // the target's tank layer (owner, 28.11.2026): shield or armor, the one with the most EHP of its hull base (uniform
        // damage), as MY SHIP's default; -1: not a ship in the database
        static int TargetLayer(string ship, out double[] res)
        {
            res = null;
            string table;
            var rec = PvpDb.Find(ship, out table);
            var rs = rec != null && table == "ships" ? rec["res"] as Dictionary<string, object> : null;
            if (rs == null) return -1;
            var keys = new[] { "sh", "ar", "hu" };
            double[] hp = rec.ContainsKey("hp") ? PvpDb.Nums(rec["hp"]) : null;
            int best = 0; double bestEhp = -1;
            // shield or armor only: a fit tanks one of them (plates, extenders, hardeners), never the hull; the hull's base
            // HP can be the most (Hecate: hull 1000, armor 700), but its 33 % resists say nothing (owner, 28.11.2026)
            for (int l = 0; l < 3; l++)
            {
                if (!rs.ContainsKey(keys[l]) || (l == 2 && res != null)) continue;
                var v = PvpDb.Nums(rs[keys[l]]);
                double ehp = hp != null && hp.Length > l ? hp[l] / Math.Max(0.01, 1 - v.Average() / 100) : (l == 0 ? 1 : 0);
                if (ehp > bestEhp) { bestEhp = ehp; best = l; res = v; }
            }
            return res == null ? -1 : best;
        }

        // the target's tank layer: per type its hull base resist; SHOOT: the layer's weakest types
        float PaintPvpTargetBars(Graphics g, RectangleF c, float y, bool mini)
        {
            var f = pvpFight;
            if (mini && f.WreckAt != null) return PvpText(g, c, y, f.TargetKill != null ? L.T("Target destroyed") : L.T("You are shooting a wreck"), f.TargetKill != null ? AlarmRed : BodyTheme.Accent);
            if (f.Target == null) return PvpDim(g, c, y, L.T("No target · waiting for the first hit"));
            if (f.TargetShip == null) return PvpDim(g, c, y + (mini ? 0 : U(2)), L.T("NPC: resists unknown."));
            double[] res;
            int layer = TargetLayer(f.TargetShip, out res);
            if (layer < 0) return PvpDim(g, c, y + U(2), L.F("Not in the ship database: {0}", f.TargetShip));
            // with a fit: per type the resist my hits give (owner, 28.11.2026), the hull base where my hits give none
            int[] n; var est = f.TargetResist(PvpFitText, f.TargetShip, out n);
            res = (double[])res.Clone();
            var fromHits = new bool[4];
            for (int k = 0; k < 4; k++) if (!double.IsNaN(est[k])) { res[k] = est[k]; fromHits[k] = true; }
            double m = res.Min();
            var weak = Enumerable.Range(0, 4).Where(k => res[k] <= m + 2.5).ToList();
            // SHOOT and the weakest types, at the right of the title (mini: a row of its own)
            float iy = mini ? y : y - U(12);
            float d = U(9), x = c.Right - d;
            bool any = weak.Count == 4;
            if (any)
            {
                var at = L.T("Any").ToUpperInvariant();
                var af = TitleFont(at, U(5.6f));
                float aw = g.MeasureString(at, af, 1000, StringFormat.GenericTypographic).Width;
                x = c.Right - aw; Glow(g, at, af, BodyTheme.Accent, x, iy + U(1.6f)); x -= U(4);
            }
            else
            {
                // right to left: [icon] EXP  [icon] KIN, each name in its type's colour
                var nf = NornsFonts.Screen(U(6.2f));
                x = c.Right;
                for (int i = weak.Count - 1; i >= 0; i--)
                {
                    int k = weak[i];
                    string tn = PvpTypeLabels[k];
                    float tw = g.MeasureString(tn, nf, 1000, StringFormat.GenericTypographic).Width;
                    x -= tw;
                    using (var b = new SolidBrush(DamageColor(PvpTypes[k]))) g.DrawString(tn, nf, b, x, iy + (d - nf.GetHeight(g)) / 2, StringFormat.GenericTypographic);
                    x -= d + U(2);
                    PvpTypeIcon(g, x, iy, d, PvpTypes[k], 3, false);
                    x -= U(5);
                }
                x += U(5) - d;   // as the old layout: x is one icon left of the last drawn
            }
            var st = L.T("Shoot").ToUpperInvariant();
            var sf = TitleFont(st, U(5.6f));
            float sw = g.MeasureString(st, sf, 1000, StringFormat.GenericTypographic).Width;
            Glow(g, st, sf, BodyTheme.Accent, x - sw + (any ? 0 : d - U(1)) - U(2), iy + U(1.6f));
            if (!mini) return PaintPvpTargetRows(g, c, y, res, weak, fromHits);
            // mini: the layer's name and one segmented bar, each type's cell as wide as the damage it lets through
            y += U(12);
            // the label as CAP's (owner, 28.11.2026: one font and one bar start for CAP, ARM, APP)
            var lf = NornsFonts.Screen(U(6.2f));
            float bx = c.Left + U(28), bw = c.Right - bx, gapW = U(2), rowH = U(9);
            string[] heads = { L.T("SHD"), L.T("ARM"), L.T("STR") };
            float cy = y + rowH / 2;
            using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(heads[layer], lf, b, c.Left, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            double through = res.Sum(v => 100 - v);
            float x2 = bx, avail = bw - 3 * gapW;
            for (int k = 0; k < 4; k++)
            {
                float w = through <= 0 ? avail / 4 : (float)(avail * (100 - res[k]) / through);
                if (w < U(1.5f)) w = U(1.5f);
                using (var p = Round(new RectangleF(x2, cy - U(2.8f), w, U(5.6f)), 1.5f)) using (var b = new SolidBrush(Color.FromArgb(205, DamageColor(PvpTypes[k])))) g.FillPath(b, p);
                x2 += w + gapW;
            }
            return y + rowH;
        }

        // TARGET (owner, 28.11.2026): the layer's 4 types in one row. The bar: each type's cell as wide as the damage it
        // lets through (100 - resist), so the weak type is the wide one; under it per type: the icon (lit when I hit the
        // target with it; a green ring: my exact type on a weakest resist), the name, the resist (MIN: the weakest)
        float PaintPvpTargetRows(Graphics g, RectangleF c, float y, double[] res, List<int> weakest, bool[] fromHits)
        {
            var outg = pvpFight.Outgoing(DemoNow ?? DateTime.UtcNow);
            bool even = weakest.Count == 4;
            float barH = U(7), gapW = U(2), x = c.Left, avail = c.Width - 3 * gapW;
            double through = res.Sum(v => 100 - v);
            y += U(1);
            for (int k = 0; k < 4; k++)
            {
                float w = through <= 0 ? avail / 4 : (float)(avail * (100 - res[k]) / through);
                if (w < U(2)) w = U(2);
                var cell = new RectangleF(x, y, w, barH);
                using (var p = Round(cell, 2)) using (var b = new SolidBrush(Color.FromArgb(215, DamageColor(PvpTypes[k])))) g.FillPath(b, p);
                if (!even && weakest.Contains(k))
                    using (var p = Round(RectangleF.Inflate(cell, U(1), U(1)), 3)) using (var pen = new Pen(BodyTheme.Accent, Math.Max(1f, U(0.8f)))) g.DrawPath(pen, p);
                x += w + gapW;
            }
            y += barH + U(4);
            // the legend: 4 equal columns
            float colW = c.Width / 4, d = U(9), rowH = U(11);
            var lf = NornsFonts.Screen(U(5.8f)); var vf = NornsFonts.Screen(U(6.4f)); var mf = NornsFonts.Screen(U(4.4f));
            float cy = y + rowH / 2;
            for (int k = 0; k < 4; k++)
            {
                float cx = c.Left + k * colW;
                bool weak = !even && weakest.Contains(k);
                PvpTypeIcon(g, cx, cy - d / 2, d, PvpTypes[k], outg[k], false);
                if (weak && outg[k] == 2) using (var pen = new Pen(ModeGreen, Math.Max(1.2f, U(1)))) g.DrawEllipse(pen, RectangleF.Inflate(new RectangleF(cx, cy - d / 2, d, d), U(1.2f), U(1.2f)));
                // icon, name and resist in one line (owner, 28.11.2026); MIN after them when the column has room
                float tx = cx + d + U(3);
                using (var b = new SolidBrush(weak || outg[k] == 2 ? BodyTheme.Ink : BodyTheme.Label)) g.DrawString(PvpTypeLabels[k], lf, b, tx, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                tx += g.MeasureString(PvpTypeLabels[k], lf, 1000, StringFormat.GenericTypographic).Width + U(2.5f);
                var vs = (fromHits[k] ? "≈" : "") + Math.Round(res[k]) + "%";
                using (var b = new SolidBrush(weak ? BodyTheme.Accent : BodyTheme.Ink)) g.DrawString(vs, vf, b, tx, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                if (weak)
                {
                    tx += g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width + U(2);
                    var mt = L.T("Min").ToUpperInvariant();
                    if (tx + g.MeasureString(mt, mf, 1000, StringFormat.GenericTypographic).Width < cx + colW - U(1))
                        using (var b = new SolidBrush(BodyTheme.Accent)) g.DrawString(mt, mf, b, tx, cy - mf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                }
            }
            return y + rowH;   // no note (owner, 28.11.2026)
        }

        // APPLICATION's rows: one per weapon group of my fit (owner, 28.11.2026: 4 rows left a black area under one gun),
        // and per drone type when the drones bar is off; 1 with no fit. The fit does not change in a fight: no jump
        static int AppRowsMax { get { return Tune.PvpAppRows.I; } }   // owner, 28.11.2026: 3 weapon groups at most, mostly one (Tuning)
        string appRowsFor; int appRowsFit;
        int AppRowsOfFit()
        {
            string text = PvpFitText ?? "";
            if (appRowsFor == text + "|" + PvpDronesBar + "|" + AppRowsMax) return appRowsFit;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (text.Length > 0 && PvpDb.Loaded)
                    foreach (var l in PvpFit.Parse(text).Lines)
                    {
                        if (l.Offline || string.IsNullOrEmpty(l.Name)) continue;
                        string table; PvpDb.Find(l.Name, out table);
                        if ((table == "weapons" && !l.Stack) || (table == "drones" && l.Stack && !PvpDronesBar)) names.Add(l.Name);
                    }
            }
            catch { names.Clear(); }
            appRowsFor = text + "|" + PvpDronesBar + "|" + AppRowsMax; appRowsFit = Math.Max(1, Math.Min(AppRowsMax, names.Count));
            return appRowsFit;
        }

        // APPLICATION: hit quality per weapon this fight, Wrecks (white) to Misses (dark). A fixed height (owner, 28.11.2026:
        // the screen must not jump): the title, a row per weapon group of the fit and the hint's two lines are always there
        float PaintPvpApplication(Graphics g, RectangleF c)
        {
            float y = PvpTitle(g, c, c.Top, L.T("Application"));
            float rowH = U(11), nameW = c.Width * 0.42f, vw = U(24);
            var hfnt = TextFont("Ag", U(6.8f));
            var ws = pvpFight.Application(PvpDronesBar, DemoNow ?? DateTime.UtcNow);   // the drones bar shows the drones
            // a weapon not in the fit (another fit flown, no fit): its row is added
            int AppRows = Math.Min(AppRowsMax, Math.Max(AppRowsOfFit(), ws.Count));
            float rowsTop = y, hintTop = rowsTop + AppRows * rowH + U(2), hintH = hfnt.GetHeight(g), bottom = hintTop + hintH + U(3);   // one line (owner, 28.11.2026)
            string hint = null; bool warn = false;
            if (ws.Count == 0) { hintTop = PvpDim(g, c, y + U(2), L.T("No shots yet")) - U(1); hint = L.T("Green: good hits · red: misses"); }
            else
            {
                // the shots of the last AppS of the weapons still shooting; none: a dash
                var all = new int[7];
                foreach (var w in ws.Where(x => x.Active)) for (int i = 0; i < 7; i++) all[i] += w.Recent[i];
                var tf = NornsFonts.Screen(U(8.2f));
                var ts = all.Sum() > 0 ? Math.Round(PvpFight.Good(all) * 100) + "%" : "—";
                float tw = g.MeasureString(ts, tf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(all.Sum() > 0 ? BodyTheme.Ink : Color.FromArgb(120, BodyTheme.Ink))) g.DrawString(ts, tf, b, c.Right - tw, y - U(13), StringFormat.GenericTypographic);
                var vf = NornsFonts.Screen(U(6.4f));
                foreach (var w in ws.Take(AppRows))
                {
                    float cy = y + rowH / 2;
                    // a weapon that stopped: its fight's bar faded, a dash, the name dim
                    var cnt = w.Active ? w.Recent : w.Count;
                    var nf = TextFont(w.Name, U(6.8f));
                    using (var b = new SolidBrush(w.Active ? BodyTheme.Label : Color.FromArgb(110, BodyTheme.Ink)))
                        g.DrawString(w.Name, nf, b, new RectangleF(c.Left, cy - nf.GetHeight(g) / 2, nameW - U(4), nf.GetHeight(g) + U(1)),
                            new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    float bx = c.Left + nameW, bw = c.Right - vw - U(4) - bx, x = bx;
                    int n = cnt.Sum();
                    for (int i = 0; i < 7 && n > 0; i++)
                    {
                        if (cnt[i] == 0) continue;
                        float sw = bw * cnt[i] / n;
                        using (var b = new SolidBrush(w.Active ? QualityColors[i] : Color.FromArgb(70, QualityColors[i]))) g.FillRectangle(b, x, cy - U(2.8f), sw, U(5.6f));
                        x += sw;
                    }
                    var vs = w.Active ? Math.Round(PvpFight.Good(cnt) * 100) + "%" : "—";
                    float vw2 = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
                    using (var b = new SolidBrush(w.Active ? QualityColor(PvpFight.Good(cnt)) : Color.FromArgb(110, BodyTheme.Ink))) g.DrawString(vs, vf, b, c.Right - vw2, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                    // the hint: the first weapon with many weak hits or misses (2 shots at least, owner 28.11.2026)
                    if (!warn && w.Active && n >= 2)
                    {
                        int weakPct = (int)Math.Round(100.0 * (cnt[4] + cnt[5]) / n), missPct = (int)Math.Round(100.0 * cnt[6] / n);
                        if (missPct >= 35) { hint = L.F("{0}: {1}% misses · out of range", w.Name, missPct); warn = true; }
                        else if (weakPct >= 35) { hint = L.F("{0}: {1}% glances · fast or far", w.Name, weakPct); warn = true; }
                    }
                    y += rowH;
                }
                if (!warn) hint = ws.Count > AppRows ? L.F("{0} more weapons not shown", ws.Count - AppRows) : L.T("Green: good hits · red: misses");
            }
            // the hint under the rows, two lines at most (the text is cut); the block's bottom does not change
            if (ws.Count > 0) hintTop = y + U(2);
            var hf = TextFont(hint, U(6.8f));
            using (var b = new SolidBrush(warn ? BodyTheme.Accent : Color.FromArgb(120, BodyTheme.Ink)))
                g.DrawString(hint, hf, b, new RectangleF(c.Left, hintTop, c.Width, hintH + U(0.5f)), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            return bottom;
        }

        // APPLICATION in the mini view (owner, 28.11.2026), as its CAP and ARM rows: APP in the label column, then per weapon
        // group the short name, the quality bar of the last AppS and the %; a weapon that stopped: faded, a dash. The rows
        // of the fit are always there (no jump); no title, no hint
        float PaintPvpApplicationMini(Graphics g, RectangleF c, float y, DateTime now)
        {
            var ws = pvpFight.Application(PvpDronesBar, now);
            int rows = Math.Min(AppRowsMax, Math.Max(AppRowsOfFit(), ws.Count));
            var lf = NornsFonts.Screen(U(6.2f)); var vf = NornsFonts.Screen(U(6.2f));   // as CAP
            float rowH = U(9), bx = c.Left + U(28), vw = U(20), nameW = (c.Right - vw - bx) * 0.36f;
            var dim = Color.FromArgb(110, BodyTheme.Ink);
            using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(L.T("APP"), lf, b, c.Left, y + rowH / 2 - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            for (int r = 0; r < rows; r++)
            {
                float cy = y + rowH / 2;
                var w = r < ws.Count ? ws[r] : null;
                float x = bx + nameW, bw = c.Right - vw - U(4) - x;
                // the track under the bar
                using (var b = new SolidBrush(Color.FromArgb(18, BodyTheme.Ink))) g.FillRectangle(b, x, cy - U(2.8f), bw, U(5.6f));
                string vs = "—"; Color vc = dim;
                if (w != null)
                {
                    var name = w.Name;   // the full name, cut at the end (an abbreviation lost the calibre: "1L AutoCannon I")
                    var nf = TextFont(name, U(6));
                    using (var b = new SolidBrush(w.Active ? BodyTheme.Label : dim))
                        g.DrawString(name, nf, b, new RectangleF(bx, cy - nf.GetHeight(g) / 2, nameW - U(3), nf.GetHeight(g) + U(1)),
                            new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    var cnt = w.Active ? w.Recent : w.Count;
                    int n = cnt.Sum();
                    for (int i = 0; i < 7 && n > 0; i++)
                    {
                        if (cnt[i] == 0) continue;
                        float sw = bw * cnt[i] / n;
                        using (var b = new SolidBrush(w.Active ? QualityColors[i] : Color.FromArgb(70, QualityColors[i]))) g.FillRectangle(b, x, cy - U(2.8f), sw, U(5.6f));
                        x += sw;
                    }
                    if (w.Active && n > 0) { vs = Math.Round(PvpFight.Good(cnt) * 100) + "%"; vc = QualityColor(PvpFight.Good(cnt)); }
                }
                float vw2 = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(vc)) g.DrawString(vs, vf, b, c.Right - vw2, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                y += rowH;
            }
            return y;
        }

        // hit quality colours, Wrecks to Misses (owner, 28.11.2026): good hits green (ModeGreen and lighter), Hits olive,
        // Glances amber, Grazes orange, Misses the interface's one red; the yellow accent stays for the marks
        static readonly Color[] QualityColors =
        {
            Color.FromArgb(132, 214, 92), Color.FromArgb(108, 192, 74), Color.FromArgb(86, 168, 56), Color.FromArgb(138, 156, 58),
            Color.FromArgb(222, 158, 44), Color.FromArgb(220, 104, 40), BodyTheme.Alarm,
        };
        static Color QualityColor(double good) { return good >= 0.75 ? ModeGreen : good >= 0.5 ? Color.FromArgb(222, 158, 44) : AlarmRed; }

        static string Rnd(double v) { return Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "); }
        static string MinSec(TimeSpan t) { return (int)t.TotalMinutes + ":" + t.Seconds.ToString("00", CultureInfo.InvariantCulture); }

        // one status row: a short label, the text, a value at the right
        float PvpRow(Graphics g, RectangleF c, float y, string label, string text, Color textCol, string right, Color rightCol)
        {
            float rowH = U(11), cy = y + rowH / 2, lw = U(28);
            var lf = NornsFonts.Screen(U(5.2f));
            if (!string.IsNullOrEmpty(label))
                using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(label, lf, b, c.Left, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            float rw = 0;
            if (!string.IsNullOrEmpty(right))
            {
                var vf = NornsFonts.Screen(U(6.4f));
                rw = g.MeasureString(right, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(rightCol)) g.DrawString(right, vf, b, c.Right - rw, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            }
            var tf = TextFont(text, U(6.6f));
            using (var b = new SolidBrush(textCol))
                g.DrawString(text, tf, b, new RectangleF(c.Left + lw, cy - tf.GetHeight(g) / 2, c.Width - lw - rw - U(6), tf.GetHeight(g) + U(1)),
                    new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            return y + rowH;
        }

        // under MY SHIP: damage in / out (5 s), the capacitor (neut and nos on me, my capacitor dry), remote reps, spool-up
        float PaintPvpStatus(Graphics g, RectangleF c, float y, DateTime now, bool capRow = true)
        {
            var f = pvpFight;
            var dim = Color.FromArgb(120, BodyTheme.Ink);
            // DPS: what I deal only (owner, 28.11.2026; a client can filter out the received damage: one owner's log had none)
            double dout = f.OutDps(now);
            y = PvpRow(g, c, y, L.T("DPS"), L.T("Your damage, by weapon cycles"), dout > 0 ? BodyTheme.Label : dim, Rnd(dout), dout > 0 ? BodyTheme.Ink : dim);

            int src; double capIn = f.CapIn(now, out src);
            var dry = f.CapEmpty(now);
            if (capRow) y = PvpRow(g, c, y, L.T("CAP"), capIn > 0 ? L.F("Neut / nos on you ×{0}", src) : L.T("No neut on you"), capIn > 0 ? BodyTheme.Accent : dim,
                capIn > 0 ? L.F("−{0} GJ/s", capIn.ToString("0.#", CultureInfo.InvariantCulture)) : "", BodyTheme.Accent);
            double nom; var drained = f.CapDryByNeut(now, out nom);
            if (!capRow) { }
            else if (dry != null) y = PvpText(g, c, y, L.F("Capacitor empty: {0} did not start", dry.Module), AlarmRed);
            else if (drained != null) y = PvpText(g, c, y, L.F("Capacitor empty: a neut on you took {0} of {1} GJ", Rnd(drained.Amount), Rnd(nom)), AlarmRed);

            List<string> by; string layer; double rin = f.RepsIn(now, out by, out layer);
            double rcap = f.RemoteCapIn(now);
            string to, layerOut; bool full; double rout = f.RepsOut(now, out to, out layerOut, out full);
            string lab = L.T("REPS");
            if (by.Count > 0 || rcap > 0)
            {
                var t = by.Count > 0 ? L.F("On you by {0}", string.Join(", ", by)) : L.T("Capacitor on you");
                if (by.Count > 0 && rin <= 0) t += " · " + L.F("{0} not touched", L.T(Cap(layer)));   // reps of 0: that layer is full
                if (rcap > 0) t += " · " + L.F("cap +{0} GJ/s", rcap.ToString("0.#", CultureInfo.InvariantCulture));
                y = PvpRow(g, c, y, lab, t, ModeGreen, by.Count > 0 ? L.F("+{0} HP/s", Rnd(rin)) : "", ModeGreen); lab = "";
            }
            if (to != null)
                y = PvpRow(g, c, y, lab, full ? L.F("Yours on {0} · {1} not touched", to, L.T(Cap(layerOut))) : L.F("Yours on {0}", to), BodyTheme.Label,
                    L.F("+{0} HP/s", Rnd(rout)), BodyTheme.Ink);

            lab = L.T("SPOOL");
            foreach (var s in f.Spools(now).Take(2))
            {
                y = PvpRow(g, c, y, lab, s.In ? L.F("{0} on you · {1}", s.Weapon, s.Who) : L.F("Your {0}", s.Weapon), s.In ? (s.Pct >= 0.5 ? AlarmRed : BodyTheme.Accent) : BodyTheme.Label,
                    Math.Round(s.Pct * 100) + "%", s.In && s.Pct >= 0.5 ? AlarmRed : BodyTheme.Ink);
                lab = "";
            }
            return y;
        }
        static string Cap(string s) { return string.IsNullOrEmpty(s) ? "Armor" : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // a drone's short name (owner, 28.11.2026): a prefix of two words or more in initials ("Caldari Navy Hornet" -> "CN
        // Hornet"), the tech level kept ("Hobgoblin II")
        static string ShortDrone(string name)
        {
            var w = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            string tech = w.Count > 1 && (w[w.Count - 1] == "I" || w[w.Count - 1] == "II") ? w[w.Count - 1] : null;
            if (tech != null) w.RemoveAt(w.Count - 1);
            if (w.Count >= 3) w = new List<string> { string.Concat(w.Take(w.Count - 1).Select(x => char.ToUpperInvariant(x.TrimStart('\'')[0]))), w[w.Count - 1] };
            return string.Join(" ", w) + (tech != null ? " " + tech : "");
        }

        // DRONES (Modes -> PvP "Drones bar"), as APPLICATION (owner, 28.11.2026): two rows always there, mine and the enemy's
        // on me. Per row: who (YOURS / ENEMY), the damage types the drone deals, its short name and how many hit now (of
        // the most seen), the hit quality bar in its colours, DPS in the quality's colour. The title: my drones' DPS
        float PaintPvpDrones(Graphics g, RectangleF c, float y, DateTime now)
        {
            var mineRows = pvpFight.Drones(now, true);
            y = PvpTitle(g, c, y, L.T("Drones"));
            double total = mineRows.Where(d => d.Active).Sum(d => d.Dps);
            if (total > 0)
            {
                var tf = NornsFonts.Screen(U(8.2f));
                var ts = Rnd(total) + "/s";
                float tw = g.MeasureString(ts, tf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(ts, tf, b, c.Right - tw, y - U(13), StringFormat.GenericTypographic);
            }
            var dim = Color.FromArgb(120, BodyTheme.Ink);
            float rowH = U(11), nameW = c.Width * 0.42f, vw = U(24), lw = U(24), ic = U(7);
            var lf = NornsFonts.Screen(U(5.2f)); var vf = NornsFonts.Screen(U(6.4f));
            for (int side = 0; side < 2; side++)
            {
                bool mine = side == 0;
                var rows = mine ? mineRows : pvpFight.Drones(now, false);
                var d = rows.FirstOrDefault();
                float cy = y + rowH / 2, x = c.Left;
                using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(mine ? L.T("YOURS") : L.T("ENEMY"), lf, b, x, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                x += lw;
                if (d == null)
                {
                    var nt = mine ? L.T("No hits by your drones") : L.T("No drone hits on you");
                    var nf0 = TextFont(nt, U(6.8f));
                    using (var b = new SolidBrush(dim)) g.DrawString(nt, nf0, b, x, cy - nf0.GetHeight(g) / 2, StringFormat.GenericTypographic);
                    y += rowH; continue;
                }
                // the damage types the drone deals
                for (int k = 0; k < 4; k++)
                    if (d.Types[k] > 0) { PvpTypeIcon(g, x, cy - ic / 2, ic, PvpTypes[k], d.Active ? 2 : 1, false); x += ic + U(1.5f); }
                x += U(2);
                string count = d.Active ? (d.Now < d.Peak ? "×" + d.Now + "/" + d.Peak : "×" + d.Now) : L.T("stopped");
                string name = ShortDrone(d.Name) + " " + count + (rows.Count > 1 ? " +" + (rows.Count - 1) : "");
                var nf = TextFont(name, U(6.8f));
                using (var b = new SolidBrush(d.Active && d.Now < d.Peak ? BodyTheme.Accent : d.Active ? BodyTheme.Label : dim))
                    g.DrawString(name, nf, b, new RectangleF(x, cy - nf.GetHeight(g) / 2, c.Left + nameW - U(4) - x, nf.GetHeight(g) + U(1)),
                        new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                // the hit quality bar, as APPLICATION
                float bx = c.Left + nameW, bw = c.Right - vw - U(4) - bx, sx = bx;
                int n = d.Count.Sum();
                for (int i = 0; i < 7 && n > 0; i++)
                {
                    if (d.Count[i] == 0) continue;
                    float sw = bw * d.Count[i] / n;
                    using (var b = new SolidBrush(d.Active ? QualityColors[i] : Color.FromArgb(90, QualityColors[i]))) g.FillRectangle(b, sx, cy - U(2.8f), sw, U(5.6f));
                    sx += sw;
                }
                var vs = d.Active ? Rnd(d.Dps) + "/s" : "—";
                float vw2 = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(d.Active ? QualityColor(PvpFight.Good(d.Count)) : dim)) g.DrawString(vs, vf, b, c.Right - vw2, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                y += rowH;
            }
            return y;
        }

        // the fight is over: the recap card in place of the HUD until the next fight or Close (Modes -> PvP "Fight recap")
        bool recapShooting;                 // the recap drawn for its picture: no keys, the whole timeline
        // the recap's timeline scrolls when it has more rows than Tuning "Recap timeline rows" (owner, 29.11.2026)
        float recapTlScroll, recapTlMax, recapTlRow; RectangleF recapTlView; DateTime recapTlFor;
        bool ScrollRecap(Point p, int delta)
        {
            if (!Pvp || settingsOpen || recapTlMax <= 0 || !recapTlView.Contains(p)) return false;
            recapTlScroll = Math.Max(0, Math.Min(recapTlMax, recapTlScroll - Math.Sign(delta) * recapTlRow));
            return true;
        }
        // the PvP body's height for a HUD of h px (Body.cs DesiredHeight)
        int PvpBodyH(float h) { return (int)Math.Round(h + U(Pad + StripH + Gap + 4 + 9 + 8 + 4 + BandH)); }
        string recapMsg; bool recapMsgBad; DateTime recapMsgAt;
        void RecapNote(string text, bool bad) { recapMsg = text; recapMsgBad = bad; recapMsgAt = DateTime.UtcNow; }

        // the recap as text (the copy key): the same numbers as the card, one fact per line
        // "≈ EM 73% · KIN 84%": the resists of the last ship shot, from my hits; null: no fit, or no type known
        string RecapResists()
        {
            var f = pvpFight;
            string ship = f.FoeShip;
            if (ship == null) return null;
            int[] n; var est = f.TargetResist(PvpFitText, ship, out n);
            var parts = Enumerable.Range(0, 4).Where(k => !double.IsNaN(est[k])).Select(k => PvpTypeLabels[k] + " " + Math.Round(est[k]) + "%").ToList();
            return parts.Count == 0 ? null : ship + " · ≈ " + string.Join(" · ", parts);
        }

        // which skills the raw damage used: the pilot's from EVE (ESI), or all at V
        string RecapSkillsNote()
        {
            var me = pvpFight.Events.FirstOrDefault(e => e.Out);
            return Esi.SkillsFor(me != null ? me.Pilot : null) != null
                ? L.T("Applied: your damage / the fit's raw damage, your skills and implants from EVE.")
                : L.T("Applied: your damage / the fit's raw damage, skills at V.");
        }

        // the recap's outcome line, its colour and tip: from EVE killmails only (owner, 29.11.2026)
        string RecapOutcome(DateTime now, out Color col, out string tip)
        {
            var f = pvpFight;
            f.CheckKills(now);
            string foe = f.Foe ?? f.Target;
            string who = foe != null ? " · " + PvpFight.Who(foe) : "";
            col = Color.FromArgb(150, BodyTheme.Ink);
            switch (f.KillState)
            {
                case Esi.KillState.Found:
                    col = BodyTheme.Accent;
                    if (f.Kills.Count > 1)
                    {
                        int fb = f.Kills.Count(k => k.FinalBlow);
                        tip = L.T("The result: EVE killmails show this many ships destroyed in this fight, with you on each kill. The timeline lists each one at its killmail's time, with your damage on it and FB where you dealt the final blow.");
                        return L.F("{0} ships destroyed", f.Kills.Count) + (fb > 0 ? " · " + L.F("final blows: {0}", fb) : "");
                    }
                    if (f.TargetKill != null)
                    {
                        tip = L.T("The result: an EVE killmail shows the target's ship destroyed, with you on the kill.");
                        return L.T("Target destroyed") + " · " + PvpFight.KillWho(f.TargetKill);
                    }
                    tip = L.T("The result: an EVE killmail shows a kill with you in this fight, but not of the ship you shot last.");
                    return L.T("Kill") + " · " + PvpFight.KillWho(f.Kills[f.Kills.Count - 1]);
                case Esi.KillState.Checking:
                    tip = L.F("The result: the app reads your EVE killmails once a minute for {0} min after the fight. EVE gives a kill up to 5 min late.", (int)Esi.KillWatchMin);
                    return L.T("Checking EVE killmails") + who;
                case Esi.KillState.None:
                    tip = L.T("The result: your EVE killmails have no kill in this fight. The name is the pilot and ship you shot last.");
                    return L.T("No kill") + who;
                case Esi.KillState.NoScope:
                    tip = L.T("The result is not known: your EVE login is from before kills were read. Log in with EVE again (Settings, Modes, PvP, Skills).");
                    return L.T("Kill unknown · log in with EVE again") + who;
                default:
                    tip = L.T("The result is not known: only an EVE killmail shows a kill. Log in with EVE (Settings, Modes, PvP, Skills) to see it here.");
                    return L.T("Kill unknown · log in with EVE") + who;
            }
        }

        // my own ship's killmail in this fight: null when none
        string RecapLoss()
        {
            var l = pvpFight.Loss;
            return l == null ? null : L.T("Your ship destroyed") + " · " + (PvpDb.NameOf(l.ShipType) ?? "#" + l.ShipType);
        }

        string RecapText()
        {
            var f = pvpFight;
            var sb = new System.Text.StringBuilder();
            var len = f.Last - f.First;
            sb.AppendLine(L.T("Fight recap") + " · " + MinSec(len) + " · " + f.First.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " EVE" + (pvpView != null && pvpViewRef != null ? " · " + pvpViewRef.Pilot : ""));
            Color oc; string ot;
            sb.AppendLine(RecapOutcome(DemoNow ?? DateTime.UtcNow, out oc, out ot));
            if (RecapLoss() != null) sb.AppendLine(RecapLoss());
            var sums = f.WeaponSums();
            double dealt = sums.Sum(w => w.Dmg), secs = Math.Max(1, len.TotalSeconds);
            var gun = new int[7]; var dr = new int[7];
            foreach (var w in sums) for (int i = 0; i < 7; i++) (w.Drone ? dr : gun)[i] += w.Count[i];
            Func<int[], string> pct = q => q.Sum() > 0 ? Math.Round(PvpFight.Good(q) * 100) + "%" : "—";
            sb.AppendLine(L.T("Dealt") + ": " + Rnd(dealt) + " (" + Rnd(dealt / secs) + "/s) · " + L.T("Peak DPS") + ": " + Rnd(f.PeakDps()) + " (" + L.T("Best 2 cycles") + ")");
            sb.AppendLine(L.T("Weapons") + ": " + pct(gun) + " (" + L.F("Shots: {0}", gun.Sum()) + ") · " + L.T("Drones") + ": " + pct(dr) + " (" + L.F("Shots: {0}", dr.Sum()) + ")");
            sb.AppendLine();
            foreach (var ev in f.Timeline())
                sb.AppendLine("+" + MinSec(ev.Item1 - f.First) + "  " + (ev.Item3 == null ? ev.Item2 : ev.Item2 + " · " + ev.Item3) + (ev.Item4 != null ? " · " + ev.Item4 : ""));
            if (sums.Count > 0)
            {
                sb.AppendLine();
                var applied = f.AppliedBy(PvpFitText);
                bool hasApp = applied.Count > 0;
                sb.AppendLine(L.T("YOU") + ": " + L.T("DMG") + (hasApp ? " · " + L.T("APPLIED") : "") + " · " + L.T("SHOTS") + " · " + L.T("QUALITY") + " · " + L.T("MAX"));
                foreach (var w in sums)
                {
                    PvpFight.AppliedRow ar;
                    string a = !hasApp ? "" : " · " + (applied.TryGetValue(w.Name, out ar) ? Math.Round(ar.Pct * 100) + "%" : "—");
                    sb.AppendLine(w.Name + " · " + Rnd(w.Dmg) + a + " · " + w.Count.Sum() + " · " + Math.Round(PvpFight.Good(w.Count) * 100) + "% · " + Rnd(w.Max));
                }
                if (hasApp) sb.AppendLine(RecapSkillsNote());
                string tres = RecapResists();
                if (tres != null) sb.AppendLine(L.T("TARGET") + ": " + tres);
            }
            var caps = f.CapOnMe();
            if (caps.Count > 0)
            {
                sb.AppendLine();
                foreach (var x in caps) sb.AppendLine(L.T("ON YOU") + ": " + x.Item1 + " · " + L.F("{0} GJ · {1}×", Rnd(x.Item2), x.Item3));
            }
            sb.AppendLine();
            sb.Append(L.T("Numbers are from your log only.") + " · " + AppInfo.Name);
            return sb.ToString();
        }
        void CopyRecap()
        {
            try { System.Windows.Forms.Clipboard.SetText(RecapText()); RecapNote(L.T("Copied"), false); }
            catch (Exception) { RecapNote(L.T("Not copied"), true); }
        }
        // the picture: the window as it is, without the keys, to Pictures\The Norns
        public static string RecapShotDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), AppInfo.Name); } }
        // the recap's picture: no keys, the whole timeline, the body as tall as that needs
        internal Bitmap RecapPicture()
        {
            string keepHot = hotSpot; var keepSize = Size; recapShooting = true; hotSpot = null;
            try
            {
                Draw().Dispose();
                int h = PvpBodyH(pvpContentH);
                if (h != Height) Size = new Size(Width, h);
                return Draw();
            }
            finally { recapShooting = false; hotSpot = keepHot; if (Size != keepSize) Size = keepSize; }
        }
        void SaveRecapShot()
        {
            try
            {
                Directory.CreateDirectory(RecapShotDir);
                // a new name for each picture (owner, 29.11.2026: a second save of the same fight replaced the first): the
                // fight's start, then a random part; a name that is there already gets a new random part
                string file;
                do file = Path.Combine(RecapShotDir, "Fight recap " + pvpFight.First.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + " " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".png");
                while (File.Exists(file));
                // the picture holds the whole timeline (owner, 29.11.2026): one frame to measure it, then the body at that
                // height for the picture only, and back
                using (var bm = RecapPicture()) bm.Save(file, System.Drawing.Imaging.ImageFormat.Png);
                RecapNote(L.T("Saved to Pictures"), false);
            }
            catch (Exception) { RecapNote(L.T("Not saved"), true); }
        }

        // tips (owner, 29.11.2026: each recap value explained in plain words for players): a "tip:" spot holds no action;
        // the mouse resting on it shows its text (Body.cs OnMouseMove, as the other tips: after a short rest)
        readonly Dictionary<string, string> tipTexts = new Dictionary<string, string>();
        void Tip(string id, RectangleF r, string text)
        {
            if (recapShooting || r.Width <= 0 || r.Height <= 0) return;
            spots.Add(Tuple.Create("tip:" + id, r));
            tipTexts["tip:" + id] = text;
        }
        string PvpTip(string spot)
        {
            if (spot == null) return null;
            string t = null;
            if (spot == "pvp:recap:copy") t = L.T("Copy the recap as text, to paste it in a chat or a note.");
            else if (spot == "pvp:recap:shot") t = L.T("Save a picture of the recap in Pictures\\The Norns.");
            else if (spot == "pvp:recap:close") t = pvpView != null ? L.T("Close this past fight's recap: the HUD again.") : L.T("Close the recap. The next fight opens a new one.");
            else if (spot == "pvp:recap:prev") t = L.T("The fight before this one in your logs.");
            else if (spot == "pvp:recap:next") t = L.T("The next fight in your logs.");
            else if (spot == "pvp:recap:cal" || spot == "pvp:history:cal") t = L.T("Pick a day on the calendar: its last fight's recap. A dot marks a day with a fight.");
            else if (spot == "pvp:history:last") t = L.T("The recap of your last fight with other pilots, from your EVE logs. The arrows on the recap step through your fights.");
            else if (spot.StartsWith("tip:", StringComparison.Ordinal)) tipTexts.TryGetValue(spot, out t);
            return t == null ? null : WrapTip(t, 56);
        }
        // a tip in lines of n characters at most (the Windows tip does not wrap)
        static string WrapTip(string text, int n)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var para in text.Split('\n'))
            {
                int len = 0;
                foreach (var w in para.Split(' '))
                {
                    if (len > 0 && len + 1 + w.Length > n) { sb.Append('\n'); len = 0; }
                    else if (len > 0) { sb.Append(' '); len++; }
                    sb.Append(w); len += w.Length;
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }
        // the timeline event's explanation, by its English name
        static string EventTip(string shown)
        {
            var tips = new[]
            {
                Tuple.Create("Enemy lands", "The enemy ship came out of warp near you. The time counts from here."),
                Tuple.Create("Fight start", "The first combat line in your log for this fight."),
                Tuple.Create("First hit by you", "Your first damage on the target, and how many seconds after the enemy landed."),
                Tuple.Create("Pointed", "An enemy warp disruptor locked you: you cannot warp off (a stab can help)."),
                Tuple.Create("Scrammed", "An enemy warp scrambler locked you: no warp, and your MWD stops."),
                Tuple.Create("You pointed", "Your warp disruptor locked the target: it cannot warp off."),
                Tuple.Create("You scrammed", "Your warp scrambler locked the target: no warp, and its MWD stops."),
                Tuple.Create("Neut on you", "An enemy energy neutralizer or nosferatu first took capacitor from you."),
                Tuple.Create("Capacitor empty", "Your capacitor ran dry: modules that need energy stop."),
                Tuple.Create("Target destroyed", "An EVE killmail shows the ship you shot last destroyed, with you on the kill. The time is the killmail's. At the right: your damage on it, and FB when you dealt the final blow."),
                Tuple.Create("Kill", "An EVE killmail shows this ship destroyed in this fight, with you on the kill. The time is the killmail's. At the right: your damage on it, and FB when you dealt the final blow."),
                Tuple.Create("Your ship destroyed", "Your EVE killmail shows your own ship destroyed. The time is the killmail's."),
                Tuple.Create("Fleet warp", "Your fleet warped (Following ... in warp): the grid was left. At the right of the name: the one you followed."),
                Tuple.Create("Gate jump", "You jumped through a gate: from this system to the next."),
                Tuple.Create("First hit on the next grid", "Your first damage after the warp: the battle goes on on a new grid."),
            };
            foreach (var t in tips) if (shown == L.T(t.Item1)) return L.T(t.Item2);
            return null;
        }

        // FIGHT RECAP (owner, 28.11.2026, the Nightmare fight): the outcome; dealt, peak, weapons' and drones' hit quality
        // apart; the timeline from the enemy's landing; per weapon damage, shots, quality, biggest hit; the neuts on me.
        // No damage taken: a client can filter it from the log
        float PaintPvpRecap(Graphics g, RectangleF c, DateTime now)
        {
            var f = pvpFight;
            var len = f.Last - f.First;
            float y = PvpTitle(g, c, c.Top, L.T("Fight recap") + " · " + MinSec(len));
            Tip("len", new RectangleF(c.Left, c.Top, c.Width * 0.55f, y - c.Top), L.T("How long the fight was (minutes:seconds): from its first to its last combat line in your log."));
            // the keys at the right of the title: copy the summary, save a picture, close (owner, 28.11.2026); the saved
            // picture is drawn without them
            if (!recapShooting)
            {
                float k = U(11), kx = c.Right - k;
                var keys = new List<Tuple<string, string>> { Tuple.Create("pvp:recap:close", MaterialIcon.Close), Tuple.Create("pvp:recap:shot", MaterialIcon.PhotoCamera), Tuple.Create("pvp:recap:copy", MaterialIcon.ContentCopy) };
                // a past fight (PvpHistory.cs): the calendar, the next and the fight before
                if (pvpView != null) keys.AddRange(new[] { Tuple.Create("pvp:recap:cal", MaterialIcon.Calendar), Tuple.Create("pvp:recap:next", MaterialIcon.ArrowRight), Tuple.Create("pvp:recap:prev", MaterialIcon.ArrowLeft) });

                foreach (var key in keys)
                {
                    bool dim = key.Item1 == "pvp:recap:prev" && PvpNeighbour(-1) == null || key.Item1 == "pvp:recap:next" && PvpNeighbour(1) == null;
                    var kr = new RectangleF(kx, c.Top - U(0.5f), k, k);
                    bool hot = hotSpot == key.Item1;
                    using (var p = Round(kr, 4)) using (var b = new SolidBrush(Color.FromArgb(hot ? 40 : 18, BodyTheme.Ink))) g.FillPath(b, p);
                    using (var b = new SolidBrush(dim ? Color.FromArgb(60, BodyTheme.Icon) : hot ? BodyTheme.IconHover : BodyTheme.Icon)) MaterialIcon.Draw(g, key.Item2, RectangleF.Inflate(kr, -U(2.2f), -U(2.2f)), b);
                    if (!dim) spots.Add(Tuple.Create(key.Item1, kr));
                    kx -= k + U(3);
                }
                // what the last key did, for 3 s, left of the keys
                if (recapMsg != null && (DateTime.UtcNow - recapMsgAt).TotalSeconds < 3)
                {
                    var mf = NornsFonts.Screen(U(5.6f));
                    float mw = g.MeasureString(recapMsg, mf, 1000, StringFormat.GenericTypographic).Width;
                    using (var b = new SolidBrush(recapMsgBad ? AlarmRed : ModeGreen)) g.DrawString(recapMsg, mf, b, kx + k - mw - U(1), c.Top + U(1.5f), StringFormat.GenericTypographic);
                }
            }
            // the outcome
            float yOut = y;
            Color ocol; string otip;
            var otext = RecapOutcome(now, out ocol, out otip);
            y = PvpText(g, c, y, otext, ocol);
            Tip("outcome", new RectangleF(c.Left, yOut, c.Width, y - yOut), otip);
            var loss = RecapLoss();
            if (loss != null)
            {
                float yLoss = y;
                y = PvpText(g, c, y, loss, AlarmRed);
                Tip("loss", new RectangleF(c.Left, yLoss, c.Width, y - yLoss), L.T("Your EVE killmail shows your own ship destroyed in this fight. The kill above is about the target."));
            }
            y += U(2);

            var sums = f.WeaponSums();
            double dealt = sums.Sum(w => w.Dmg), secs = Math.Max(1, len.TotalSeconds);
            var gun = new int[7]; var dr = new int[7];
            foreach (var w in sums) for (int i = 0; i < 7; i++) (w.Drone ? dr : gun)[i] += w.Count[i];
            Func<int[], string> pct = q => q.Sum() > 0 ? Math.Round(PvpFight.Good(q) * 100) + "%" : "—";
            Func<int[], Color> pcol = q => q.Sum() > 0 ? QualityColor(PvpFight.Good(q)) : Color.FromArgb(110, BodyTheme.Ink);
            var cols = new[]
            {
                Tuple.Create(L.T("Dealt"), Rnd(dealt), Rnd(dealt / secs) + "/s", BodyTheme.Ink),
                Tuple.Create(L.T("Peak DPS"), Rnd(f.PeakDps()), L.T("Best 2 cycles"), BodyTheme.Ink),
                Tuple.Create(L.T("Weapons"), pct(gun), L.F("Shots: {0}", gun.Sum()), pcol(gun)),
                Tuple.Create(L.T("Drones"), pct(dr), L.F("Shots: {0}", dr.Sum()), pcol(dr)),
            };
            var lf = NornsFonts.Screen(U(5.2f)); var bf = NornsFonts.Screen(U(9)); var sf = NornsFonts.Screen(U(5.6f));
            float colW = c.Width / 4;
            for (int i = 0; i < 4; i++)
            {
                float x = c.Left + i * colW;
                using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(cols[i].Item1.ToUpperInvariant(), lf, b, x, y, StringFormat.GenericTypographic);
                using (var b = new SolidBrush(cols[i].Item4)) g.DrawString(cols[i].Item2, bf, b, x, y + U(7), StringFormat.GenericTypographic);
                using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(cols[i].Item3, sf, b, x, y + U(19), StringFormat.GenericTypographic);
            }
            var colTips = new[]
            {
                L.T("All the damage you did in this fight, weapons and drones together. Under it: the average per second over the whole fight."),
                L.T("Your best damage per second in this fight, all weapons together, over two cycles of your slowest weapon."),
                L.T("How well your guns and launchers hit: the share of good hits (Wrecks, Smashes, Penetrates, Hits). Glances, grazes and misses make it lower. Under it: the shots."),
                L.T("How well your drones hit: the share of good hits (Wrecks, Smashes, Penetrates, Hits). Glances, grazes and misses make it lower. Under it: the shots."),
            };
            for (int i = 0; i < 4; i++) Tip("col" + i, new RectangleF(c.Left + i * colW, y, colW - U(2), U(27)), colTips[i]);
            y += U(28);
            float gap = U(5), line = Math.Max(1f, U(0.5f));
            Action sep = () => { using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, y, c.Width, line); y += line + gap; };
            sep();
            // the timeline: the first of each event, from the fight's start
            // more rows than Tuning "Recap timeline rows": a view of that many rows, the wheel scrolls it, a thin bar at
            // the right; the picture (recapShooting) draws every row
            int evN = 0;
            var evs = f.Timeline();
            float tlRow = U(11);
            int vis = Math.Max(1, Tune.PvpRecapRows.I);
            bool tlScrolls = !recapShooting && evs.Count > vis;
            if (recapTlFor != f.First) { recapTlFor = f.First; recapTlScroll = 0; }
            recapTlRow = tlRow; recapTlMax = tlScrolls ? (evs.Count - vis) * tlRow : 0;
            recapTlScroll = Math.Max(0, Math.Min(recapTlScroll, recapTlMax));
            var tlView = new RectangleF(c.Left, y, c.Width, (tlScrolls ? vis : evs.Count) * tlRow);
            recapTlView = tlScrolls ? tlView : RectangleF.Empty;
            var tlState = g.Save();
            if (tlScrolls) g.SetClip(tlView);
            var tc = tlScrolls ? RectangleF.FromLTRB(c.Left, c.Top, c.Right - U(6), c.Bottom) : c;
            float ty = y - (tlScrolls ? recapTlScroll : 0);
            foreach (var ev in evs)
            {
                bool bad = ev.Item2 == L.T("Your ship destroyed") || ev.Item2 == L.T("Capacitor empty") || ev.Item2 == L.T("Scrammed") || ev.Item2 == L.T("Pointed") || ev.Item2 == L.T("Neut on you");
                float yEv = ty;
                ty = PvpRow(g, tc, ty, "+" + MinSec(ev.Item1 - f.First), ev.Item3 == null ? ev.Item2 : ev.Item2 + " · " + ev.Item3,
                    bad ? AlarmRed : ev.Item2 == L.T("Target destroyed") || ev.Item2 == L.T("Kill") ? BodyTheme.Accent : BodyTheme.Label, ev.Item4 ?? "", BodyTheme.Ink);
                // tips only on the rows in view
                var rowR = RectangleF.Intersect(new RectangleF(c.Left, yEv, tc.Width, ty - yEv), tlView);
                if (rowR.Height > tlRow / 2)
                {
                    Tip("evt" + evN, new RectangleF(c.Left, rowR.Top, U(27), rowR.Height), L.T("The time from the fight's start (minutes:seconds)."));
                    var et = EventTip(ev.Item2);
                    if (et != null) Tip("ev" + evN, new RectangleF(c.Left + U(28), rowR.Top, tc.Width - U(28), rowR.Height), et);
                }
                evN++;
            }
            g.Restore(tlState);
            if (tlScrolls) PaintScrollBar(g, tlView, c.Right, recapTlScroll, recapTlMax, U(1));
            y = tlView.Bottom;
            y += gap; sep();
            // YOU: per weapon (drones after the weapons), 5 rows at most. APPLIED (a fit pasted): the log's damage / the
            // raw damage from the fit, skills at V (resists x application)
            var applied = f.AppliedBy(PvpFitText);
            bool hasApp = applied.Count > 0;
            var hf = NornsFonts.Screen(U(5.2f)); var vf = NornsFonts.Screen(U(6.4f));
            // each column at least as wide as its header (owner, 29.11.2026: Ukrainian "ШКОДА" ran into "ПОСТРІЛИ")
            Func<string, float, float> tabColW = (t, min) => Math.Max(U(min), g.MeasureString(t, hf, 1000, StringFormat.GenericTypographic).Width + U(5));
            float cMax = c.Right, cQ = cMax - tabColW(L.T("MAX"), 34), cS = cQ - tabColW(L.T("QUALITY"), hasApp ? 30 : 36), cA = cS - tabColW(L.T("SHOTS"), 36),
                  cD = hasApp ? cA - tabColW(L.T("APPLIED"), 30) : cS - tabColW(L.T("SHOTS"), 30), rowH = U(11), lw = U(28);
            Action<string, float> head = (t, right) =>
            {
                float w = g.MeasureString(t, hf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(t, hf, b, right - w, y, StringFormat.GenericTypographic);
            };
            using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(L.T("YOU"), hf, b, c.Left, y, StringFormat.GenericTypographic);
            head(L.T("DMG"), cD); head(L.T("SHOTS"), cS); head(L.T("QUALITY"), cQ); head(L.T("MAX"), cMax);
            if (hasApp) head(L.T("APPLIED"), cA);
            float yTab = y;
            y += U(8);
            Action<string, float, float, Color> cell = (t, right, cy, col) =>
            {
                float w = g.MeasureString(t, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(col)) g.DrawString(t, vf, b, right - w, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
            };
            foreach (var w in sums.Take(5))
            {
                float cy = y + rowH / 2;
                var nf = TextFont(w.Name, U(6.8f));
                using (var b = new SolidBrush(BodyTheme.Label))
                    g.DrawString(w.Name, nf, b, new RectangleF(c.Left + lw, cy - nf.GetHeight(g) / 2, cD - U(36) - c.Left - lw, nf.GetHeight(g) + U(1)),
                        new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                cell(Rnd(w.Dmg), cD, cy, BodyTheme.Ink);
                PvpFight.AppliedRow ar = null;
                if (hasApp) cell(applied.TryGetValue(w.Name, out ar) ? Math.Round(ar.Pct * 100) + "%" : "—", cA, cy, ar != null ? BodyTheme.Ink : BodyTheme.Label);
                cell(w.Count.Sum().ToString(CultureInfo.InvariantCulture), cS, cy, BodyTheme.Label);
                cell(Math.Round(PvpFight.Good(w.Count) * 100) + "%", cQ, cy, QualityColor(PvpFight.Good(w.Count)));
                cell(Rnd(w.Max), cMax, cy, BodyTheme.Label);
                y += rowH;
            }
            {
                float th = y - yTab;
                Tip("you", new RectangleF(c.Left, yTab, cD - U(36) - c.Left, th), L.T("Your weapons and drones in this fight. Missiles show under their launcher. Up to 5 rows: the biggest damage first."));
                Tip("dmg", new RectangleF(cD - U(30), yTab, U(30), th), L.T("The damage this weapon did in this fight."));
                if (hasApp) Tip("app", new RectangleF(cD, yTab, cA - cD, th), RecapSkillsNote() + " " + L.T("How much of the weapon's full damage reached the target. Low: high target resists, or bad range, tracking or explosion size. — : no damage data for it (for guns, add the ammo to the fit: \"Module, Charge\")."));
                Tip("shots", new RectangleF(hasApp ? cA : cD, yTab, cS - (hasApp ? cA : cD), th), L.T("Lines in your log for this weapon, misses too. A weapon group fires one line per volley; each drone hit is one line."));
                Tip("quality", new RectangleF(cS, yTab, cQ - cS, th), L.T("The share of good hits of this weapon (Wrecks, Smashes, Penetrates, Hits). Glances, grazes and misses make it lower. Missiles have no hit quality: they always count as good hits."));
                Tip("max", new RectangleF(cQ, yTab, cMax - cQ, th), L.T("The biggest single hit (or volley) of this weapon in this fight."));
            }
            // TARGET: its resists from my hits (a fit pasted)
            string tres = RecapResists();
            if (tres != null)
            {
                y += U(2); float yT = y;
                y = PvpRow(g, c, y, L.T("TARGET"), tres, BodyTheme.Label, "", BodyTheme.Ink);
                Tip("target", new RectangleF(c.Left, yT, c.Width, y - yT), L.T("The target's resists, worked out from your hits (≈ means an estimate). Only hits of one damage type count: missiles, drones, single-type ammo. Shoot its lowest resist."));
            }
            // ON YOU: the neuts and nos on my capacitor, per pilot and module
            var caps = f.CapOnMe();
            if (caps.Count > 0)
            {
                y += gap; sep();
                string lab = L.T("ON YOU");
                int capN = 0;
                foreach (var x in caps.Take(3))
                {
                    float yC = y;
                    y = PvpRow(g, c, y, lab, x.Item1, BodyTheme.Label, L.F("{0} GJ · {1}×", Rnd(x.Item2), x.Item3), AlarmRed);
                    Tip("cap" + capN++, new RectangleF(c.Left, yC, c.Width, y - yC), L.T("An enemy energy neutralizer or nosferatu on your capacitor: who, which module, the energy it took in total, and how many times."));
                    lab = "";
                }
            }
            if (pvpView != null) return PvpDim(g, c, y + U(3), PvpViewNote() + ". " + L.T("Numbers are from your log only."));
            return PvpDim(g, c, y + U(3), L.T("The next fight closes this card. Numbers are from your log only."));
        }

        // --selftest-pvplive <dir>: PvP mode on logs being written, as live. A temp Gamelogs folder (GameLogTail.Chosen)
        // with two characters' logs; the real tail reads them; the log is picked by a click on its row (mouse down and up);
        // the owner's Sabre fight (res\pvp_demo2.log, names replaced) is written in parts at today's time, one line cut in
        // two; the body's height follows the HUD. The report: <dir>\pvplive.txt, PASS / FAIL per check; renders beside it.
        // --pvp-replay <log> <dir> (owner, 29.11.2026: "show the results on a fresh log"): a real log through PvP mode, offline
        // (no network, nothing saved): the fit from Settings, the character's skills from the EVE login file (read only).
        // Per fight (a gap of Tuning "New fight after" between combat lines): the HUD in its middle and at its last line,
        // the recap 25 s later (no killmails offline: the kill stays "Checking"), its full picture and its text
        public static void ReplayPvp(string log, string dir)
        {
            SelfTesting = true; Esi.FileOnly = true;
            Directory.CreateDirectory(dir);
            List<string> lines;
            using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var rd = new StreamReader(fs, System.Text.Encoding.UTF8)) { lines = new List<string>(); string ln; while ((ln = rd.ReadLine()) != null) lines.Add(ln); }
            var lm = lines.Select(l => Regex.Match(l, @"Listener:\s*(.+)$")).FirstOrDefault(m => m.Success);
            string pilot = lm != null ? lm.Groups[1].Value.Trim() : "Pilot";
            Func<string, DateTime?> timeOf = l =>
            {
                DateTime t;
                return l.StartsWith("[ ") && l.Length > 23 && DateTime.TryParseExact(l.Substring(2, 19), "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t) ? t : (DateTime?)null;
            };
            // the fights as the history finds them (PvpHistory.ScanFile): pilots' ships, the grid left, the quiet time
            var fights = PvpHistory.ScanFile(log).Select(x => Tuple.Create(x.First, x.Last)).ToList();
            var rep = new System.Text.StringBuilder();
            rep.AppendLine("log " + Path.GetFileName(log) + " · " + pilot + " · fit: " + (PvpFitText.Length > 0 ? PvpFitText.Split('\n')[0].Trim() : "none") + " · skills: " + (Esi.SkillsFor(pilot) != null ? "from EVE login" : "all V"));
            using (var f = new DpsForm(new[] { pilot }, () => null, true))
            {
                Pvp = true; Competition = false;
                f.StartPvp();
                TestCompact(f, false);
                f.DemoPvpLogs = new List<string> { pilot }; f.pvpPilot = null;
                Action<DateTime, string> shot = (at, name) =>
                {
                    f.DemoPvpLines(pilot, lines.Where(l => { var t = timeOf(l); return t != null && t.Value <= at; }));
                    f.DemoNow = at;
                    if (name.EndsWith("_3_recap.png", StringComparison.Ordinal)) f.DemoAtRecap();   // the fight's end, its lines only
                    f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                    using (var b = f.Draw()) b.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png);
                };
                for (int i = 0; i < fights.Count; i++)
                {
                    var fr = fights[i];
                    string n = "fight" + (i + 1) + "_" + fr.Item1.ToString("HHmmss", CultureInfo.InvariantCulture);
                    rep.AppendLine(n + ": " + fr.Item1.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " - " + fr.Item2.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                    shot(fr.Item1.AddSeconds((fr.Item2 - fr.Item1).TotalSeconds / 2), n + "_1_middle.png");
                    shot(fr.Item2, n + "_2_last_line.png");
                    shot(fr.Item2.AddSeconds(PvpFight.RecapS + 5), n + "_3_recap.png");
                    using (var pic = f.RecapPicture()) pic.Save(Path.Combine(dir, n + "_4_recap_picture.png"), System.Drawing.Imaging.ImageFormat.Png);
                    File.WriteAllText(Path.Combine(dir, n + "_recap.txt"), f.RecapText(), new System.Text.UTF8Encoding(false));
                }
            }
            File.WriteAllText(Path.Combine(dir, "replay.txt"), rep.ToString());
        }

        public static void SelfTestPvpLive(string dir)
        {
            SelfTesting = true;
            Directory.CreateDirectory(dir);
            EyeComfort = false; ApplyTheme();
            var rep = new System.Text.StringBuilder();
            int fails = 0;
            Action<bool, string> check = (ok, what) => { rep.AppendLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; };
            var logs = Path.Combine(Path.GetTempPath(), "norns_pvplive_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(logs);
            try
            {
                GameLogTail.Chosen = logs;
                var start = DateTime.UtcNow;
                Func<string, string> header = who => "------------------------------------------------------------\r\n  Gamelog\r\n  Listener: " + who + "\r\n  Session Started: "
                    + start.ToString("yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture) + "\r\n------------------------------------------------------------\r\n";
                string fd = Path.Combine(logs, start.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_1001.txt");
                string fq = Path.Combine(logs, start.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_1002.txt");
                var utf8 = new System.Text.UTF8Encoding(false);
                File.WriteAllText(fd, header("Pilot-D"), utf8);
                File.WriteAllText(fq, header("Pilot-Q"), utf8);
                // the fight at today's time: its last line is now
                var lines = new List<string>();
                using (var rs = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.pvp_demo2.log"))
                using (var rd = new StreamReader(rs, System.Text.Encoding.UTF8)) { string ln; while ((ln = rd.ReadLine()) != null) if (!ln.StartsWith("#")) lines.Add(ln); }
                Func<string, DateTime> timeOf = l => DateTime.ParseExact(l.Substring(2, 19), "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture);
                var shift = DateTime.UtcNow.AddSeconds(-2) - timeOf(lines[lines.Count - 1]);
                lines = lines.Select(l => "[ " + (timeOf(l) + shift).ToString("yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture) + " ]" + l.Substring(23)).ToList();
                Action<string> append = text => { using (var fs = new FileStream(fd, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { var b = utf8.GetBytes(text); fs.Write(b, 0, b.Length); } };

                using (var f = new DpsForm(new[] { "Pilot-D", "Pilot-Q" }, () => null, true))
                {
                    bool keepPvp = Pvp, keepComp = Competition; Pvp = true; Competition = false;
                    f.StartPvp();
                    TestCompact(f, false);   // the full view, whatever the owner's saved view is (28.11.2026: compact failed the heights)
                    Action<string> save = name => { f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight); using (var b = f.Draw()) b.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png); };
                    f.PollLogs(DateTime.UtcNow);
                    var followed = f.PvpLogs();
                    check(followed.Count == 2 && followed.Contains("Pilot-D") && followed.Contains("Pilot-Q"), "the tail follows both logs: " + string.Join(", ", followed));
                    check(f.PvpLogPilot() == null, "two logs: no log picked yet");
                    save("live_1_pick.png");
                    int pickH = f.Height;
                    // the pick: a click (down and up) on Pilot-D's row
                    var row = f.spots.FirstOrDefault(s => s.Item1 == "pvp:log:Pilot-D");
                    check(row != null, "the pick screen has Pilot-D's row");
                    if (row != null)
                    {
                        var at = new Point((int)(row.Item2.Left + row.Item2.Width / 2), (int)(row.Item2.Top + row.Item2.Height / 2));
                        // as Windows asks: the row must be a client spot, not the hull that drags the window (owner, 28.11.2026)
                        var sp = f.PointToScreen(at);
                        var msg = Message.Create(f.Handle, 0x84 /* WM_NCHITTEST */, IntPtr.Zero, (IntPtr)((sp.Y << 16) | (sp.X & 0xFFFF)));
                        f.WndProc(ref msg);
                        check(msg.Result == (IntPtr)1, "the row answers WM_NCHITTEST with HTCLIENT (got " + msg.Result + ")");
                        try { f.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0)); f.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0)); }
                        catch (Exception ex) { check(false, "the click threw " + ex.GetType().Name + ": " + ex.Message); }
                    }
                    check(f.PvpLogPilot() == "Pilot-D", "the click picked Pilot-D (picked: " + (f.PvpLogPilot() ?? "none") + ")");
                    // the first part of the fight, written while the app reads
                    int cut = lines.Count * 2 / 5;
                    append(string.Join("\r\n", lines.Take(cut)) + "\r\n");
                    f.PollLogs(DateTime.UtcNow);
                    int n1 = f.pvpFight.Events.Count, o1 = f.pvpFight.Others.Count;
                    check(n1 > 0 && o1 > 0, string.Format(CultureInfo.InvariantCulture, "part 1 read: {0} hits, {1} other lines", n1, o1));
                    save("live_2_part1.png");
                    int h1 = f.Height;
                    check(h1 > pickH, string.Format(CultureInfo.InvariantCulture, "the body grew with the HUD: {0} -> {1} px", pickH, h1));
                    // one line written in two parts: nothing of it before its end
                    var split = lines[cut]; int half = split.Length / 2;
                    append(split.Substring(0, half));
                    f.PollLogs(DateTime.UtcNow);
                    check(f.pvpFight.Events.Count + f.pvpFight.Others.Count == n1 + o1, "half a line: not read yet");
                    append(split.Substring(half) + "\r\n" + string.Join("\r\n", lines.Skip(cut + 1)) + "\r\n");
                    f.PollLogs(DateTime.UtcNow);
                    int n2 = f.pvpFight.Events.Count, o2 = f.pvpFight.Others.Count;
                    var parsed = lines.Select(l => GameLogParser.ParseLine(l, "Pilot-D")).ToList();
                    int wantHits = parsed.OfType<DmgEvent>().Count(), wantOther = parsed.OfType<PvpEvent>().Count(e => e.Dir != 0 && e.Kind != "drones_back");
                    // a gap of more than 60 s starts a new fight: the fight holds the events from the last gap on
                    var counted = parsed.Where(o => o is DmgEvent || (o is PvpEvent && ((PvpEvent)o).Dir != 0 && ((PvpEvent)o).Kind != "drones_back"))
                        .Select(o => Tuple.Create(o is DmgEvent ? ((DmgEvent)o).T : ((PvpEvent)o).T, o is DmgEvent)).ToList();
                    int from = 0;
                    for (int i = 1; i < counted.Count; i++) if ((counted[i].Item1 - counted[i - 1].Item1).TotalSeconds > PvpFight.GapS) from = i;
                    int wantH = counted.Skip(from).Count(x => x.Item2), wantO = counted.Skip(from).Count(x => !x.Item2);
                    check(n2 == wantH && o2 == wantO, string.Format(CultureInfo.InvariantCulture, "all read: {0} hits, {1} other lines; the fight since the last 60 s gap has {2} / {3} (the log: {4} / {5})",
                        n2, o2, wantH, wantO, wantHits, wantOther));
                    check(f.pvpFight.Pods(DateTime.UtcNow).Count > 0 || f.pvpFight.Others.All(e => (DateTime.UtcNow - e.T).TotalSeconds > PvpFight.PodS), "pods follow the last 20 s");
                    save("live_3_all.png");
                    check(f.Height == f.DesiredHeight, string.Format(CultureInfo.InvariantCulture, "the height follows: {0} px", f.Height));
                    // Standard mode is not changed: the same lines give the same DPS events as before the PvP lines
                    check(parsed.OfType<DmgEvent>().All(e => e.MissWeapon == null || e.Quality == "Misses"), "miss weapons only on misses");
                    // another fight 70 s later: the old one is cleared
                    var later = DateTime.UtcNow.AddSeconds(70);
                    f.pvpFight.Add(new DmgEvent { T = later, Pilot = "Pilot-D", Out = true, Amount = 100, Other = "Pilot-Z[TICK](Rifter)", Quality = "Hits", Weapon = "125mm Gatling AutoCannon II" });
                    check(f.pvpFight.Events.Count == 1 && f.pvpFight.Others.Count == 0, "a line after a 60 s gap starts a new fight");
                    // the owner's Tholos fight 28.11 (14:10:08-14:11:53): one point line, then two neuts of the same pilot every
                    // 6 and 12 s; the point pod stays while the pilot neuts, the neut pod counts 2 modules
                    var pf = new PvpFight(); var t0 = DateTime.UtcNow.AddMinutes(10);
                    pf.Add(new PvpEvent { T = t0, Kind = "point", Dir = 1, Other = "Pilot-G <TICK>(Gnosis)" });
                    for (int s = 1; s <= 100; s++)
                    {
                        if (s % 6 == 0) pf.Add(new PvpEvent { T = t0.AddSeconds(s), Kind = "neut", Dir = 1, Amount = 28, Other = "Pilot-G <TICK>(Gnosis)", Module = "Small Gremlin Compact Energy Neutralizer" });
                        if (s % 12 == 1) pf.Add(new PvpEvent { T = t0.AddSeconds(s), Kind = "neut", Dir = 1, Amount = 91, Other = "Pilot-G <TICK>(Gnosis)", Module = "Medium Infectious Scoped Energy Neutralizer" });
                    }
                    Func<DateTime, string> podsAt = at => string.Join(" ", pf.Pods(at).Select(x => x.Item1 + "x" + x.Item2 + "p" + x.Item3));
                    check(podsAt(t0.AddSeconds(60)) == "pointx1p1 neutx2p1", "a point pod 60 s after its one line, the pilot still neuts; neut x2 modules, 1 pilot: " + podsAt(t0.AddSeconds(60)));
                    // a second pilot points and neuts: point x2 pilots, neut x3 modules of 2 pilots
                    pf.Add(new PvpEvent { T = t0.AddSeconds(61), Kind = "point", Dir = 1, Other = "Pilot-B <TICK>(Rifter)" });
                    pf.Add(new PvpEvent { T = t0.AddSeconds(62), Kind = "neut", Dir = 1, Amount = 28, Other = "Pilot-B <TICK>(Rifter)", Module = "Small Gremlin Compact Energy Neutralizer" });
                    check(podsAt(t0.AddSeconds(63)) == "pointx2p2 neutx3p2", "two pilots: point x2, neut x3 of 2 pilots: " + podsAt(t0.AddSeconds(63)));
                    check(podsAt(t0.AddSeconds(125)) == "", "20 s after the pilot's last neut: no pod (" + podsAt(t0.AddSeconds(125)) + ")");
                    Pvp = keepPvp; Competition = keepComp;
                }
            }
            catch (Exception ex) { check(false, "exception: " + ex); }
            finally
            {
                GameLogTail.Chosen = null;
                try { Directory.Delete(logs, true); } catch { }
            }
            rep.AppendLine(fails == 0 ? "ALL PASS" : fails + " FAIL");
            File.WriteAllText(Path.Combine(dir, "pvplive.txt"), rep.ToString());
        }
    }
}
