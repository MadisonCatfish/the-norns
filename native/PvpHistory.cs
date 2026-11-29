// PvpHistory.cs - the fight recap of a past fight (owner, 29.11.2026: "Show last fight recap", a button in Settings ->
// Modes -> PvP, and a calendar as on Statistics to pick the day). The fights come from the EVE game logs on disk (owner's
// pick: the logs, not a file saved from now on): read-only, off the UI thread, as "Read logs" on Statistics.
// A fight: hits or misses between the log's character and a ship with a pilot ("Name[TICK](Ship)"), no two of them more
// than Tuning "New fight after" apart. NPC shots do not make a fight (ratting is not PvP); inside a fight's time they are
// in its recap, as in the live HUD. The recap is the live one (PaintPvpRecap) drawn from that fight; the kill from the
// EVE killmails the app reads (Esi.cs), as live. The fit is the one in Settings now: "NOT THIS FIT" when it is not.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TheNorns
{
    // one past fight in one log
    sealed class FightRef
    {
        public string File, Pilot;
        public DateTime First, Last;   // UTC (EVE time), from the first to the last hit or miss with a pilot's ship
        public string Foe;             // the last pilot's ship shot or shooting, as the log names it
        public int Hits;               // hits and misses with pilots' ships
        public string EndHow;          // "warp" or "jump": the grid was left; null: the quiet time passed
        public int Grids = 1;          // a battle: its fights joined by fleet warps (Tuning "Battle joins grids within")
        public bool Manual;            // a time picked on the calendar: every log of the character in it
    }

    static class PvpHistory
    {
        // per log file: its length and time when read, and its fights (a log that grows is read again)
        static readonly Dictionary<string, Tuple<long, DateTime, List<FightRef>>> cache = new Dictionary<string, Tuple<long, DateTime, List<FightRef>>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> listenerOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string cacheOwn = "";
        static readonly object sync = new object();

        // all the fights in the logs of the folder, the oldest first
        public static List<FightRef> Scan(string dir)
        {
            var all = new List<FightRef>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return all;
            var files = new DirectoryInfo(dir).GetFiles("*.txt");
            // my own characters: every log's Listener. Their ships are not foes: a Vorton projector's arc and a smartbomb
            // hit the fleet too (the owner's logs, 27.10.2026: 1707 to a fleet mate's Nestor from an alt's projector)
            var own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                string who;
                lock (sync) listenerOf.TryGetValue(f.FullName, out who);
                if (who == null) { who = ListenerOf(f.FullName) ?? ""; lock (sync) listenerOf[f.FullName] = who; }
                if (who.Length > 0) own.Add(who);
            }
            string ownKey = string.Join("|", own.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            lock (sync) if (ownKey != cacheOwn) { cache.Clear(); cacheOwn = ownKey; }
            foreach (var f in files)
            {
                List<FightRef> fs = null;
                lock (sync)
                {
                    Tuple<long, DateTime, List<FightRef>> c;
                    if (cache.TryGetValue(f.FullName, out c) && c.Item1 == f.Length && c.Item2 == f.LastWriteTimeUtc) fs = c.Item3;
                }
                if (fs == null)
                {
                    try { fs = ScanFile(f.FullName, own); } catch { fs = new List<FightRef>(); }
                    lock (sync) cache[f.FullName] = Tuple.Create(f.Length, f.LastWriteTimeUtc, fs);
                }
                all.AddRange(fs);
            }
            return all.OrderBy(x => x.First).ToList();
        }

        static bool IsArea(string weapon) { return weapon != null && (weapon.IndexOf("Smartbomb", StringComparison.OrdinalIgnoreCase) >= 0 || weapon.IndexOf("Vorton", StringComparison.OrdinalIgnoreCase) >= 0); }

        // "Listener: Pilot" in the first lines
        static string ListenerOf(string path)
        {
            int n = 0;
            try { foreach (var l in Lines(path)) { int i = l.IndexOf("Listener:", StringComparison.Ordinal); if (i >= 0) return l.Substring(i + 9).Trim(); if (++n > 12) break; } }
            catch { }
            return null;
        }

        // the area hits of a log that count (B2): my area hits on one pilot, no pause over GapS between them, are one run;
        // a run counts whole when a hostile act on me falls in it or within GapS of it: that pilot's hit or miss on me, or a
        // pilot's tackle, neut or nos on me (those lines name the ship only). Key: name + "|" + the hit's time
        static HashSet<string> AreaHitsKept(string path, HashSet<string> own)
        {
            var hostile = HostileOnMe(path, own);
            var area = new List<Tuple<DateTime, string>>();
            string pilot = null;
            foreach (var line in Lines(path))
            {
                if (pilot == null) { int li = line.IndexOf("Listener:", StringComparison.Ordinal); if (li >= 0) pilot = line.Substring(li + 9).Trim(); continue; }
                if (line.IndexOf("(combat)", StringComparison.Ordinal) < 0) continue;
                var e = GameLogParser.ParseLine(line, pilot) as DmgEvent;
                if (e != null && e.Out && IsArea(!string.IsNullOrEmpty(e.Weapon) ? e.Weapon : e.MissWeapon)) area.Add(Tuple.Create(e.T, PvpFight.NameOf(e.Other)));
            }
            var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in area.GroupBy(x => x.Item2, StringComparer.OrdinalIgnoreCase))
            {
                var ts = g.Select(x => x.Item1).OrderBy(x => x).ToList();
                for (int i = 0; i < ts.Count; )
                {
                    int j = i;
                    while (j + 1 < ts.Count && (ts[j + 1] - ts[j]).TotalSeconds <= PvpFight.GapS) j++;
                    DateTime a = ts[i].AddSeconds(-PvpFight.GapS), b = ts[j].AddSeconds(PvpFight.GapS);
                    if (hostile.Any(h => h.Item1 >= a && h.Item1 <= b && (h.Item2 == null || string.Equals(h.Item2, g.Key, StringComparison.OrdinalIgnoreCase))))
                        for (int k = i; k <= j; k++) kept.Add(g.Key + "|" + ts[k].Ticks);
                    i = j + 1;
                }
            }
            return kept;
        }

        // the hostile acts on me in a log: a pilot's hit or miss on me (with the pilot's name), a pilot's tackle, neut or
        // nos on me (null: those lines name the ship only)
        static List<Tuple<DateTime, string>> HostileOnMe(string path, HashSet<string> own)
        {
            var r = new List<Tuple<DateTime, string>>();
            string pilot = null;
            foreach (var line in Lines(path))
            {
                if (pilot == null) { int li = line.IndexOf("Listener:", StringComparison.Ordinal); if (li >= 0) pilot = line.Substring(li + 9).Trim(); continue; }
                if (line.IndexOf("(combat)", StringComparison.Ordinal) < 0) continue;
                var o = GameLogParser.ParseLine(line, pilot);
                var e = o as DmgEvent; var pe = PvpFight.AsPvp(o);
                string other = e != null ? e.Other : pe != null ? pe.Other : null;
                if (other == null || other.IndexOfAny(new[] { '[', '<' }) < 0 || PvpFight.IsWreck(other) || PvpFight.ShipOf(other) == null) continue;   // an NPC: no ticker
                var name = PvpFight.NameOf(other);
                if (own != null && own.Contains(name)) continue;
                if (e != null && !e.Out) r.Add(Tuple.Create(e.T, name));
                else if (pe != null && pe.Dir == 1 && PvpFight.PodKinds.Contains(pe.Kind)) r.Add(Tuple.Create(pe.T, (string)null));
            }
            return r;
        }

        public static List<FightRef> ScanFile(string path, HashSet<string> own = null)
        {
            var r = new List<FightRef>();
            string pilot = null;
            FightRef cur = null;
            var clock = new CycleClock(); DateTime? left = null;
            var jumps = new List<DateTime>();
            HashSet<string> areaKept = null;   // read at the first area hit only
            foreach (var line in Lines(path))
            {
                if (pilot == null)
                {
                    int li = line.IndexOf("Listener:", StringComparison.Ordinal);
                    if (li >= 0) pilot = line.Substring(li + 9).Trim();
                    continue;
                }
                bool combat = line.IndexOf("(combat)", StringComparison.Ordinal) >= 0;
                if (!combat && line.IndexOf("Jumping from", StringComparison.Ordinal) < 0 && line.IndexOf("(notify)", StringComparison.Ordinal) < 0) continue;
                // a hit or miss with a pilot's ship; or a pilot's neut, nos or tackle with me (they keep a fight going, as
                // in the live HUD: a demo log's last volley came 64 s after the one before, with neuts between)
                var o = GameLogParser.ParseLine(line, pilot);
                var e = o as DmgEvent; var pe = PvpFight.AsPvp(o);
                // the grid left: a gate jump, a fleet warp or regroup ends the fight (as PvpFight)
                if (pe != null && (pe.Kind == "warp" || pe.Kind == "jump"))
                {
                    if (pe.Kind == "jump") jumps.Add(pe.T);
                    if (cur != null && left == null && pe.T >= cur.Last) { left = pe.T; cur.EndHow = pe.Kind; }
                    continue;
                }
                // the grid's tackle between other pilots keeps a fight on (as PvpFight.GridLineKeeps); it starts none,
                // and so does my own module that did not start for no capacitor (the live HUD counts it: a reload pause in the
                // owner's log of 29.11, 09:23:20-09:23:54, had one at 09:23:28)
                if (pe != null && (pe.Dir == 0 && (pe.Kind == "scram" || pe.Kind == "point") || pe.Kind == "capempty"))
                {
                    if (cur != null && left == null && pe.T >= cur.Last && (pe.T - cur.Last).TotalSeconds <= Math.Max(PvpFight.GapS, Tune.PvpGapCycles.V * clock.Slowest())) cur.Last = pe.T;
                    continue;
                }
                DateTime t; string other;
                if (e != null) { t = e.T; other = e.Other; }
                else if (pe != null && pe.Dir != 0 && pe.Kind != "rep" && pe.Kind != "cap" && pe.Kind != "lands" && pe.Kind != "capempty" && pe.Kind != "drones_back") { t = pe.T; other = pe.Other; }
                else continue;
                if (PvpFight.IsWreck(other) || PvpFight.ShipOf(other) == null) continue;
                if (own != null && own.Contains(PvpFight.NameOf(other))) continue;   // my own character: not a foe
                // a pilot has a corp ticker: "Name[TICK](Ship)" or "Name <TICK>(Ship)"; or "Ship [TICK]" (neut, nos, tackle)
                int par = other.LastIndexOf('(');
                if (!PvpFight.IsShipLabel(other) && (par <= 0 || other.IndexOfAny(new[] { '[', '<' }) < 0 || other.IndexOfAny(new[] { '[', '<' }) > par)) continue;
                // a structure or a deployable: its type is no ship in pvp_db, or its name is its type
                if (PvpFight.NotAShip(other)) continue;
                // an area weapon (a smartbomb, a Vorton projector) hits every ship near: on a fleet mate in a ratting site
                // it is no fight (owner's logs, 30.10.2026: smartbombs on a fleet member's Nestor with the NPCs). The log has
                // no fleet, so an area hit counts only near a hostile act on me: that pilot hit me, or a pilot's tackle or
                // neut is on me (code review 1.8.1, B2: an area-weapon-only fight was lost)
                if (e != null && e.Out && IsArea(!string.IsNullOrEmpty(e.Weapon) ? e.Weapon : e.MissWeapon))
                {
                    if (areaKept == null) areaKept = AreaHitsKept(path, own);
                    if (!areaKept.Contains(PvpFight.NameOf(other) + "|" + t.Ticks)) continue;
                }
                if (cur == null || left != null && t > left.Value || (t - cur.Last).TotalSeconds > Math.Max(PvpFight.GapS, Tune.PvpGapCycles.V * clock.Slowest()))
                {
                    cur = new FightRef { File = path, Pilot = pilot, First = t, Last = t };
                    r.Add(cur);
                    clock.Clear(); left = null;
                }
                var w = e == null ? null : !string.IsNullOrEmpty(e.Weapon) ? e.Weapon : e.MissWeapon;
                if (e != null && e.Out && !string.IsNullOrEmpty(w))
                {
                    clock.Add(PvpFight.IsDrone(w) ? w : PvpFight.WeaponGroup(w), t);
                }
                if (t > cur.Last) cur.Last = t;
                if (e != null) { cur.Foe = other; cur.Hits++; }
            }
            r.RemoveAll(x => x.Hits == 0);   // tackle or neuts only, no shot: not a fight
            // a battle (owner, 29.11.2026, point 3): a fight that ended in a fleet warp and the next one within Tuning
            // "Battle joins grids within" are one, unless a gate jump came between (the INIT. fleet of 28.11: two grids,
            // 23:36-23:39 and 23:42-23:44, one warp between)
            var battles = new List<FightRef>();
            foreach (var f in r)
            {
                var p = battles.Count > 0 ? battles[battles.Count - 1] : null;
                if (p != null && p.EndHow == "warp" && (f.First - p.Last).TotalSeconds <= Tune.PvpBattleJoinS.V && !jumps.Any(j => j > p.Last && j < f.First))
                { p.Last = f.Last; p.Hits += f.Hits; p.Foe = f.Foe ?? p.Foe; p.EndHow = f.EndHow; p.Grids++; }
                else battles.Add(f);
            }
            return battles;
        }

        // the log's lines; the game may be writing it (shared read)
        public static IEnumerable<string> Lines(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var rd = new StreamReader(fs, Encoding.UTF8))
            {
                string ln;
                while ((ln = rd.ReadLine()) != null) yield return ln;
            }
        }

        // the fight's lines: every line of its log from its first to its last second; a picked time: of every log of the
        // character written in it (a client restarted in the middle writes a new log), in time order
        public static List<string> FightLines(FightRef f, string dir = null)
        {
            var files = new List<string>();
            if (!f.Manual) files.Add(f.File);
            else if (dir != null && Directory.Exists(dir))
                foreach (var fi in new DirectoryInfo(dir).GetFiles("*.txt"))
                {
                    if (fi.LastWriteTimeUtc < f.First) continue;   // done before the time
                    string who;
                    lock (sync) listenerOf.TryGetValue(fi.FullName, out who);
                    if (who == null) { who = ListenerOf(fi.FullName) ?? ""; lock (sync) listenerOf[fi.FullName] = who; }
                    if (string.Equals(who, f.Pilot, StringComparison.OrdinalIgnoreCase)) files.Add(fi.FullName);
                }
            var r = new List<Tuple<DateTime, string>>();
            foreach (var file in files)
                foreach (var l in Lines(file))
                {
                    DateTime t;
                    if (l.Length < 23 || !l.StartsWith("[ ") || !DateTime.TryParseExact(l.Substring(2, 19), "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t)) continue;
                    if (t >= f.First && t <= f.Last) r.Add(Tuple.Create(t, l));
                    else if (t > f.Last) break;
                }
            return r.OrderBy(x => x.Item1).Select(x => x.Item2).ToList();   // a stable sort: one log's order within a second
        }
    }

    partial class DpsForm
    {
        PvpFight pvpView;               // a past fight's recap on the screen (null: none): drawn in place of the HUD
        FightRef pvpViewRef;
        DateTime pvpViewAt;             // when it was opened: a live fight after it closes it
        List<FightRef> pvpFights;       // the fights in the logs, the oldest first (null: not read yet)
        bool pvpFightsBusy;
        string pvpFightsNote;           // "No fights in your logs." and the like, on the key in Settings
        public string DemoPvpLogDir;    // selftest: the logs' folder
        Point? pvpCalendarMovedBy;      // where the owner moved the fights' calendar, against the main window

        string PvpLogDir { get { return DemoPvpLogDir ?? GameLogTail.Dir; } }

        // reads the logs (off the UI thread unless self-testing), then runs `then` on the UI thread
        void ReadPvpFights(Action then)
        {
            if (pvpFightsBusy) return;
            pvpFightsBusy = true; pvpFightsNote = null;
            string dir = PvpLogDir;
            Action<List<FightRef>, string> done = (list, err) =>
            {
                pvpFightsBusy = false;
                // the character the PvP HUD reads (all of them when none is picked)
                var who = PvpLogPilot();
                if (list != null) pvpFights = who == null ? list : list.Where(x => string.Equals(x.Pilot, who, StringComparison.OrdinalIgnoreCase)).ToList();
                pvpFightsNote = err ?? (pvpFights == null || pvpFights.Count == 0 ? L.T("No fights with other pilots in your logs.") : null);
                if (then != null && err == null) then();
                Render();
            };
            if (SelfTesting) { done(PvpHistory.Scan(dir), null); return; }
            new System.Threading.Thread(() =>
            {
                List<FightRef> list = null; string err = null;
                try { list = PvpHistory.Scan(dir); }
                catch (Exception ex) { err = L.T("Could not read the logs") + ": " + ex.Message; }
                try { BeginInvoke((Action)(() => done(list, err))); } catch { }
            }) { IsBackground = true }.Start();
        }

        // "Show last fight recap": the logs read again (a fight just ended is in them), then the last fight
        void ShowLastPvpFight()
        {
            ReadPvpFights(() => { if (pvpFights.Count > 0) ShowPvpFight(pvpFights[pvpFights.Count - 1]); });
        }

        // false: no hit or miss in it
        bool ShowPvpFight(FightRef r)
        {
            var f = new PvpFight { Whole = true };
            var objs = PvpHistory.FightLines(r, PvpLogDir).Select(l => GameLogParser.ParseLine(l, r.Pilot)).Where(o => o != null).ToList();
            foreach (var o in objs)
            {
                var d = o as DmgEvent;
                if (d != null) { if (string.Equals(d.Pilot, r.Pilot, StringComparison.OrdinalIgnoreCase)) f.Add(d); }
                else { var p = PvpFight.AsPvp(o); if (p != null && string.Equals(p.Pilot, r.Pilot, StringComparison.OrdinalIgnoreCase)) f.Add(p); }
            }
            if (f.Events.Count == 0) return false;
            pvpView = f; pvpViewRef = r; pvpViewAt = DateTime.UtcNow; recapTlScroll = 0; recapTlFor = DateTime.MinValue;
            if (settingsOpen) ToggleSettings();   // the recap is on the screen, not under the settings
            if (Size.Height != DesiredHeight) Size = new Size(DesiredWidth, DesiredHeight);
            return true;
        }

        // a time picked on the calendar (owner, 29.11.2026): the recap of everything the character's logs have in it.
        // from / to: EVE time on that day; an end before the start is the next day's. null: shown; else why not
        string ShowPvpRange(DateTime day, TimeSpan from, TimeSpan to)
        {
            string who = pvpViewRef != null ? pvpViewRef.Pilot : PvpLogPilot() ?? (pvpFights != null && pvpFights.Count > 0 ? pvpFights[pvpFights.Count - 1].Pilot : null);
            if (who == null) return L.T("No character: pick your log in PvP mode first.");
            var a = DateTime.SpecifyKind(day.Date + from, DateTimeKind.Utc);
            var b = DateTime.SpecifyKind(day.Date + to, DateTimeKind.Utc);
            if (b <= a) b = b.AddDays(1);
            if ((b - a).TotalHours > 6) return L.T("Six hours at most.");
            var r = new FightRef { Manual = true, Pilot = who, First = a, Last = b };
            if (!ShowPvpFight(r)) return L.F("No hits or misses of {0} in this time.", who);
            Render();
            return null;
        }

        // the fight before / after the one shown (the recap's arrow keys)
        void StepPvpFight(int by)
        {
            var n = PvpNeighbour(by);
            if (n != null) ShowPvpFight(n);
        }
        // the fight before (by < 0) or after the one shown; a picked time: the fights before or after its start
        FightRef PvpNeighbour(int by)
        {
            if (pvpFights == null || pvpViewRef == null) return null;
            int i = pvpFights.IndexOf(pvpViewRef);
            if (i >= 0) { i += by; return i >= 0 && i < pvpFights.Count ? pvpFights[i] : null; }
            return by < 0 ? pvpFights.LastOrDefault(x => x.First < pvpViewRef.First) : pvpFights.FirstOrDefault(x => x.First > pvpViewRef.First);
        }

        // the fights' calendar (as Statistics): a dot on the days with a fight; a day shows its last fight
        void OpenPvpCalendar()
        {
            ReadPvpFights(() =>
            {
                if (pvpFights.Count == 0) return;
                FormulaWindow.Open(this, PvpCalendarCard());
            });
        }
        FormulaText PvpCalendarCard()
        {
            var days = new HashSet<DateTime>(pvpFights.Select(x => x.First.Date));
            var shown = pvpViewRef != null ? pvpViewRef.First.Date : (DateTime?)null;
            var month = shown ?? (pvpFights.Count > 0 ? pvpFights[pvpFights.Count - 1].First.Date : DateTime.Today);
            var cal = new SessionCalendar { Days = days, From = shown, To = shown, Month = new DateTime(month.Year, month.Month, 1), OneDay = true, TodayIs = DateTime.UtcNow.Date };
            // the time fields start as the fight shown (a picked time: as picked)
            Action<FightRef> times = x => { if (x != null) { cal.FromText = x.First.ToString("HH:mm", CultureInfo.InvariantCulture); cal.ToText = x.Last.ToString("HH:mm", CultureInfo.InvariantCulture); } };
            times(pvpViewRef);
            cal.Changed = () =>
            {
                if (cal.From == null) return;
                var last = pvpFights.LastOrDefault(x => x.First.Date == cal.From.Value);
                if (last != null) { ShowPvpFight(last); times(last); Render(); }
            };
            cal.ShowRange = (day, a, b) => ShowPvpRange(day, a, b);
            // the card is a share of the main window's height: the recap's window is short, so six weeks of days get room
            float need = 336 * Theme.K * UiScale;
            return new FormulaText { Title = "Fights", Icon = MaterialIcon.Calendar, Content = cal, Height = Math.Max(0.85f, need / Math.Max(1, Height)), Movable = true, MovedBy = pvpCalendarMovedBy, Moved = p => pvpCalendarMovedBy = p };
        }

        // the footer of a past fight's recap: which fight of its day, its time, the character
        string PvpViewNote()
        {
            var r = pvpViewRef;
            if (r == null) return null;
            var day = r.First.Date;
            var ofDay = pvpFights == null ? new List<FightRef> { r } : pvpFights.Where(x => x.First.Date == day).ToList();
            int n = Math.Max(1, ofDay.IndexOf(r) + 1);
            if (r.Manual)
                return L.F("Your time: {0} – {1} EVE on {2} · {3}", r.First.ToString("HH:mm", CultureInfo.InvariantCulture), r.Last.ToString("HH:mm", CultureInfo.InvariantCulture),
                    r.First.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), r.Pilot);
            return L.F("A past fight: {0} of {1} on {2} · {3} EVE · {4}", n, Math.Max(1, ofDay.Count),
                r.First.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), r.First.ToString("HH:mm", CultureInfo.InvariantCulture), r.Pilot)
                + (r.Grids > 1 ? " · " + L.F("{0} grids", r.Grids) : "");
        }

        // selftest: the history from a folder of logs, the last fight shown
        public void DemoPvpHistory(string dir, int index = -1)
        {
            DemoPvpLogDir = dir; pvpFights = null; pvpFightsBusy = false;
            ReadPvpFights(null);
            if (pvpFights != null && pvpFights.Count > 0) ShowPvpFight(pvpFights[index < 0 ? pvpFights.Count + index : index]);
        }
        // --pvp-history <logs dir> <dir>: the fights found in real logs (a list), the last one's recap and the calendar as
        // PNGs; offline (no network, nothing saved), the killmails as the EVE login file has them
        public static void ReplayHistory(string logDir, string dir, string[] range = null)
        {
            SelfTesting = true; Esi.FileOnly = true;
            Directory.CreateDirectory(dir);
            using (var f = new DpsForm(new[] { "Pilot" }, () => null, true))
            {
                Pvp = true; Competition = false;
                f.StartPvp();
                TestCompact(f, false);
                f.DemoPvpLogs = new List<string>(); f.pvpPilot = null;   // no character picked: all the logs' fights
                var sw = System.Diagnostics.Stopwatch.StartNew();
                f.DemoPvpHistory(logDir);
                // then as the HUD shows them: the character of the last fight
                if (f.pvpViewRef != null) { var who = f.pvpViewRef.Pilot; f.pvpFights = f.pvpFights.Where(x => x.Pilot == who).ToList(); }
                var sb = new StringBuilder();
                sb.AppendLine(f.pvpFights.Count + " fights, read in " + sw.ElapsedMilliseconds + " ms");
                foreach (var r in f.pvpFights)
                    sb.AppendLine(r.First.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " - " + r.Last.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " · " + r.Hits + " hits · " + r.Pilot + " · " + PvpFight.Who(r.Foe ?? "?") + " · " + Path.GetFileName(r.File));
                File.WriteAllText(Path.Combine(dir, "fights.txt"), sb.ToString(), new UTF8Encoding(false));
                Action<string> save = name => { f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight); using (var b = f.Draw()) b.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png); };
                if (f.pvpView != null)
                {
                    save("history_last.png");
                    using (var b = f.Draw()) FormulaWindow.SaveDemo(b, f.PvpCalendarCard(), 1, Path.Combine(dir, "history_calendar.png"));
                    f.StepPvpFight(-1); save("history_before_last.png");
                }
                // the battle of the most grids, and a time typed by hand (yyyy-MM-dd HH:mm:ss HH:mm:ss)
                var most = f.pvpFights.OrderByDescending(x => x.Grids).FirstOrDefault();
                if (most != null && most.Grids > 1 && f.ShowPvpFight(most)) { save("history_battle.png"); File.WriteAllText(Path.Combine(dir, "history_battle.txt"), f.WithView(f.RecapText), new UTF8Encoding(false)); }
                if (range != null && range.Length == 3)
                {
                    var why = f.ShowPvpRange(DateTime.ParseExact(range[0], "yyyy-MM-dd", CultureInfo.InvariantCulture), TimeSpan.Parse(range[1], CultureInfo.InvariantCulture), TimeSpan.Parse(range[2], CultureInfo.InvariantCulture));
                    if (why == null) { save("history_range.png"); File.WriteAllText(Path.Combine(dir, "history_range.txt"), f.WithView(f.RecapText), new UTF8Encoding(false)); }
                    else File.WriteAllText(Path.Combine(dir, "history_range.txt"), why);
                }
                f.pvpView = null;
                f.DemoPvp(PvpFitText); f.DemoSettings(true, null, false, "modes"); f.pageScroll["modes"] = 1000; f.Draw().Dispose(); save("history_settings_key.png");
            }
        }
        // a recap function on the past fight's view (as the copy key)
        string WithView(Func<string> fn) { var keep = pvpFight; if (pvpView != null) pvpFight = pvpView; try { return fn(); } finally { pvpFight = keep; } }
        public int DemoPvpFightCount { get { return pvpFights == null ? -1 : pvpFights.Count; } }
        public FormulaText DemoPvpCalendar() { return PvpCalendarCard(); }
    }
}
