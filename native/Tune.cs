// Tune.cs - the tuning registry (owner, 20.11.2026): every number the meter's logic works with, by name, with its
// default, its limits and a line on what it does. The code reads Tune.X.V instead of a literal; the Tuning window
// (TuneWindow.cs) changes the values live.
// Gating: the values are read from %LOCALAPPDATA%\The Norns\tuning.json only when tuning is on - the --tune switch or a
// test build (build.ps1 -Test). A release build without --tune, --selftest-dps, --demo-anim and --bench always run on
// the defaults, so a file left behind never changes a release, a self-test render or the site's recordings.
// The file is checked once a second from the log poll (UI thread); a file that does not parse leaves the values as they are.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace TheNorns
{
    static class Tune
    {
        public sealed class P
        {
            public string Key, Group, Label, Unit, Help;
            public double Def, Min, Max, Step;
            public bool Int, NewEventsOnly;
            public double V;
            public bool Changed { get { return Math.Abs(V - Def) > 1e-9; } }
            public int I { get { return (int)Math.Round(V); } }
        }

        static readonly List<P> all = new List<P>();
        public static IList<P> All { get { return all; } }
        public static IEnumerable<string> Groups { get { return all.Select(p => p.Group).Distinct(); } }
        // goes up on every change: the meter's caches compare it (DpsStats)
        public static int Version;
        public static bool Enabled;
        public static bool AnyChanged { get { return all.Any(p => p.Changed); } }
        // the keys that differ from their defaults (a session saved while tuned keeps them: code review 1.8.1, B4)
        public static List<string> ChangedKeys() { return all.Where(p => p.Changed).Select(p => p.Key).ToList(); }

        static P D(string group, string key, string label, string unit, double def, double min, double max, double step, string help,
                   bool isInt = false, bool newOnly = false)
        {
            var p = new P { Group = group, Key = key, Label = label, Unit = unit, Def = def, Min = min, Max = max, Step = step, Help = help,
                            Int = isInt, NewEventsOnly = newOnly, V = def };
            all.Add(p);
            return p;
        }

        // ---- Log ----
        public static readonly P LogPollMs = D("Log", "log.poll_ms", "Log reading", "ms", 1000, 200, 5000, 50,
            "How often The Norns reads new lines from your combat logs. Lower = numbers react faster but use a bit more CPU. Default: once a second.", true);
        public static readonly P LogNewFileKb = D("Log", "log.new_file_tail_kb", "New character: read back", "KB", 16, 0, 256, 1,
            "When you log in another character mid-session, The Norns reads this much of the end of its log, so its DPS line is full at once.", true, true);
        public static readonly P LogRescanS = D("Log", "log.rescan_s", "Look for new characters", "s", 10, 2, 60, 1,
            "How often The Norns checks the Gamelogs folder for a log of a new character: a relog or one more client.", true);
        public static readonly P LogRecentMin = D("Log", "log.recent_min", "Fresh log age", "min", 30, 1, 240, 1,
            "At start, a combat log written within this time counts as the character's current one. Older logs are from past sessions and are skipped.", true, true);

        // ---- Vorton projector ----
        public static readonly P VortonKernelS = D("Vorton projector", "vorton.kernel_s", "Line smoothing", "s", 3, 0.5, 10, 0.1,
            "How smooth the DPS lines are: every Vorton hit is spread over this many seconds each side. Higher = calmer lines that show a change later.");
        public static readonly P VortonNowS = D("Vorton projector", "vorton.now_s", "DPS number window", "s", 10, 2, 60, 1,
            "The big DPS numbers average the damage over this many last seconds. Shorter = jumpy numbers, longer = steady numbers.", true);

        // ---- Smartbombs ----
        public static readonly P SbCycleGapS = D("Smartbombs", "sb.cycle_gap_s", "Pause between volleys", "s", 6, 1, 20, 0.1,
            "Smartbombs fire in volleys. If no smartbomb hit lands for this long, the next hits start a new volley. Raise it if one volley splits in two.");
        public static readonly P SbMinGcd = D("Smartbombs", "sb.min_gcd", "Smallest volley that counts", "", 3, 1, 8, 1,
            "Every rat in range takes one hit from each smartbomb, so a volley tells how many you fit. A volley cut by dying rats (fewer hits than this) is not counted.", true);
        public static readonly P SbMaxSlots = D("Smartbombs", "sb.max_slots", "Max smartbombs fitted", "", 8, 1, 8, 1,
            "The most smartbombs a ship can fit (its high slots). The Norns never counts more than this.", true);
        public static readonly P SbVotesToLock = D("Smartbombs", "sb.votes_to_lock", "Volleys to agree", "", 2, 1, 6, 1,
            "How many full volleys must show the same number of smartbombs before The Norns fixes that number for the site.", true);
        public static readonly P SbDefaultPeriodS = D("Smartbombs", "sb.default_period_s", "Default cycle time", "s", 9, 2, 30, 0.1,
            "Your smartbomb cycle time until The Norns measures it from two volleys. Smartbomb DPS is a volley's damage divided by this time.");
        public static readonly P SbQuietPeriods = D("Smartbombs", "sb.quiet_periods", "Bars drop after", "periods", 2, 1, 6, 0.1,
            "After the last volley the bars stay up for this many cycles (+1 s), then drop to zero: the smartbombs are off or the site is clear.");

        // ---- Anomaly timer ----
        public static readonly P WarpDedupeS = D("Anomaly timer", "warp.dedupe_s", "One fleet warp within", "s", 10, 1, 60, 1,
            "Every fleet member's log writes \"Following <leader> in warp\" for the same warp. Lines within this time count as one warp, not several sites.", true, true);
        public static readonly P IdleGapS = D("Anomaly timer", "warp.idle_gap_s", "Break between warps", "s", 120, 10, 900, 5,
            "A warp with no shooting since the last warp is a re-warp: the site was taken. If the gap is longer than this, you docked or took a break, and no timer shows.", true);
        public static readonly P NoClientAfterS = D("Anomaly timer", "warp.no_client_after_s", "No client after", "s", 5, 1, 60, 1,
            "If no EVE client is open for this long (longer than a relog), the timer goes out and the graph says no client is running.", true);
        public static readonly P CountUpS = D("Anomaly timer", "timer.count_up_s", "Clear time count-up", "s", 1.4, 0.1, 5, 0.05,
            "After the fleet warps out, the site's clear time counts up from 00:00 in this many seconds.");
        public static readonly P LinesDownS = D("Anomaly timer", "timer.lines_down_s", "DPS lines drop", "s", 0.7, 0.05, 3, 0.05,
            "When the fleet warps out, the Vorton DPS lines drop down in this time to make room for the clear time.");
        public static readonly P TimerInS = D("Anomaly timer", "timer.in_s", "Clear time fades in", "s", 0.6, 0.05, 3, 0.05,
            "Then the clear time fades in, in this time.");
        public static readonly P TimerOutS = D("Anomaly timer", "timer.out_s", "Clear time fades out", "s", 0.15, 0.02, 3, 0.01,
            "The first shot on the next site hides the clear time in this time.");
        public static readonly P LinesBackS = D("Anomaly timer", "timer.lines_back_s", "DPS lines rise back", "s", 0.6, 0.05, 3, 0.05,
            "Then the DPS lines rise back in this time.");
        public static readonly P WarpingAfterS = D("Anomaly timer", "warp.warping_after_s", "Power display slows after", "s", 8, 0, 60, 1,
            "If the fleet warped and nobody has shot since, after this long the small power display slows down: the fleet is between sites.", true);
        public static readonly P WarpAnimS = D("Anomaly timer", "warp.anim_s", "Warp effect lasts", "s", 20, 3, 60, 1,
            "With the Warp animation, the power display jumps to warp when the fleet warps and comes out after this long, or at the first shot on a site.");

        // ---- ISK grid ----
        public static readonly P IskHeatMin = D("ISK grid", "isk.heat_min", "Coldest bounty", "ISK", 3000, 100, 100000, 100,
            "Bounty ticks this small or smaller (frigates, cruisers) show almost black on the ISK grid.", true);
        public static readonly P IskHeatMax = D("ISK grid", "isk.heat_max", "Hottest bounty", "ISK", 270000, 10000, 5000000, 1000,
            "Bounty ticks this big or bigger (battleships, commanders) show in full yellow. Between the two the colour scale is logarithmic.", true);
        public static readonly P IskNeighbourShare = D("ISK grid", "isk.neighbour_share", "Heat from neighbours", "", 0.4, 0, 1, 0.01,
            "How much each dot takes from the 8 dots around it, so the grid reads as a heat map. 0 = every tick on its own.");
        public static readonly P IskDiagonalWeight = D("ISK grid", "isk.diagonal_weight", "Corner neighbours", "", 0.5, 0, 1, 0.05,
            "How much the corner dots count against the side dots (1) when the dots share heat.");
        public static readonly P IskSpawnTickX = D("ISK grid", "isk.spawn_tick_x", "Spawn bounty size", "x median", 4, 1, 20, 0.5,
            "A bounty at least this many times the site's typical tick, paid right after you hit a faction NPC, titan or dread, is that spawn's bounty and gets its own colour.");
        public static readonly P IskPendingS = D("ISK grid", "isk.pending_s", "Unpaid spawn shown for", "s", 90, 10, 600, 5,
            "A rare spawn (faction, titan, dread) you hit in this time, whose bounty has not come yet, shows as a marked dot after the last tick.", true);
        public static readonly P IskPendingMax = D("ISK grid", "isk.pending_max", "Unpaid spawns at most", "", 3, 0, 10, 1,
            "How many such unpaid rare spawns the grid shows at once.", true);

        // ---- Alerts ----
        public static readonly P OnGridS = D("Alerts", "alert.on_grid_s", "On grid for", "s", 20, 2, 120, 1,
            "A titan or a dread counts as on grid while it shot you or you shot it within this time. Meanwhile the hull glows and the tray icon flashes.", true);
        public static readonly P HeatRiseTau = D("Alerts", "alert.heat_rise_tau", "Hull glows up", "τ s", 0.35, 0.02, 5, 0.01,
            "How fast the hull glows red (titan) or yellow (dread) when one lands. Full glow after about 3× this time.");
        public static readonly P HeatFallTau = D("Alerts", "alert.heat_fall_tau", "Hull cools down", "τ s", 3.5, 0.1, 30, 0.1,
            "How fast the glow fades after the titan or dread is gone.");
        public static readonly P SpawnSameMin = D("Alerts", "alert.spawn_same_min", "Same spawn within", "min", 10, 1, 120, 1,
            "The same NPC name seen again within this time is the same spawn, not a new one. Read logs always uses the default.", true, true);
        public static readonly P KindNearBeforeS = D("Alerts", "alert.kind_near_before_s", "Bounty after the hit", "s", 4, 0, 30, 0.5,
            "A bounty tick that comes up to this long after you hit a rare NPC belongs to that NPC.");
        public static readonly P SoundRecentS = D("Alerts", "alert.sound_recent_s", "Alert sound only for", "s", 60, 5, 600, 5,
            "The alert sound plays only for a spawn this fresh. Old spawns that The Norns reads from the log at start stay silent.", true);

        // ---- PvP HUD (owner, 29.11.2026: the PvP mode's times and limits) ----
        public static readonly P PvpGapS = D("PvP HUD", "pvp.fight_gap_s", "New fight after", "s", 30, 10, 600, 5,
            "No hostile line for this long, or for the cycles below if longer: the fight is over, and the next line starts a new one. A gate jump or a fleet warp ends it at once.", true);
        public static readonly P PvpBattleJoinS = D("PvP HUD", "pvp.battle_join_s", "Battle joins grids within", "s", 300, 60, 1800, 30,
            "Past fights (Show last fight recap): a fight that ended in a fleet warp and the next one within this time are one battle, one recap. A gate jump between them ends the battle.", true);
        public static readonly P PvpGapCycles = D("PvP HUD", "pvp.fight_gap_cycles", "Or weapon cycles", "", 3, 1, 10, 1,
            "The fight is over after this many cycles of your slowest weapon with no hostile line, when that is longer than \"New fight after\".", true);
        public static readonly P PvpIdleS = D("PvP HUD", "pvp.idle_s", "Placeholders after", "s", 30, 5, 300, 1,
            "No combat line for this long: the HUD blocks go back to their placeholders.", true);
        public static readonly P PvpRecapS = D("PvP HUD", "pvp.recap_s", "Recap after", "s", 20, 5, 120, 1,
            "No combat line for this long: the fight is over and the fight recap shows.", true);
        public static readonly P PvpPodS = D("PvP HUD", "pvp.pod_s", "EWAR pod stays", "s", 20, 5, 120, 1,
            "A scram, point, neut or nos pod stays this long after the pilot's last line on you.", true);
        public static readonly P PvpCapS = D("PvP HUD", "pvp.cap_s", "Neut and reps window", "s", 10, 2, 60, 1,
            "Neut, nos and remote reps on you per second: over this many last seconds. Capacitor empty also shows this long.", true);
        public static readonly P PvpTypesS = D("PvP HUD", "pvp.types_s", "Damage types window", "s", 3, 1, 20, 0.5,
            "The damage type icons light up for the types of the hits in this many last seconds.");
        public static readonly P PvpAppS = D("PvP HUD", "pvp.app_s", "Application window", "s", 20, 5, 120, 1,
            "APPLICATION shows the hit quality of this many last seconds. The recap keeps the whole fight.", true);
        public static readonly P PvpStopCycles = D("PvP HUD", "pvp.stop_cycles", "Weapon stopped after", "cycles", 3, 1, 10, 1,
            "A weapon with no shot for this many of its own cycles has stopped: its row dims and its DPS goes to 0. Its cycle is the gap seen between its shots.", true);
        public static readonly P PvpStopMinS = D("PvP HUD", "pvp.stop_min_s", "Weapon stopped, at least", "s", 6, 2, 30, 0.5,
            "The weapon stopped rule never waits less than this, for weapons with a short cycle.");
        public static readonly P PvpAppRows = D("PvP HUD", "pvp.app_rows", "Application rows", "", 3, 1, 6, 1,
            "The most weapon rows in APPLICATION. A fit with fewer weapon groups uses fewer rows.", true);
        public static readonly P PvpCapDryPct = D("PvP HUD", "pvp.cap_dry_pct", "Capacitor empty: neut took", "%", 25, 5, 75, 1,
            "A neut that took this share of its usual amount or less found the capacitor empty: yours (an enemy neut) or the target's (your neut).", true);

        public static readonly P PvpRecapRows = D("PvP HUD", "pvp.recap_rows", "Recap timeline rows", "", 6, 3, 20, 1,
            "The fight recap shows this many timeline rows; the wheel scrolls the rest. A saved picture always holds the whole timeline.", true);

        // ---- PvP damage: Applied % and the target's resists from your hits ----
        public static readonly P PvpResistHits = D("PvP damage", "pvp.resist_hits", "Resists need hits", "hits", 4, 2, 30, 1,
            "A target resist (≈) shows after this many hits of one damage type. More hits: a surer value that comes later.", true);
        public static readonly P PvpResistPct = D("PvP damage", "pvp.resist_pct", "Full hit percentile", "%", 90, 50, 100, 1,
            "Your best hits are the ones that applied in full: this percentile of your hits against the raw damage gives the resist. Lower: higher resists.", true);

        // ---- EVE login (ESI) ----
        public static readonly P EsiSkillsMin = D("EVE login", "esi.skills_min", "Skills read every", "min", 60, 15, 1440, 5,
            "How often the app reads the skills and implants of the characters logged in with EVE.", true);
        public static readonly P EsiKillWatchMin = D("EVE login", "esi.kill_watch_min", "Kills watched for", "min", 15, 5, 60, 1,
            "After a fight, the app looks for its killmail this long. Then the recap says No kill.", true);
        public static readonly P EsiKillReadS = D("EVE login", "esi.kill_read_s", "Kills read every", "s", 60, 60, 300, 10,
            "How often the app reads your killmails after a fight. EVE refreshes that list only every 5 min.", true);

        // ---- Lightning rod ----
        public static readonly P RodWindowS = D("Lightning rod", "rod.window_s", "Number window", "s", 10, 2, 60, 1,
            "The Lightning rod numbers (damage through the runner, damage the runner takes) average over this many last seconds.", true);

        // ---- the file ----
        public static string FileOverride;   // selftest: a file in the self-test folder, never the user's
        public static string FilePath { get { return FileOverride ?? Path.Combine(AppInfo.DataDir, "tuning.json"); } }
        static DateTime fileTime = DateTime.MinValue;
        public static string LastError;

        public static P Find(string key) { return all.FirstOrDefault(p => p.Key == key); }

        // --tune or a test build: read tuning.json now and on every change
        public static void Init(bool enabled)
        {
            Enabled = enabled;
            if (enabled) Load(true);
        }

        public static void Poll()
        {
            if (!Enabled) return;
            DateTime t;
            try { t = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue; } catch { return; }
            if (t != fileTime) Load(false);
        }

        internal static void Load(bool first)
        {
            try
            {
                if (!File.Exists(FilePath)) { fileTime = DateTime.MinValue; return; }
                var t = File.GetLastWriteTimeUtc(FilePath);
                var d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) throw new FormatException("not a JSON object");
                var read = new double[all.Count];   // all of it parsed first: a bad value leaves every value as it was
                for (int i = 0; i < all.Count; i++)
                {
                    object o;
                    double v = all[i].Def;
                    if (d.TryGetValue(all[i].Key, out o) && o != null) v = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                    read[i] = Clamp(all[i], v);
                }
                for (int i = 0; i < all.Count; i++) all[i].V = read[i];
                fileTime = t;   // only after a good read: a half-written file is tried again at the next poll
                LastError = null;
                Version++;
            }
            catch (Exception ex) { LastError = "tuning.json: " + ex.Message; }
        }

        static double Clamp(P p, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) v = p.Def;
            v = Math.Max(p.Min, Math.Min(p.Max, v));
            return p.Int ? Math.Round(v) : v;
        }

        public static void Set(P p, double v)
        {
            v = Clamp(p, v);
            if (Math.Abs(v - p.V) < 1e-12) return;
            p.V = v;
            Version++;
            Save();
        }

        public static void ResetAll()
        {
            foreach (var p in all) p.V = p.Def;
            Version++;
            Save();
        }

        // the Tuning window's Delete key (owner, 23.11.2026): every value back to its default, the file deleted, tuning off
        public static void Delete()
        {
            foreach (var p in all) p.V = p.Def;
            Version++;
            try { if (File.Exists(FilePath)) File.Delete(FilePath); LastError = null; }
            catch (Exception ex) { LastError = "tuning.json: " + ex.Message; }
            fileTime = DateTime.MinValue;
            Enabled = false;
        }

        // only the values that differ from their defaults; the file is the user's, so a missing key means the default
        public static void Save()
        {
            if (!Enabled) return;
            try
            {
                Directory.CreateDirectory(AppInfo.DataDir);
                var sb = new StringBuilder("{\n");
                var changed = all.Where(p => p.Changed).ToList();
                for (int i = 0; i < changed.Count; i++)
                    sb.Append("  \"").Append(changed[i].Key).Append("\": ").Append(changed[i].V.ToString("R", CultureInfo.InvariantCulture))
                      .Append(i < changed.Count - 1 ? ",\n" : "\n");
                sb.Append("}\n");
                ConfigStore.WriteAtomic(FilePath, sb.ToString(), null);   // the whole file or the old one (code review 1.8.1, C5)
                fileTime = File.GetLastWriteTimeUtc(FilePath);
                LastError = null;
            }
            catch (Exception ex) { LastError = "tuning.json: " + ex.Message; }
        }

        public static string Format(P p, double v)
        {
            if (p.Int) return ((long)Math.Round(v)).ToString("N0", CultureInfo.InvariantCulture).Replace(",", " ");
            int dec = p.Step >= 1 ? 0 : p.Step >= 0.1 ? 1 : p.Step >= 0.01 ? 2 : 3;
            return v.ToString("F" + dec, CultureInfo.InvariantCulture);
        }
    }
}
