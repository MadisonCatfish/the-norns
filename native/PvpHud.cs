// PvpHud.cs - PvP mode: the main screen's HUD (owner, 28.11.2026; Figma "The Norn", section 10 "PvP mode").
// The three modules give way to three blocks: MY SHIP (the fit's resists of one tank layer against the damage types
// hitting it), TARGET (the last ship shot: its hull base resists and the types to shoot) and APPLICATION (hit
// quality per weapon). Compact: my resists and the target's bars only (frame "PvP / Mini").
// One log, one window (owner): the character picked when PvP mode starts; with one log followed it is that one.
// Incoming damage types come from the weapon's name (pvp_db.json). Certain for drones, smartbombs, Vorton, named
// missiles, and a turret's types that all its charges deal (laser EM, hybrid THM + KIN, Entropic THM + EXP,
// projectile KIN); the other possible types (no ammo in the log) show dimmed and never raise the alarm (owner, 28.11.2026). Kills: there is no "destroyed" line; the target's name turns into "Wreck of: <Ship> - ...".
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TheNorns
{
    // one fight in one log: the picked character's events, the ship it shoots, the kill
    sealed class PvpFight
    {
        public const double GapS = 60;        // no combat line for this long: the next one starts a new fight
        public const double IncomingS = 3;    // the damage types hitting me: the last 3 s (owner, 28.11.2026)
        public readonly List<DmgEvent> Events = new List<DmgEvent>();
        public DateTime Last = DateTime.MinValue;
        public string Target, TargetShip, TargetName;   // the last ship shot, as the log names it
        public DateTime? KilledAt;                       // the first shot on its wreck
        public string WreckOf; public int WreckVolleys;

        public void Clear() { Events.Clear(); Last = DateTime.MinValue; Target = TargetShip = TargetName = WreckOf = null; KilledAt = null; WreckVolleys = 0; }

        public void Add(DmgEvent e)
        {
            if (Last != DateTime.MinValue && (e.T - Last).TotalSeconds > GapS) Clear();
            if (e.T > Last) Last = e.T;
            Events.Add(e);
            if (!e.Out || string.IsNullOrEmpty(e.Other)) return;
            if (IsWreck(e.Other))
            {
                var ship = WreckShip(e.Other);
                if (KilledAt == null || WreckOf != ship) { KilledAt = e.T; WreckOf = ship; WreckVolleys = 0; }
                WreckVolleys++;
                return;
            }
            Target = e.Other; TargetShip = ShipOf(e.Other); TargetName = NameOf(e.Other); KilledAt = null; WreckOf = null;
        }

        public static bool IsWreck(string other) { return (other ?? "").StartsWith("Wreck of:", StringComparison.OrdinalIgnoreCase); }
        // "U MAI DI[SRMN](Gnosis)": the ship is in the last brackets; an NPC has none
        public static string ShipOf(string other)
        {
            var m = Regex.Match(other ?? "", @"\(([^()]+)\)\s*$");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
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
        public sealed class Weapon { public string Name; public int[] Count = new int[7]; public int Shots { get { return Count.Sum(); } } }
        // the pilot's shots of this fight per weapon (not the ones on a wreck), the most used first
        public List<Weapon> Application()
        {
            var by = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Events)
            {
                if (!e.Out || IsWreck(e.Other)) continue;
                var name = string.IsNullOrEmpty(e.Weapon) ? "?" : e.Weapon;
                Weapon w;
                if (!by.TryGetValue(name, out w)) by[name] = w = new Weapon { Name = name };
                w.Count[QualityOf(e.Quality)]++;
            }
            return by.Values.OrderByDescending(w => w.Shots).ToList();
        }
        // good hits: Wrecks to Hits
        public static double Good(int[] c) { int n = c.Sum(); return n == 0 ? 0 : (double)(c[0] + c[1] + c[2] + c[3]) / n; }
    }

    partial class DpsForm
    {
        readonly PvpFight pvpFight = new PvpFight();
        float pvpContentH;                  // the HUD's height in the last frame: the body follows it (Body.cs DesiredHeight)
        string pvpPilot;                    // the log read in PvP mode (picked when the mode starts)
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

        // the events of the picked log go to the fight (from the poll and the self-tests)
        void FeedPvp(IEnumerable<DmgEvent> es)
        {
            if (!Pvp || es == null) return;
            var p = PvpLogPilot();
            if (p == null) return;
            foreach (var e in es) if (string.Equals(e.Pilot, p, StringComparison.OrdinalIgnoreCase)) pvpFight.Add(e);
        }
        public void DemoPvpLines(string pilot, IEnumerable<string> lines)   // selftest: real log lines through the parser
        {
            pvpFight.Clear();
            FeedPvp(lines.Select(l => GameLogParser.Parse(l, pilot)).Where(e => e != null).ToList());
        }

        bool ActivatePvpHud(string id)
        {
            if (id.StartsWith("pvp:log:")) { pvpPilot = id.Substring(8); pvpFight.Clear(); return true; }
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
            if (PvpLogPilot() == null) return PaintPvpPick(g, c);
            float gap = U(6), line = Math.Max(1f, U(0.5f));
            Action<float> sep = ly => { using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, ly, c.Width, line); };
            float y = PaintPvpShip(g, c, c.Top, now);
            y += gap; sep(y); y += line + gap;
            if (Compact) return PaintPvpTargetBars(g, c, y, true);
            y = PaintPvpTarget(g, c, y);
            y += gap; sep(y); y += line + gap;
            return PaintPvpApplication(g, RectangleF.FromLTRB(c.Left, y, c.Right, c.Bottom + U(400)));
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

        // MY SHIP: per damage type, [hitting me][my resist], the resist bar and its value
        float PaintPvpShip(Graphics g, RectangleF c, float y, DateTime now)
        {
            var r = pvpRes;
            bool read = PvpFitText.Length > 0 && pvpFor == PvpFitText && r != null && pvpErr == null;
            int layer = read ? PvpLayer(r) : 0;
            if (!Compact) y = PvpTitle(g, c, y, read ? L.T("My ship") + " · " + r.Ship + " · " + LayerName(layer) : L.T("My ship"));
            if (!read)
            {
                string why = PvpFitText.Length == 0 ? L.T("No fit: paste it in Settings → Modes → PvP.") : pvpErr ?? L.T("Reading the fit…");
                return PvpDim(g, c, y + U(2), why);
            }
            var inc = pvpFight.Incoming(now);
            var res = r.ResistShown[layer];
            // the weak types: within 2 points of the lowest; none when the four are within 5 points (an even tank)
            int min = res.Min(), max = res.Max(), strong = Array.IndexOf(res, max);
            bool even = max - min < 5;
            Func<int, bool> weak = k => !even && res[k] <= min + 2;
            bool hole = Enumerable.Range(0, 4).Any(k => weak(k) && inc[k] == 2), holds = !hole && inc.Any(v => v == 2);
            if (!Compact) PvpRight(g, c, y - U(12), holds ? L.T("Holds") : L.T("From fit"), holds ? ModeGreen : Color.FromArgb(120, BodyTheme.Ink));
            float rowH = Compact ? U(11.5f) : U(12.5f), d = U(9), x0 = c.Left + U(1);
            float lx = x0 + 2 * d + U(7), bx = lx + U(20), vw = U(24), bw = c.Right - vw - U(4) - bx;
            var lf = NornsFonts.Screen(U(6.2f));
            bool blinkOn = Potato || SelfTesting || (Clock % 0.8) < 0.5;
            float top = y;
            for (int k = 0; k < 4; k++)
            {
                float cy = y + rowH / 2;
                var col = DamageColor(PvpTypes[k]);
                bool alarm = weak(k) && inc[k] == 2;
                PvpTypeIcon(g, x0, cy - d / 2, d, PvpTypes[k], inc[k], alarm && blinkOn);
                PvpTypeIcon(g, x0 + d + U(3), cy - d / 2, d, PvpTypes[k], 3, alarm && blinkOn);
                using (var b = new SolidBrush(alarm ? AlarmRed : BodyTheme.Label)) g.DrawString(PvpTypeLabels[k], lf, b, lx, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                var track = new RectangleF(bx, cy - U(2.6f), bw, U(5.2f));
                using (var b = new SolidBrush(Color.FromArgb(18, BodyTheme.Ink))) g.FillRectangle(b, track);
                var fill = new RectangleF(track.Left, track.Top, track.Width * Math.Max(0, Math.Min(100, res[k])) / 100f, track.Height);
                using (var b = new SolidBrush(col)) g.FillRectangle(b, fill);
                if (alarm) using (var pen = new Pen(AlarmRed, Math.Max(1f, U(0.8f)))) g.DrawRectangle(pen, track.Left - U(1), track.Top - U(1), track.Width + U(2), track.Height + U(2));
                if (k == strong && !even)
                {
                    using (var pen = new Pen(BodyTheme.Accent, Math.Max(1f, U(0.7f)))) g.DrawRectangle(pen, fill.Left - U(0.6f), fill.Top - U(0.6f), fill.Width + U(1.2f), fill.Height + U(1.2f));
                    var mf = NornsFonts.Screen(U(4.6f));
                    var mt = L.T("Max").ToUpperInvariant();
                    float mw = g.MeasureString(mt, mf, 1000, StringFormat.GenericTypographic).Width;
                    if (fill.Right + U(3) + mw < track.Right)
                        using (var b = new SolidBrush(BodyTheme.Accent)) g.DrawString(mt, mf, b, fill.Right + U(3), cy - mf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                }
                var vs = res[k] + "%";
                var vf = NornsFonts.Screen(U(6.6f));
                float tw = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(alarm ? AlarmRed : BodyTheme.Ink)) g.DrawString(vs, vf, b, c.Right - tw, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                y += rowH;
            }
            // every type hitting me is on a closed resist: the rows in one frame
            if (holds)
                using (var p = Round(RectangleF.FromLTRB(c.Left - U(2), top - U(1.5f), c.Right + U(2), y + U(1)), 5))
                using (var pen = new Pen(Color.FromArgb(150, ModeGreen), Math.Max(1f, U(0.7f)))) g.DrawPath(pen, p);
            return y;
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
        float PaintPvpTarget(Graphics g, RectangleF c, float y)
        {
            var f = pvpFight;
            string ship = f.KilledAt != null ? f.WreckOf : f.TargetShip;
            y = PvpTitle(g, c, y, ship != null ? L.T("Target") + " · " + ship : f.Target != null ? L.T("Target") + " · " + f.TargetName : L.T("Target"));
            if (f.KilledAt != null)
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
                return PvpText(g, c, y, L.F("You are shooting a wreck · {0} volleys since {1}", f.WreckVolleys, f.KilledAt.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), BodyTheme.Accent);
            }
            if (f.Target == null) return PvpDim(g, c, y + U(2), L.T("No target · waiting for the first hit"));
            return PaintPvpTargetBars(g, c, y, false);
        }

        // the target's hull base resists: SHD and ARM, each type's cell as wide as the damage it lets through; SHOOT
        float PaintPvpTargetBars(Graphics g, RectangleF c, float y, bool mini)
        {
            var f = pvpFight;
            if (mini && f.KilledAt != null) return PvpText(g, c, y, L.T("Target destroyed"), AlarmRed);
            if (f.Target == null) return PvpDim(g, c, y, L.T("No target · waiting for the first hit"));
            if (f.TargetShip == null) return PvpDim(g, c, y + (mini ? 0 : U(2)), L.T("NPC: resists unknown."));
            string table;
            var rec = PvpDb.Find(f.TargetShip, out table);
            var res = rec != null && table == "ships" ? rec["res"] as Dictionary<string, object> : null;
            if (res == null) return PvpDim(g, c, y + U(2), L.F("Not in the ship database: {0}", f.TargetShip));
            var sh = PvpDb.Nums(res["sh"]); var ar = PvpDb.Nums(res["ar"]);
            Func<double[], List<int>> weakest = v => { double m = v.Min(); return Enumerable.Range(0, 4).Where(k => v[k] <= m + 2.5).ToList(); };
            var wsh = weakest(sh); var war = weakest(ar);
            // SHOOT and the shield's weakest types, at the right of the title (mini: a row of its own)
            float iy = mini ? y : y - U(12);
            float d = U(9), x = c.Right - d;
            bool any = wsh.Count == 4;
            if (any)
            {
                var at = L.T("Any").ToUpperInvariant();
                var af = TitleFont(at, U(5.6f));
                float aw = g.MeasureString(at, af, 1000, StringFormat.GenericTypographic).Width;
                x = c.Right - aw; Glow(g, at, af, BodyTheme.Accent, x, iy + U(1.6f)); x -= U(4);
            }
            else
                for (int i = wsh.Count - 1; i >= 0; i--) { PvpTypeIcon(g, x, iy, d, PvpTypes[wsh[i]], 3, false); x -= d + U(2); }
            var st = L.T("Shoot").ToUpperInvariant();
            var sf = TitleFont(st, U(5.6f));
            float sw = g.MeasureString(st, sf, 1000, StringFormat.GenericTypographic).Width;
            Glow(g, st, sf, BodyTheme.Accent, x - sw + (any ? 0 : d - U(1)) - U(2), iy + U(1.6f));
            if (mini) y += U(12);
            var lf = NornsFonts.Screen(U(5.2f));
            float bx = c.Left + U(20), bw = c.Right - bx, gapW = U(2), rowH = U(9);
            var rows = new[] { Tuple.Create(L.T("SHD"), sh), Tuple.Create(L.T("ARM"), ar) };
            foreach (var row in rows)
            {
                float cy = y + rowH / 2;
                using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString(row.Item1, lf, b, c.Left, cy - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                double through = row.Item2.Sum(v => 100 - v);
                float x2 = bx, avail = bw - 3 * gapW;
                for (int k = 0; k < 4; k++)
                {
                    float w = through <= 0 ? avail / 4 : (float)(avail * (100 - row.Item2[k]) / through);
                    if (w < U(1.5f)) w = U(1.5f);
                    using (var p = Round(new RectangleF(x2, cy - U(2.8f), w, U(5.6f)), 1.5f)) using (var b = new SolidBrush(Color.FromArgb(205, DamageColor(PvpTypes[k])))) g.FillPath(b, p);
                    x2 += w + gapW;
                }
                y += rowH;
            }
            if (mini) return y;
            Func<List<int>, string> names = ks => ks.Count == 4 ? L.T("none") : string.Join(" / ", ks.Select(k => PvpTypeLabels[k]));
            string hint = wsh.Count == 4 && war.Count == 4 ? L.T("Hull base: no weak type") : L.F("Hull base: weakest {0} on shield · {1} on armor", names(wsh), names(war));
            return PvpDim(g, c, y + U(2), hint);
        }

        // APPLICATION: hit quality per weapon this fight, Wrecks (white) to Misses (dark)
        float PaintPvpApplication(Graphics g, RectangleF c)
        {
            float y = PvpTitle(g, c, c.Top, L.T("Application"));
            var ws = pvpFight.Application();
            if (ws.Count == 0) return PvpDim(g, c, y + U(2), L.T("No shots yet"));
            var all = new int[7];
            foreach (var w in ws) for (int i = 0; i < 7; i++) all[i] += w.Count[i];
            var tf = NornsFonts.Screen(U(8.2f));
            var ts = Math.Round(PvpFight.Good(all) * 100) + "%";
            float tw = g.MeasureString(ts, tf, 1000, StringFormat.GenericTypographic).Width;
            using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(ts, tf, b, c.Right - tw, y - U(13), StringFormat.GenericTypographic);
            float rowH = U(11), nameW = c.Width * 0.42f, vw = U(24);
            var vf = NornsFonts.Screen(U(6.4f));
            int[] shade = { 255, 215, 175, 140, 100, 70, 40 };
            string hint = null;
            foreach (var w in ws.Take(4))
            {
                float cy = y + rowH / 2;
                var nf = TextFont(w.Name, U(6.8f));
                using (var b = new SolidBrush(BodyTheme.Label))
                    g.DrawString(w.Name, nf, b, new RectangleF(c.Left, cy - nf.GetHeight(g) / 2, nameW - U(4), nf.GetHeight(g) + U(1)),
                        new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                float bx = c.Left + nameW, bw = c.Right - vw - U(4) - bx, x = bx;
                int n = w.Shots;
                for (int i = 0; i < 7; i++)
                {
                    if (w.Count[i] == 0) continue;
                    float sw = bw * w.Count[i] / n;
                    using (var b = new SolidBrush(Color.FromArgb(shade[i], BodyTheme.Ink))) g.FillRectangle(b, x, cy - U(2.8f), sw, U(5.6f));
                    x += sw;
                }
                var vs = Math.Round(PvpFight.Good(w.Count) * 100) + "%";
                float vw2 = g.MeasureString(vs, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(vs, vf, b, c.Right - vw2, cy - vf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                // the hint: the first weapon with many weak hits or misses (2 shots at least, owner 28.11.2026)
                if (hint == null && n >= 2)
                {
                    int weakPct = (int)Math.Round(100.0 * (w.Count[4] + w.Count[5]) / n), missPct = (int)Math.Round(100.0 * w.Count[6] / n);
                    if (missPct >= 35) hint = L.F("{0}: {1}% misses — target out of range", w.Name, missPct);
                    else if (weakPct >= 35) hint = L.F("{0}: {1}% glances / grazes — target fast or out of range", w.Name, weakPct);
                }
                y += rowH;
            }
            return hint != null ? PvpText(g, c, y + U(2), hint, BodyTheme.Accent) : y;
        }
    }
}
