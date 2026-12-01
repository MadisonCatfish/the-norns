// Body.cs - the DPS meter as a piece of hardware (the Norns redesign, sketch "MorduSide" approved 26.10.2026):
//   * a Mordu's Legion steel-blue body with parametric-smoothed corners; dragged by any part of the body;
//   * top strip: ノルン + LOG lamp; right-aligned: Close, the LOG / RST plate, a printed dot, the power display
//     (a tilted mini screen running the loadersz "working" animation, indicator only); Close is pale grey, red under the mouse;
//   * a recessed OLED screen: DPS OUT · TOTAL (pilot lines white to dark grey), SMARTBOMBS · DPS (one column per
//     module), the ISK heat grid (every bounty tick of every client, acid-yellow scale, neighbours share heat);
//   * printed markings on the bottom edge.
// The whole body, the screen too, drags the window; the screen glass lights up where the mouse is.
// Geometry is in logical px (the sketch at 1/2) x Theme.K. Thundpack filtering is always on (owner, 26.10.2026).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TheNorns
{
    // the body's colours (sketch tokens); the screen is pure black like an OLED panel
    static class BodyTheme
    {
        public static Color Hull = Color.FromArgb(78, 87, 104);                   // #4E5768 Mordu's Legion steel blue; its saturation and brightness a choice (Palette.cs)
        public static readonly Color KeyTop = Color.FromArgb(44, 46, 50), KeyBottom = Color.FromArgb(25, 26, 29);
        public static readonly Color KeyRim = Color.FromArgb(12, 13, 15);
        public static readonly Color Icon = Color.FromArgb(126, 129, 136), IconHover = Color.FromArgb(190, 193, 200);
        public static readonly Color Silk = Color.FromArgb(222, 224, 228);       // printed markings
        public static readonly Color Name = Color.FromArgb(236, 235, 228);
        // the accent family is a choice (Settings -> Display -> Colours, Palette.cs); these are the shipped values
        public static Color Accent = Color.FromArgb(247, 255, 20);                // #F7FF14 acid yellow
        public static Color Accent2 = Color.FromArgb(61, 43, 255);                // #3D2BFF its complement (the smartbomb bars)
        public static Color Accent2Hi = Color.FromArgb(175, 166, 255), Accent2Lo = Color.FromArgb(28, 18, 150);   // the bars' weak and full ends
        public static readonly Color Faction = Color.FromArgb(140, 128, 255);   // faction spawns: a meaning, it never changes with the accent
        public static Color Ink = Color.FromArgb(242, 243, 245);                  // the screen's white (a soft grey with eye comfort, Palette.cs)
        public static readonly Color BadgeFill = Color.FromArgb(32, 34, 38);
        public static readonly Color Pointer = Color.FromArgb(43, 123, 255);      // the app's arrow pointer in electric blue
        public static readonly Color PointerOutline = Color.FromArgb(150, 0, 18, 48);
        public const float Smoothing = 0.85f;
        // 1.5.2 (owner): every colour a token, one red, one dread tone
        public static readonly Color Alarm = Color.FromArgb(236, 28, 48);         // titans, the close key, errors, the runner losing (the former RodRed)
        public static readonly Color Dread = Color.FromArgb(255, 152, 24);        // pirate dreadnoughts everywhere: the hull's heat, the grid dot, the tray, the minimize key
        public static Color Lamp = Color.FromArgb(225, 255, 0);                   // the power display's dots
        public static readonly Color Info = Color.FromArgb(80, 150, 255);         // the tray's "newer version" dot
        public static Color LampOff = Color.FromArgb(46, 48, 30);                 // a lamp that is off
        public static Color LampCoreOff = Color.FromArgb(70, 72, 20), LampCoreOn = Color.FromArgb(255, 255, 200);   // the LOG lamp's gradient
        public static Color LampEdgeOff = Color.FromArgb(40, 42, 12), LampEdgeOn = Color.FromArgb(225, 240, 0);
        public static readonly Color LampRing = Color.FromArgb(120, 242, 243, 245);   // its rim, so the off lamp is seen (3 : 1 on the screen)
        public static readonly Color Label = Color.FromArgb(200, 203, 210);       // settings text at rest
        public static readonly Color LabelDim = Color.FromArgb(165, 168, 176);    // a choice not made (languages, modes, animations)
        public static Color[] HeatStops = { Color.FromArgb(14, 15, 8), Color.FromArgb(52, 56, 10), Color.FromArgb(128, 134, 14), Color.FromArgb(200, 208, 18), Accent };   // the ISK grid: near black -> the accent
    }

    // Orbitron (screen) and Space Grotesk (body markings), OFL, embedded in the exe (native\res\fonts)
    static class NornsFonts
    {
        static PrivateFontCollection pfc;
        static FontFamily orbitron, grotesk, sc;
        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();

        static void Init()
        {
            if (pfc != null) return;
            pfc = new PrivateFontCollection();
            Load("Orbitron.ttf"); Load("NotoSans.ttf"); Load("NotoSansSC-Regular.ttf"); Load("NotoSansSC-Bold.ttf");
            foreach (var f in pfc.Families)
            {
                if (f.Name.IndexOf("Orbitron", StringComparison.OrdinalIgnoreCase) >= 0) orbitron = f;
                else if (f.Name == "Noto Sans SC") sc = f;
                else if (f.Name.IndexOf("Noto", StringComparison.OrdinalIgnoreCase) >= 0) grotesk = f;
            }
        }

        static void Load(string name)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.font." + name))
                {
                    if (s == null) return;
                    var data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    IntPtr p = Marshal.AllocCoTaskMem(data.Length);   // GDI+ keeps reading it: never freed
                    Marshal.Copy(data, 0, p, data.Length);
                    pfc.AddMemoryFont(p, data.Length);
                }
            }
            catch { }
        }

        static Font Get(FontFamily fam, string fallback, float px, FontStyle style)
        {
            Init();
            var family = fam ?? new FontFamily(fallback);
            if (!family.IsStyleAvailable(style)) style = FontStyle.Regular;
            var key = family.Name + "|" + px.ToString("0.00", CultureInfo.InvariantCulture) + "|" + style;
            Font f;
            if (!cache.TryGetValue(key, out f)) cache[key] = f = new Font(family, px, style, GraphicsUnit.Pixel);
            return f;
        }

        // Init first: the family is read after the fonts are loaded (the very first size asked for used to get Segoe UI)
        public static Font Screen(float px, FontStyle style = FontStyle.Regular) { Init(); return Get(orbitron, "Segoe UI", px, style); }
        public static Font Body(float px, FontStyle style = FontStyle.Regular) { Init(); return Get(grotesk, "Segoe UI", px, style); }
        // Chinese (owner, 31.10.2026): Noto Sans SC, Regular and Bold, cut to GB2312 and the app's own strings; sized by
        // MatchSc so its capitals stand as tall as Orbitron's (title) or Noto Sans' (text)
        public static Font Sc(float px, FontStyle style = FontStyle.Regular) { Init(); return Get(sc, "Microsoft YaHei UI", px, style); }
        public static float MatchSc(FontStyle style, bool title) { Init(); return sc == null ? Match("Microsoft YaHei UI", style, title) : Ratio(sc, sc.Name, style, title); }

        // a Windows font in place of these (Ukrainian, Chinese: they have no Cyrillic or CJK) is sized by this factor, so
        // its capitals stand as tall as Orbitron's (title) or Space Grotesk's (text): the size does not change with the
        // language (owner, 29.10.2026)
        static readonly Dictionary<string, float> match = new Dictionary<string, float>();
        public static float Match(string family, FontStyle style, bool title)
        {
            Init();
            var key = family + "|" + style + "|" + title; float r;
            if (match.TryGetValue(key, out r)) return r;
            try { using (var sys = new FontFamily(family)) return Ratio(sys, family, style, title); }
            catch { return match[key] = 1; }
        }
        static float Ratio(FontFamily sys, string family, FontStyle style, bool title)
        {
            var key = family + "|" + style + "|" + title; float r;
            if (match.TryGetValue(key, out r)) return r;
            var ours = title ? orbitron : grotesk;
            r = 1;
            try { if (ours != null) r = CapHeight(ours, FontStyle.Regular) / CapHeight(sys, sys.IsStyleAvailable(style) ? style : FontStyle.Regular); }
            catch { r = 1; }
            if (float.IsNaN(r) || r < 0.5f || r > 2f) r = 1;
            return match[key] = r;
        }
        static float CapHeight(FontFamily family, FontStyle style)
        {
            using (var p = new GraphicsPath()) { p.AddString("H", family, (int)style, 100, PointF.Empty, StringFormat.GenericTypographic); return p.GetBounds().Height; }
        }
    }

    // the dirt on a display glass, lit by the cursor (the body's screen, the formula cards)
    static class GlassDirt
    {
        // The cursor as a small light just in front of the glass. Clean glass sends its light on and stays black; only what
        // scatters it shows: the scratches and the streaks a badly washed rag left. res\glass_smudge.png (from Poliigon
        // ScratchesLight001, tiled, fixed to the glass): R, G the surface normal, B how much the glass scatters there. Each
        // texel is lit by a diffuse part and a highlight off its normal (Blinn-Phong), over a wide soft falloff
        static byte[] dirtMap; static int dirtSide;
        static Bitmap dirtLight;
        // the light of the last frame and what it was worked out for: a resting mouse costs one copy, not ~68 000 pixels
        static PointF lightM = new PointF(float.NaN, float.NaN); static float lightU; static PointF lightGlass;
        // glass: the glass in g's coordinates (the map is fixed to its corner); m: the mouse; u: one sketch unit in px
        public static void Paint(Graphics g, RectangleF glass, PointF m, float u)
        {
            if (dirtMap == null)
            {
                dirtMap = new byte[0];
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.glass_smudge.png"))
                    using (var src = new Bitmap(s))
                    {
                        dirtSide = src.Width;
                        var bd = src.LockBits(new Rectangle(0, 0, dirtSide, dirtSide), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        dirtMap = new byte[dirtSide * dirtSide * 4];
                        for (int row = 0; row < dirtSide; row++) Marshal.Copy(bd.Scan0 + row * bd.Stride, dirtMap, row * dirtSide * 4, dirtSide * 4);
                        src.UnlockBits(bd);
                    }
                }
                catch { dirtMap = new byte[0]; }
            }
            if (dirtMap.Length == 0) return;
            float rad = 130 * u, height = 48 * u;
            int side = (int)Math.Ceiling(2 * rad);
            if (dirtLight == null || dirtLight.Width != side) { if (dirtLight != null) dirtLight.Dispose(); dirtLight = new Bitmap(side, side, PixelFormat.Format32bppPArgb); lightM = new PointF(float.NaN, float.NaN); }
            int x0 = (int)(m.X - rad), y0 = (int)(m.Y - rad), gx = (int)glass.Left, gy = (int)glass.Top;
            if (m == lightM && u == lightU && glass.Location == lightGlass) { g.DrawImageUnscaled(dirtLight, x0, y0); return; }
            lightM = m; lightU = u; lightGlass = glass.Location;
            var data = dirtLight.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var line = new int[side];
            const float Bump = 3f, Gain = 0.196f;   // 0.28 less 30 % (owner, 31.10.2026)
            for (int j = 0; j < side; j++)
            {
                int py = y0 + j; float dy = m.Y - py;
                int ty = ((py - gy) % dirtSide + dirtSide) % dirtSide;
                for (int i = 0; i < side; i++)
                {
                    int px = x0 + i; float dx = m.X - px;
                    float d2 = (dx * dx + dy * dy) / (rad * rad);
                    if (d2 >= 1) { line[i] = 0; continue; }
                    int k = (ty * dirtSide + ((px - gx) % dirtSide + dirtSide) % dirtSide) * 4;   // BGRA
                    float dirt = dirtMap[k] / 255f;
                    if (dirt < 0.02f) { line[i] = 0; continue; }
                    float nx = (dirtMap[k + 2] / 127.5f - 1) * Bump, ny = (dirtMap[k + 1] / 127.5f - 1) * Bump, nz = 1;
                    float nl = (float)Math.Sqrt(nx * nx + ny * ny + 1); nx /= nl; ny /= nl; nz /= nl;
                    float ll = (float)Math.Sqrt(dx * dx + dy * dy + height * height);
                    float lx = dx / ll, ly = dy / ll, lz = height / ll;
                    float hz = lz + 1, hl = (float)Math.Sqrt(lx * lx + ly * ly + hz * hz);
                    float sp = Math.Max(0, (nx * lx + ny * ly + nz * hz) / hl);
                    sp *= sp; sp *= sp; sp *= sp * sp;   // ^12: a tight highlight on each scratch's flank
                    float diffuse = Math.Max(0, nx * lx + ny * ly + nz * lz);
                    float fall = (1 - d2) * (1 - d2);   // wide and soft, no visible edge
                    float a = dirt * (0.3f * diffuse + 1.4f * sp) * fall * Gain;
                    if (a > 1) a = 1;
                    int ai = (int)(a * 255);
                    // a cool white, premultiplied
                    line[i] = ai << 24 | (ai * 228 / 255) << 16 | (ai * 234 / 255) << 8 | (ai * 242 / 255);
                }
                Marshal.Copy(line, 0, data.Scan0 + j * data.Stride, side);
            }
            dirtLight.UnlockBits(data);
            g.DrawImageUnscaled(dirtLight, x0, y0);
        }
    }

    // loadersz "working" (MIT, (c) 2026 lumberjacque, npm loadersz 0.8.0, src/core/modes/foundational.ts) redrawn in GDI:
    // tilted rings of small dots around a turning sphere, two bright dots orbiting each ring. The owner's settings:
    // speed 2.1, density 1.45 (10 rings of 41 dots), particle radius 1.7, colour = the accent.
    static class PowerAnim
    {
        const double Speed = 2.1, Density = 1.45, Particle = 1.7;

        static double Hash(double e) { double t = Math.Sin(e * 12.9898 + 78.233) * 43758.5453; return t - Math.Floor(t); }

        struct Dot { public float X, Y, Z, R, A; }

        // seconds: wall-clock seconds since the start; size: the canvas square (the sphere radius is 0.41 of it)
        public static void Draw(Graphics g, PointF center, float size, double seconds, Color color, float k)
        {
            double time = 0.6 + seconds * Speed;
            double radius = size * 0.41;
            double yaw = time * 0.18, pitch = 0.43;
            double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pitch), sp = Math.Sin(pitch);
            Func<double, double, double, Dot> project = (x, y, z) =>
            {
                double l = x * cy - z * sy, u = x * sy + z * cy;
                return new Dot { X = (float)(center.X + l * radius), Y = (float)(center.Y - (y * cp - u * sp) * radius), Z = (float)(y * sp + u * cp) };
            };
            int rings = (int)Math.Round(7 * Density), per = (int)Math.Round(28 * Density);
            var dots = new List<Dot>(rings * (per + 2));
            for (int i = 0; i < rings; i++)
            {
                double a = 0.25 + Hash(i * 2.1) * 1.1, c = Hash(i * 1.13) * Math.PI * 2, rr = 0.44 + Hash(i * 4.37) * 0.48;
                double[] d = { Math.Sin(a) * Math.Cos(c), Math.Cos(a), Math.Sin(a) * Math.Sin(c) };
                double[] f = Math.Abs(d[1]) > 0.8 ? new double[] { 1, 0, 0 } : new double[] { 0, 1, 0 };
                double[] p = Norm(new[] { d[1] * f[2] - d[2] * f[1], d[2] * f[0] - d[0] * f[2], d[0] * f[1] - d[1] * f[0] });
                double[] m = { d[1] * p[2] - d[2] * p[1], d[2] * p[0] - d[0] * p[2], d[0] * p[1] - d[1] * p[0] };
                Func<double, Dot> on = th => project((p[0] * Math.Cos(th) + m[0] * Math.Sin(th)) * rr, (p[1] * Math.Cos(th) + m[1] * Math.Sin(th)) * rr, (p[2] * Math.Cos(th) + m[2] * Math.Sin(th)) * rr);
                for (int t = 0; t < per; t++)
                {
                    var o = on((double)t / per * Math.PI * 2);
                    o.R = 0.55f; o.A = 0.12f + (o.Z + 1) / 2 * 0.28f; dots.Add(o);
                }
                double ph = time * (0.65 + Hash(i) * 0.45) * (i % 2 == 1 ? 1 : -1) + i;
                for (int e = 0; e < 2; e++)
                {
                    var o = on(ph + e * Math.PI);
                    o.R = 1.1f + (o.Z + 1) / 2 * 1.4f; o.A = 0.8f; dots.Add(o);
                }
            }
            foreach (var o in dots.OrderBy(x => x.Z))
            {
                float r = o.R * (float)Particle * 0.28f * k;   // the demo's px at size 420 -> the mini screen
                g.FillEllipse(Brush(color, (int)(Math.Max(0, Math.Min(1, o.A)) * 255)), o.X - r, o.Y - r, 2 * r, 2 * r);
            }
        }

        // one brush per colour and exact alpha (0..255), kept: the same pixels as a new brush per dot, ~420 dots a frame
        static readonly Dictionary<long, SolidBrush> brushes = new Dictionary<long, SolidBrush>();
        static SolidBrush Brush(Color c, int alpha)
        {
            long key = ((long)(uint)c.ToArgb() << 8) | (uint)alpha;
            SolidBrush b;
            if (!brushes.TryGetValue(key, out b)) brushes[key] = b = new SolidBrush(Color.FromArgb(alpha, c));
            return b;
        }

        static double[] Norm(double[] v) { double l = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); if (l == 0) l = 1; return new[] { v[0] / l, v[1] / l, v[2] / l }; }
    }

    // The window
    partial class DpsForm : Form
    {
        public readonly bool Standalone;
        readonly Func<Rectangle?> anchor;
        readonly GameLogTail tail;
        readonly DpsStats stats;
        public DpsStats Stats { get { return stats; } }
        readonly Timer timer = new Timer { Interval = Potato ? PotatoInterval : 40 };   // 25 fps: the power display and the glass light move
        // Potato mode (owner, 28.10.2026; config.json "app": { "potato" }, off by default): for rigs running many clients.
        // 5 fps, the power display still, no glow, halo, glass light or shimmer, a plain hull; the numbers jump instead of gliding
        public static bool Potato = AppSetting("potato") is bool && (bool)AppSetting("potato");
        // the power display's animation (PowerAnims.cs; Settings -> Display): config.json "app": { "power_anim" }
        public static string PowerAnimName = PowerAnims.Known(PowerAnims.Upgrade(AppSetting("power_anim") as string)) ? PowerAnims.Upgrade((string)AppSetting("power_anim")) : "working";
        // the spawn alert sound (owner, 28.10.2026; config.json "app": { "spawn_sound" }, off by default): three short
        // pulses (synthesized, res\spawn_alert.wav) when a titan or a dreadnought spawns; no sound for the other spawns.
        // 12.11.2026 (owner): a lever thrown before them (dragged over its detents, a clunk), the faction Lever's own front
        public static bool SpawnSound = AppSetting("spawn_sound") is bool && (bool)AppSetting("spawn_sound");
        int loudHeard;
        public static void PlayAlert()
        {
            PlaySound("spawn_alert");   // at the app's volume (Volume.cs)
        }
        // a new titan / dreadnought: the alert, unless it is an old one read back from the log at start
        void SoundSpawns(DateTime now)
        {
            if (stats.LoudSpawns == loudHeard) return;
            loudHeard = stats.LoudSpawns;
            if (SpawnSound && (now - stats.LastLoudSpawn).TotalSeconds < Tune.SoundRecentS.V) PlayAlert();
        }
        const int PotatoInterval = 200;
        readonly ToolTip tip = new ToolTip { ShowAlways = true, UseAnimation = false, UseFading = false };
        const double TipDelay = 0.7;   // seconds on a key before its tip
        string tipText; Point tipAt; double tipDue;
        readonly Stopwatch clock = Stopwatch.StartNew();
        public double? DemoClock;   // --demo-anim: the clock of a recorded frame
        public bool DemoLive;       // --demo-anim: DemoNow moves, the eased parts ease as they do live
        double Clock { get { return DemoClock ?? clock.Elapsed.TotalSeconds; } }
        Bitmap shell;   // the static body, drawn once per size
        bool shellTuned;   // the shell was drawn with TUNED on the band (Tune.cs)
        float shellP = -1;   // the hull's point of the Extended / Compact switch the shell was drawn at
        bool shellPvp;     // the shell was drawn for PvP mode: no printed dot of the power display
        public DateTime? DemoNow;            // selftest: a fixed "now"
        public double? DemoSeconds;          // selftest: a fixed animation time
        public Point? DemoMouse;             // selftest: where the mouse lights the glass
        public bool? DemoFollowing;          // selftest: the LOG lamp state
        bool hoverName, downName, hoverClose, downClose, hoverMin, downMin, hoverMode, downMode;
        public bool ShowHoverName, ShowHoverClose, ShowHoverMin, ShowHoverMode;   // selftest: draw hover states
        static string PosFile { get { return Path.Combine(AppInfo.DataDir, "dps_pos.txt"); } }
        DateTime lastPoll = DateTime.MinValue, lastPvpPoll = DateTime.MinValue;
        // PvP mode reads the log 4 times a second (owner, 28.11.2026: a point or a neut must show sooner than in 1 s); the
        // rest of the poll (windows, tray, sounds) keeps log.poll_ms
        const int PvpPollMs = 250;
        int clients = -1;              // open EVE client windows at the last poll (-1: not looked yet)
        Fleet fleet;                   // the client preview & switching module (Fleet.cs); null while it is off
        public bool? DemoNoClients;    // selftest: the lamp's "no client" state
        Point? glare;   // the mouse over the screen glass, client px

        static Cursor pointer;
        internal static Cursor Pointer { get { return BluePointer; } }
        // the pulsing arrow over keys: 12 frames of Glass.PulseFrame, picked by the clock
        static Cursor[] pulses;
        static Cursor PulseCursor(double seconds)
        {
            if (pulses == null)
            {
                pulses = new Cursor[12];
                for (int i = 0; i < pulses.Length; i++) try { pulses[i] = Glass.MakePulse((double)i / pulses.Length, BodyTheme.Pointer, BodyTheme.PointerOutline); } catch { pulses[i] = Cursors.Default; }
            }
            return pulses[(int)(seconds / Glass.PulseLoop * pulses.Length) % pulses.Length];
        }
        static readonly Stopwatch pulseClock = Stopwatch.StartNew();
        internal static Cursor PulsePointer { get { return PulseCursor(pulseClock.Elapsed.TotalSeconds); } }   // the Tuning window's keys
        static Cursor BluePointer { get { if (pointer == null) try { pointer = Glass.MakePointer(BodyTheme.Pointer, BodyTheme.PointerOutline); } catch { pointer = Cursors.Default; } return pointer; } }

        class VisualGraphState { public double VisualMax, VisualTotal; public readonly Dictionary<string, float[]> VisualSeries = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase); }
        readonly VisualGraphState stateOut = new VisualGraphState();

        float K { get { return Theme.K; } }
        // the whole body at 125 % of the sketch's half size (owner, 26.10.2026: the interface did not fit)
        // the body's size: 1.25 by default (owner, 26.10.2026), 1 / 1.25 / 1.5 from the settings (config.json "app": { "scale" })
        public static float UiScale = ReadScale();
        float Scale { get { return UiScale; } }
        static float ReadScale()
        {
            object v = AppSetting("scale");
            double d; return v != null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && (d == 1 || d == 1.25 || d == 1.5) ? (float)d : 1.25f;
        }
        // remember where the window was (config.json "app": { "remember_position" }, on by default)
        public static bool RememberPos = !(AppSetting("remember_position") is bool) || (bool)AppSetting("remember_position");
        internal static object AppSetting(string key)
        {
            try
            {
                object a, v;
                if (File.Exists(AppInfo.ConfigPath) && ConfigStore.Load(AppInfo.ConfigPath).TryGetValue("app", out a) && a is Dictionary<string, object> && ((Dictionary<string, object>)a).TryGetValue(key, out v)) return v;
            }
            catch { }
            return null;
        }
        float U(float v) { return v * K * Scale; }

        // ---- layout (logical px from the sketch: 574 x 658 at 2x -> 287 x 329) ----
        const float W = 287, H = 329, Pad = 7, Strip = 35, Gap = 6, Band = 26.5f;
        // Compact mode (owner, 28.10.2026; config.json "app": { "compact" }): no power display and no printed band, the
        // damage display narrower without the faction's name, the Close key as tall as it, the top strip hugging them; the
        // bottom edge as thick as the sides; the ISK grid one row (each dot a column's average)
        public static bool Compact = AppSetting("compact") is bool && (bool)AppSetting("compact");
        // hull B (owner, 30.11.2026; Figma section 11, frame 32:11418): the title band 8 px lower in Figma (6.4 here), square
        // keys, the text logo THE NORNS in place of ノルン, the mini display with the NPC resists only; one centre line
        // (y 15.1) for the logo, the lamp, the mini display and the keys
        const float CompactStrip = 15.6f, CompactH = 226.1f, MidB = 15.1f;
        // PvP mode: always the compact hull (owner, 28.11.2026), its height follows the HUD's content (PvpHud.cs)
        bool CompactHull { get { return Compact || Pvp; } }
        // the hull between Extended (0) and Compact (1): Compact flips at once (the screen's content takes the new layout,
        // clipped by the moving glass), the hull's geometry follows in ModeS (owner, 30.11.2026: an animated switch)
        float modeP = Compact ? 1 : 0, modeFrom, modeTo = Compact ? 1 : 0; double modeT0;
        internal static float? DemoModeP;   // self-tests: a fixed point of the switch (the frame strip)
        const double ModeS = 0.26;
        float HullP { get { return Pvp ? 1 : modeP; } }
        bool Morphing { get { return HullP > 0 && HullP < 1; } }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        static RectangleF Lerp(RectangleF a, RectangleF b, float t) { return new RectangleF(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Width, b.Width, t), Lerp(a.Height, b.Height, t)); }
        static float Smooth(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        static double EaseInOut(double x) { return x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2; }
        internal void SnapMode() { modeP = modeTo = Compact ? 1 : 0; }
        void StepMode()
        {
            float target = Compact ? 1 : 0;
            if (DemoModeP.HasValue) { modeP = DemoModeP.Value; return; }
            if (modeP == target) { modeTo = target; return; }
            if (Pvp || !AnimateUi) { modeP = modeTo = target; return; }
            double now = Clock;
            if (modeTo != target) { modeFrom = modeP; modeTo = target; modeT0 = now; }   // a new switch, or one turned back half way
            double span = ModeS * Math.Abs(modeTo - modeFrom), x = span <= 0 ? 1 : Math.Min(1, (now - modeT0) / span);
            modeP = x >= 1 ? target : (float)(modeFrom + (modeTo - modeFrom) * EaseInOut(x));
        }
        // Windows "Show animations" (SPI_GETCLIENTAREAANIMATION) off, Potato mode, the self-tests: no animation
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint ini);
        static bool animOk = true; static int animAsked = int.MinValue;
        internal static bool AnimateUi
        {
            get
            {
                if (Potato || SelfTesting) return false;
                if (Environment.TickCount - animAsked > 2000 || animAsked == int.MinValue)
                {
                    animAsked = Environment.TickCount;
                    try { bool on = true; if (SystemParametersInfo(0x1042, 0, ref on, 0)) animOk = on; } catch { animOk = true; }
                }
                return animOk;
            }
        }
        // the keys' micro-animation: hover in ~100 ms, press in 80 ms, release in 120 ms (owner, 30.11.2026)
        readonly float[] keyHv = new float[3], keyDn = new float[3]; double keyClock = -1;
        static float StepTo(float cur, bool on, float up, float down, bool snap) { return snap ? (on ? 1 : 0) : on ? Math.Min(1, cur + up) : Math.Max(0, cur - down); }
        void StepKeys()
        {
            double t = Clock; float dt = keyClock < 0 ? 1 : (float)Math.Max(0, t - keyClock); keyClock = t;
            bool snap = !AnimateUi || DemoNow != null, mo = ModeUsable;
            keyHv[0] = StepTo(keyHv[0], hoverClose || ShowHoverClose, dt / 0.1f, dt / 0.12f, snap);
            keyHv[1] = StepTo(keyHv[1], hoverMin || ShowHoverMin, dt / 0.1f, dt / 0.12f, snap);
            keyHv[2] = StepTo(keyHv[2], mo && (hoverMode || ShowHoverMode), dt / 0.1f, dt / 0.12f, snap);
            keyDn[0] = StepTo(keyDn[0], downClose, dt / 0.08f, dt / 0.12f, snap);
            keyDn[1] = StepTo(keyDn[1], downMin, dt / 0.08f, dt / 0.12f, snap);
            keyDn[2] = StepTo(keyDn[2], mo && downMode, dt / 0.08f, dt / 0.12f, snap);
        }
        bool KeysMoving { get { for (int i = 0; i < 3; i++) if ((keyHv[i] > 0 && keyHv[i] < 1) || (keyDn[i] > 0 && keyDn[i] < 1)) return true; return false; } }
        // 60 fps while something moves, the usual pace after
        void PaceTimer() { int want = Visible && (Morphing || KeysMoving) ? 15 : Potato ? PotatoInterval : 40; if (timer.Interval != want) timer.Interval = want; }
        // the mode key works only where Compact changes the view (owner, 29.11.2026): not over the settings (they keep the
        // full height), not on the PvP screens with no mini view (the log pick, a past fight's recap, the ship database
        // loading). Off: a dim key, no hover, no click; the tray item greyed
        internal bool ModeUsable { get { return !settingsOpen && !(Pvp && (!PvpDb.Loaded || pvpView != null || PvpLogPilot() == null)); } }
        float StripH { get { return Lerp(Strip, CompactStrip, HullP); } }
        float BandH { get { return Lerp(Band, Pad, HullP); } }
        int DesiredWidth { get { return (int)Math.Round(U(W)); } }
        // compact: the settings need the full height, so the window grows while they are open
        int DesiredHeight
        {
            get
            {
                if (settingsOpen) return (int)Math.Round(U(H));
                // PvP: the HUD's height, never more than the screen's working area
            if (Pvp && pvpContentH > 0) return Math.Min(Screen.FromControl(this).WorkingArea.Height, PvpBodyH(pvpContentH));
                return (int)Math.Round(U(Lerp(H, CompactH, HullP)));
            }
        }

        RectangleF StripRect { get { return new RectangleF(U(Pad), U(Pad), U(W - 2 * Pad), U(StripH)); } }
        // right-aligned, right to left: Close (as tall as the power display, owner 27.10.2026), power display, printed dot
        // the key centred on the power display's glass and lip, 2 px lower than it (owner 27.10.2026)
        // hull B: a square key on the centre line (owner, 30.11.2026); the switch morphs the tall key into it
        RectangleF CloseRect
        {
            get
            {
                float x = StripRect.Right - U(14.2f);
                var tall = new RectangleF(x, U(Pad + (Strip - 28) / 2 - 1), U(14.2f), U(28 + 3.5f));
                var square = new RectangleF(x, U(MidB - 7.1f), U(14.2f), U(14.2f));
                return Lerp(tall, square, HullP);
            }
        }
        // the minimize and mode (compact / full) keys, as large as Close, in a row left of it: minimize > mode > close
        // (owner, 04.11.2026); only on the standalone body, like Close
        RectangleF ModeRect { get { if (!Standalone) return RectangleF.Empty; var c = CloseRect; c.Offset(-(c.Width + U(3)), 0); return c; } }
        RectangleF MinRect { get { if (!Standalone) return RectangleF.Empty; var m = ModeRect; m.Offset(-(m.Width + U(3)), 0); return m; } }
        // the keys at the right end of the strip
        float KeysW { get { return !Standalone ? U(14.2f) : U(14.2f) * 3 + U(3) * 2; } }
        RectangleF PowerRect { get { var s = StripRect; return new RectangleF(s.Right - KeysW - U(5) - U(53), s.Top + (s.Height - U(28)) / 2, U(53), U(28)); } }
        PointF DotCenter { get { var p = PowerRect; return new PointF(p.Left - U(5) - U(4.75f), p.Top + p.Height / 2); } }
        // ノルン is the key to the settings (owner 27.10.2026: they replace the LOG / RST keys)
        RectangleF NameRect { get { var s = StripRect; return RectangleF.FromLTRB(nameLeft - U(3), s.Top + U(3), nameRight + U(3), s.Bottom - U(3)); } }
        RectangleF CavityRect { get { return RectangleF.FromLTRB(U(Pad), U(Pad + StripH + Gap), Width - U(Pad), Height - U(BandH)); } }
        RectangleF BezelRect { get { var c = CavityRect; c.Inflate(-U(1.5f), -U(1.5f)); return c; } }
        RectangleF GlassRect { get { var c = CavityRect; c.Inflate(-U(4), -U(4)); return c; } }
        RectangleF BandRect { get { return RectangleF.FromLTRB(U(Pad + 7), Height - U(BandH), Width - U(Pad + 7), Height); } }

        // radii at 60 % with smoothing 0.6: the sketch's CSS superellipse corners read tighter than Figma smoothing at the same radius
        GraphicsPath Round(RectangleF r, float logicalRadius) { return Theme.Round(r, U(logicalRadius * 0.6f), 0.6f); }

        public DpsForm(IEnumerable<string> pilots, Func<Rectangle?> anchor, bool standalone = false)
        {
            Standalone = standalone;
            this.anchor = anchor;
            var ps = (pilots ?? Enumerable.Empty<string>()).ToList();
            tail = new GameLogTail(ps, standalone); stats = new DpsStats(ps) { Thundpack = true };
            // no taskbar button: the body lives in the tray icon (Tray.cs; owner, 04.11.2026)
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            MaximizeBox = false;   // the hull drags the window; a double click on it must not maximize it
            TopMost = true; Text = AppInfo.Name + " — DPS"; AutoScaleMode = AutoScaleMode.None;
            if (standalone) Icon = AppInfo.Icon;
            StartTray();   // the icon in the notification area (Tray.cs)
            Size = new Size(DesiredWidth, DesiredHeight);
            StartSessionStats();
            if (Fleet.TracePath != null || (!SelfTesting && FleetOn)) StartFleet();   // the client module (Fleet.cs, EveO.cs)
            timer.Tick += (s, e) =>
            {
                var now = DateTime.UtcNow;
                if ((now - lastPoll).TotalMilliseconds >= Tune.LogPollMs.V)
                {
                    lastPoll = lastPvpPoll = now;
                    Tune.Poll();   // tuning.json changed outside the Tuning window (only with tuning on)
                    if (replay != null) ReplayStep(now); else PollLogs(now);
                    SoundSpawns(now);
                    SoundFactionSpawns(now);
                    try
                    {
                        if (fleet != null) { fleet.Poll(); clients = fleet.Clients.CharacterCount; }   // one look at the windows serves both
                        else { var ws = Eve.FindWindows("EVE - "); clients = ws.Count; openNames = ws.Select(w => w.Character).ToList(); }
                    }
                    catch { }
                    Follow();
                    UpdateTray();   // the tray icon's state and tip (Tray.cs)
                }
                else if (Pvp && replay == null && (now - lastPvpPoll).TotalMilliseconds >= PvpPollMs) { lastPvpPoll = now; PollLogs(now); }
                if (!Visible) { PaceTimer(); return; }   // hidden in the tray: nothing to draw
                // the glass light follows the mouse (polled, so it also follows while dragging)
                var mp = PointToClient(Cursor.Position);
                glare = GlassRect.Contains(mp) ? (Point?)mp : null;
                if (tipText != null && Clock >= tipDue) { tip.Show(tipText, this, tipAt.X, tipAt.Y, Math.Min(15000, Math.Max(3000, tipText.Length * 60))); tipText = null; }
                // the ring pulses on while the mouse rests on a key (WM_SETCURSOR comes only when it moves)
                if (OnPulse(mp) && ClientRectangle.Contains(mp) && WindowFromPoint(Cursor.Position) == Handle) SetCursor(PulseCursor(pulseClock.Elapsed.TotalSeconds).Handle);
                Render();
            };
        }

        public void AddDemo(IEnumerable<DmgEvent> es) { stats.Add(es, DemoNow ?? DateTime.UtcNow); }

        // --preview-rewarps: replays in real time a series of fleet warps from the owner's log (28.10.2026, 16:52-16:58):
        // a short site, then four re-warps of 50, 27, 30 and 28 s, then a site again. The real logs are not read meanwhile
        // (seconds from the start: warps, and spans with hits on NPCs)
        static readonly double[] ReplayWarps = { 2, 24, 74, 101, 131, 159 };
        static readonly double[][] ReplaySites = { new double[] { 5, 22 }, new double[] { 163, 200 } };
        DateTime? replay;
        public void StartReplay() { replay = DateTime.UtcNow; }
        // the logs' new lines: the DPS stats and, in PvP mode, the picked log's fight (PvpHud.cs)
        void PollLogs(DateTime now) { var es = tail.Poll(stats); stats.Add(es, now); FeedPvp(es, tail.PvpOut); }

        void ReplayStep(DateTime now)
        {
            double t = (now - replay.Value).TotalSeconds, last = t - 1;
            foreach (var w in ReplayWarps) if (w > last && w <= t) stats.Tracker.OnWarp("Pilot-1", replay.Value.AddSeconds(w));
            var es = new List<DmgEvent>();
            foreach (var s in ReplaySites)
                if (t >= s[0] && t <= s[1])
                    for (int p = 1; p <= 5; p++)
                        es.Add(new DmgEvent { T = now.AddMilliseconds(-p * 90), Pilot = "Pilot-" + p, Out = true, Amount = 600 + 300 * Math.Sin(t + p), Other = "Core Lord Admiral", Quality = "Hits", Weapon = "Large Vorton Projector II" });
            foreach (var p in new[] { "Pilot-1", "Pilot-2", "Pilot-3", "Pilot-4", "Pilot-5" }) stats.EnsurePilot(p);
            stats.Add(es, now);
        }

        protected override bool ShowWithoutActivation { get { return !Standalone; } }
        const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8, WS_EX_APPWINDOW = 0x40000;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOPMOST;
                if (!Standalone) cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                else cp.ExStyle |= WS_EX_APPWINDOW;
                return cp;
            }
        }

        // where the pulsing pointer shows: the keys, and in the settings only the spots that do something
        bool OnPulse(Point p) { return NameRect.Contains(p) || (Standalone && (CloseRect.Contains(p) || MinRect.Contains(p) || ModeRect.Contains(p))) || updateMark.Contains(p) || (!settingsOpen && (vortonFx.Contains(p) || sbFx.Contains(p) || spawnChip.Contains(p))) || (settingsOpen && spots.Any(sp => sp.Item2.Contains(p))); }
        bool OnKey(Point p) { return NameRect.Contains(p) || (settingsOpen && GlassRect.Contains(p)) || (Standalone && (CloseRect.Contains(p) || MinRect.Contains(p) || ModeRect.Contains(p))) || vortonFx.Contains(p) || sbFx.Contains(p) || spawnChip.Contains(p) || updateMark.Contains(p)
            || (Pvp && !settingsOpen && SpotAt(p) != null); }   // PvP mode: the log pick, the recap's Close (else the hull drags the window)

        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        const int WM_NCHITTEST = 0x84, WM_SETCURSOR = 0x20, HTCLIENT = 1, HTTRANSPARENT = -1, HTCAPTION = 2, WM_EXITSIZEMOVE = 0x0232;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xA3 /* WM_NCLBUTTONDBLCLK */) { m.Result = IntPtr.Zero; return; }   // a double click on the hull does nothing (owner, 24.11.2026: it maximized the window)
            if (m.Msg == WM_NCHITTEST)
            {
                var sp = new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF));
                var p = PointToClient(sp);
                if (OnKey(p)) { m.Result = (IntPtr)HTCLIENT; return; }
                bool onBody;
                using (var body = Round(new RectangleF(0, 0, Width, Height), 24)) onBody = body.IsVisible(p);
                // the whole body, the screen too, is the handle to drag the window, so the app's own pointer shows over all of it
                // (owner, 27.10.2026: before, the screen let clicks through to the game and showed the game's cursor)
                m.Result = (IntPtr)(onBody ? (Standalone ? HTCAPTION : HTCLIENT) : HTTRANSPARENT);
                return;
            }
            if (m.Msg == WM_SETCURSOR)
            {
                int hit = (short)(m.LParam.ToInt64() & 0xFFFF);
                if (hit == HTCAPTION || hit == HTCLIENT) { SetCursor((OnPulse(PointToClient(Cursor.Position)) ? PulseCursor(pulseClock.Elapsed.TotalSeconds) : BluePointer).Handle); m.Result = (IntPtr)1; return; }
            }
            if (m.Msg == WM_EXITSIZEMOVE && Standalone) SavePos();
            base.WndProc(ref m);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (MoveRowDrag(e.Y) || MoveBarDrag(e.Y) || MoveHullDrag(e.X)) return;
            bool hn = NameRect.Contains(e.Location), hc = Standalone && CloseRect.Contains(e.Location), hm = Standalone && MinRect.Contains(e.Location), hmo = Standalone && ModeRect.Contains(e.Location);
            bool hv = !settingsOpen && vortonFx.Contains(e.Location), hs = !settingsOpen && sbFx.Contains(e.Location);
            bool hsp = !settingsOpen && spawnChip.Contains(e.Location);
            if (hsp != hoverSpawns) { hoverSpawns = hsp; Render(); }
            bool hup = updateMark.Contains(e.Location);
            if (hup != hoverUpdate) { hoverUpdate = hup; Render(); }
            var spot = settingsOpen || Pvp ? SpotAt(e.Location) : null;   // PvP mode: the log's pick on the screen (PvpHud.cs)
            mouseAt = e.Location;
            if (hn == hoverName && hc == hoverClose && hm == hoverMin && hmo == hoverMode && (hv || hs) == hoverFx && spot == hotSpot) return;
            hoverName = hn; hoverClose = hc; hoverMin = hm; hoverMode = hmo; hoverFx = hv || hs; hotSpot = spot;
            // the tip after a short rest on the key, not at once (owner, 27.10.2026)
            tip.Hide(this);
            var warn = WarnTip(spot) ?? TunedTip(spot) ?? (Pvp && !settingsOpen ? PvpTip(spot) : null);   // Settings -> Carousel: the EVE client's action on a hotkey (EveO.cs); PvP: the recap's tips (PvpHud.cs)
            // the settings' header keys: their page's name under the key (owner, 31.10.2026)
            string head = spot == "page:stats" ? L.T("Statistics") : spot == "page:about" ? L.T("About") : spot == "tuning" ? "Tuning" /* English only, as the tray's */ : spot == "stats:calendar" ? L.T("Calendar") : spot == "stats:readlogs" ? L.T("Read logs")
                : spot == "stats:titans" ? L.T("Titans") : spot == "stats:dreads" ? L.T("Pirate dreadnoughts") : spot == "stats:stars" ? L.T("Faction NPCs and commanders") : null;
            var headKey = head != null ? spots.First(s => s.Item1 == spot).Item2 : RectangleF.Empty;
            tipText = hn ? L.T("Settings") : hc ? L.T("Close") : hm ? L.T("Hide") : hmo ? (ModeUsable ? L.T(Compact ? "Full mode" : "Compact mode") : L.T("No compact view on this screen")) : head ?? warn;
            tipAt = hn ? new Point((int)NameRect.Left, (int)(NameRect.Bottom + U(4))) : hc ? new Point((int)CloseRect.Left, (int)(CloseRect.Bottom + U(4))) : hm ? new Point((int)MinRect.Left, (int)(MinRect.Bottom + U(4))) : hmo ? new Point((int)ModeRect.Left, (int)(ModeRect.Bottom + U(4)))
                : head != null ? new Point((int)headKey.Left, (int)(headKey.Bottom + U(4))) : warn != null ? new Point(e.X - (int)U(60), e.Y + (int)U(12)) : Point.Empty;
            tipDue = Clock + TipDelay;
            Render();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverName || downName || hoverClose || downClose || hoverMin || downMin || hoverMode || downMode || hoverFx || hotSpot != null || downSpot != null)
            {
                hoverName = downName = hoverClose = downClose = hoverMin = downMin = hoverMode = downMode = hoverFx = false; hotSpot = downSpot = null;
                tip.Hide(this); tipText = null;
                Render();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            tipText = null; tip.Hide(this);   // a click: no tip
            if (e.Button != MouseButtons.Left) return;
            if (updateMark.Contains(e.Location)) downUpdate = true;
            else if (NameRect.Contains(e.Location)) downName = true;
            else if (Standalone && CloseRect.Contains(e.Location)) downClose = true;
            else if (Standalone && MinRect.Contains(e.Location)) downMin = true;
            else if (Standalone && ModeRect.Contains(e.Location)) downMode = true;
            else if (settingsOpen && BeginBarDrag(e.Location)) { }   // a page's scroll bar is pulled (Settings.cs)
            else if (settingsOpen)
            {
                downSpot = SpotAt(e.Location);
                if (focusField != null && downSpot != "field:" + focusField) CommitField();   // a click elsewhere keeps the number
                if (BeginRowDrag(downSpot, e.Y)) downSpot = null;   // Settings -> Carousel: a client's row is dragged (EveO.cs)
                else if (BeginHullDrag(downSpot, e.Location, e.Clicks)) downSpot = null;   // Settings -> Display: the hull's saturation (Palette.cs)
            }
            else if (Pvp && SpotAt(e.Location) != null) downSpot = SpotAt(e.Location);   // PvP mode: the log's pick (PvpHud.cs)
            else if (vortonFx.Contains(e.Location)) downFx = 1;
            else if (sbFx.Contains(e.Location)) downFx = 2;
            else if (spawnChip.Contains(e.Location)) downSpawns = true;
            Render();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (EndRowDrag() | EndBarDrag() | EndHullDrag()) { Render(); return; }
            bool left = e.Button == MouseButtons.Left;
            if (downName) { downName = false; if (left && NameRect.Contains(e.Location)) ToggleSettings(); Render(); }
            if (downUpdate) { downUpdate = false; if (left && updateMark.Contains(e.Location)) { if (!settingsOpen) ToggleSettings(); page = "about"; } Render(); }
            if (downSpawns) { downSpawns = false; if (left && spawnChip.Contains(e.Location)) { ToggleSettings(); page = "stats"; sessions = null; } Render(); }
            if (downSpot != null)
            {
                var id = downSpot; downSpot = null;
                if (left && SpotAt(e.Location) == id) Activate(id);
                Render();
            }
            if (downFx != 0)
            {
                int which = downFx; downFx = 0;
                if (left && (which == 1 ? vortonFx : sbFx).Contains(e.Location)) FormulaWindow.Open(this, which == 1 ? FormulaWindow.Vorton : Competition ? RodFormula : FormulaWindow.Smartbombs);
            }
            if (downClose) { downClose = false; Render(); if (left && Standalone && CloseRect.Contains(e.Location)) { if (CloseToTray && tray != null) HideToTray(); else { SavePos(); Close(); } } }
            // to the tray icon (Tray.cs)
            if (downMin) { downMin = false; hoverMin = false; Render(); if (left && Standalone && MinRect.Contains(e.Location)) HideToTray(); }
            // the mode key: compact <> full, as the switch in Settings -> Display (saved)
            if (downMode) { downMode = false; if (left && Standalone && ModeRect.Contains(e.Location) && ModeUsable) { Activate("compact"); hoverMode = false; } Render(); }
        }

        // self-tests render fixed states: the PC's saved window position is neither read nor written
        public static bool SelfTesting;

        void SavePos()
        {
            if (SelfTesting || !Standalone || !RememberPos) return;
            try { Directory.CreateDirectory(AppInfo.DataDir); File.WriteAllText(PosFile, Location.X + "," + Location.Y); }
            catch { }
        }

        void LoadPos()
        {
            if (SelfTesting || !Standalone) return;
            if (RememberPos)
            try
            {
                if (File.Exists(PosFile))
                {
                    var s = File.ReadAllText(PosFile).Trim().Split(',');
                    int x, y;
                    if (s.Length == 2 && int.TryParse(s[0], out x) && int.TryParse(s[1], out y))
                    {
                        var rect = new Rectangle(x, y, Width, Height);
                        if (Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(rect))) { Location = new Point(x, y); return; }
                    }
                }
            }
            catch { }
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - (int)U(20), wa.Top + (int)U(60));
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { SavePos(); base.OnFormClosing(e); }

        void OpenGameLogs()
        {
            try
            {
                var dir = GameLogTail.Dir;
                if (!Directory.Exists(dir))
                {
                    var p = Path.GetDirectoryName(dir);
                    dir = Directory.Exists(p) ? p : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                }
                Process.Start("explorer.exe", dir);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, AppInfo.Name); }
        }

        public void ShowDps()
        {
            Follow();
            if (Standalone && Location == Point.Empty) LoadPos();
            if (!Visible) Show();
            Render();
            timer.Start();
            if (UpdateAtStart && !SelfTesting && Standalone && updateState == 0) CheckForUpdates(true);
        }

        void Follow()
        {
            var a = anchor != null ? anchor() : null;
            if (Size.Width != DesiredWidth || Size.Height != DesiredHeight) Size = new Size(DesiredWidth, DesiredHeight);
            if (a != null) { var p = new Point(a.Value.Right + (int)U(8), a.Value.Top); if (Location != p) Location = p; }
        }

        void Render()
        {
            if (!IsHandleCreated) return;
            // one frame buffer kept while the size holds (a new 1.3 MB bitmap 25 times a second before); every frame
            // starts with a full copy of the shell, so nothing of the frame before stays
            StepMode();
            if (!Pvp && (Width != DesiredWidth || Height != DesiredHeight)) Size = new Size(DesiredWidth, DesiredHeight);   // the switch: the top edge stays
            PaceTimer();
            if (frame == null || frame.Size != Size) { if (frame != null) frame.Dispose(); frame = new Bitmap(Width, Height, PixelFormat.Format32bppArgb); }
            var bmp = DrawTo(frame);
            // PvP mode: the HUD's content sets the height; a new height is drawn again at once
            if (Pvp && !settingsOpen && Size.Height != DesiredHeight) { Size = new Size(DesiredWidth, DesiredHeight); if (frame.Size != Size) { frame.Dispose(); frame = new Bitmap(Width, Height, PixelFormat.Format32bppArgb); } bmp = DrawTo(frame); }
            {
                AppChrome.PresentLayered(this, bmp);
                if (fleet != null)
                {
                    var area = PreviewArea;
                    var active = fleet.Clients.ActiveClient;
                    fleet.Preview.Sync(this, area, Compact || Pvp || Morphing || !FleetPreview ? IntPtr.Zero : fleet.Clients.Active, () => PowerLid(bmp, area, active == null ? null : active.Character));
                    SyncDock();   // the client squares right of the body (Dock.cs)
                }
                SyncPods();   // PvP mode: the EWAR pods beside the body (PvpPods.cs)
            }
        }

        static string Num(double v) { return Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "); }

        public static string FormatIsk(double isk)
        {
            if (isk <= 0) return "0.0 m. isk";
            if (isk >= 1000000000.0) return (isk / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " b. isk";
            if (isk >= 1000000.0) return (isk / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " m. isk";
            if (isk >= 1000.0) return (isk / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " k. isk";
            return Math.Round(isk).ToString(CultureInfo.InvariantCulture) + " isk";
        }

        // ================= drawing =================

        Bitmap frame;
        // a new bitmap of the frame (self-tests, recordings); the window itself draws into its kept one
        public Bitmap Draw() { return DrawTo(new Bitmap(Width, Height, PixelFormat.Format32bppArgb)); }
        Bitmap DrawTo(Bitmap bmp)
        {
            bool tunedNow = Tune.Enabled && Tune.AnyChanged;   // the band's TUNED mark is part of the shell
            if (shell == null || shell.Size != Size || tunedNow != shellTuned || Pvp != shellPvp || HullP != shellP) { if (shell != null) shell.Dispose(); shell = DrawShell(); shellTuned = tunedNow; shellPvp = Pvp; shellP = HullP; }
            StepKeys();
            var now = DemoNow ?? DateTime.UtcNow;
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(shell, 0, 0); g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                bool following = DemoFollowing ?? tail.Following;
                double secs = DemoSeconds ?? Clock;
                PaintLogo(g, null);
                PaintLamp(g, following, DemoNoClients ?? clients == 0, secs);
                // PvP mode: the hull's top is the logo, the lamp and the keys only (owner, 28.11.2026)
                if (!Pvp) PaintDamage(g);
                PaintNameKey(g);
                PaintHeat(g, now);
                if (!Pvp && HullP < 1) Faded(g, 1 - Smooth(HullP / 0.5f), gg => PaintPower(gg, following, DemoSeconds ?? AnimTime(now), DemoNoClients ?? clients == 0, secs));
                PaintClose(g, hoverClose || ShowHoverClose, downClose);
                PaintMinimize(g, hoverMin || ShowHoverMin, downMin);
                PaintModeKey(g, hoverMode || ShowHoverMode, downMode);
                PaintVersionPlate(g);
                PaintScreen(g, now);
            }
            return bmp;
        }

        // the parts that never change: body, strip markings, key plate, cavity and bezel, bottom markings
        Bitmap DrawShell()
        {
            var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                var all = new RectangleF(0, 0, Width, Height);
                using (var body = Round(all, 24))
                {
                    using (var b = new SolidBrush(BodyTheme.Hull)) g.FillPath(b, body);
                    // satin light from the top left, darker towards the bottom (not in Potato mode: a plain hull)
                    if (!Potato)
                    using (var lg = new LinearGradientBrush(all, Color.White, Color.Black, 80f))
                    {
                        lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(36, 255, 255, 255), Color.FromArgb(5, 255, 255, 255), Color.FromArgb(66, 0, 0, 0) }, Positions = new[] { 0f, 0.45f, 1f } };
                        g.FillPath(lg, body);
                    }
                    var edge = all; edge.Inflate(-0.5f, -0.5f);
                    using (var ep = Round(edge, 24))
                    using (var lg = new LinearGradientBrush(all, Color.FromArgb(70, 255, 255, 255), Color.FromArgb(115, 0, 0, 0), 90f))
                    using (var pen = new Pen(lg, 1f))
                        g.DrawPath(pen, ep);
                }

                // the logo (ノルン or THE NORNS) and the LOG lamp are drawn per frame (PaintLogo): the switch moves them

                // the printed dot left of the power display
                var dc = DotCenter;
                if (!Pvp && HullP < 1)
                using (var b = new SolidBrush(Color.FromArgb((int)(178 * (1 - HullP)), BodyTheme.Silk))) g.FillEllipse(b, dc.X - U(1.75f), dc.Y - U(1.75f), U(3.5f), U(3.5f));

                // the screen sits in a recess: the hull's wall is in shadow at the top and catches light at the bottom lip
                var cav = CavityRect;
                using (var cp = Round(cav, 17))
                {
                    using (var b = new SolidBrush(Potato ? Mix(BodyTheme.Hull, Color.Black, 0.3) : BodyTheme.Hull)) g.FillPath(b, cp);
                    if (!Potato)
                    using (var lg = new LinearGradientBrush(cav, Color.Black, Color.White, 90f))
                    {
                        lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(140, 0, 0, 0), Color.FromArgb(64, 0, 0, 0), Color.FromArgb(26, 255, 255, 255) }, Positions = new[] { 0f, 0.55f, 1f } };
                        g.FillPath(lg, cp);
                    }
                    using (var lg = new LinearGradientBrush(cav, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(56, 255, 255, 255), 90f))
                    using (var pen = new Pen(lg, 1f)) g.DrawPath(pen, cp);
                }
                var bz = BezelRect;
                using (var bp = Round(bz, 15.5f))
                using (var lg = new LinearGradientBrush(bz, Color.FromArgb(26, 27, 29), Color.FromArgb(11, 12, 13), 90f))
                {
                    var sh = bz; sh.Offset(0, U(1.5f));
                    using (var sp = Round(sh, 15.5f)) using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, sp);
                    g.FillPath(lg, bp);
                    using (var pen = new Pen(Color.FromArgb(26, 255, 255, 255), 1f)) g.DrawPath(pen, bp);
                }
                using (var gp = Round(GlassRect, 13)) using (var b = new SolidBrush(Color.Black)) g.FillPath(b, gp);

                updateMark = RectangleF.Empty;
                if (HullP < 1) Faded(g, 1 - HullP, PaintBand);
            }
            return bmp;
        }

        // a heavier cut of the embedded variable font (GDI+ only reaches its default instance): the outline, stroked
        internal static void Weighted(Graphics g, string text, Font f, Color c, float x, float y, float extra)
        {
            using (var path = new GraphicsPath())
            {
                path.AddString(text, f.FontFamily, (int)FontStyle.Regular, f.Size, new PointF(x, y), StringFormat.GenericTypographic);
                using (var b = new SolidBrush(c)) g.FillPath(b, path);
                using (var pen = new Pen(c, extra) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
        }

        // letter-spaced text (GDI+ has no tracking): one glyph at a time
        internal static float Spaced(Graphics g, string text, Font f, Brush b, float x, float y, float spacing)
        {
            var sf = StringFormat.GenericTypographic;
            foreach (var ch in text)
            {
                var s = ch.ToString();
                g.DrawString(s, f, b, x, y, sf);
                x += (ch == ' ' ? g.MeasureString("n", f, 1000, sf).Width * 0.6f : g.MeasureString(s, f, 1000, sf).Width) + spacing;
            }
            return x - spacing;
        }

        internal static float SpacedWidth(Graphics g, string text, Font f, float spacing)
        {
            var sf = StringFormat.GenericTypographic; float w = 0;
            foreach (var ch in text) w += (ch == ' ' ? g.MeasureString("n", f, 1000, sf).Width * 0.6f : g.MeasureString(ch.ToString(), f, 1000, sf).Width) + spacing;
            return Math.Max(0, w - spacing);
        }

        // printed markings on the bottom edge: left NRN-01 / PASSIVE · READ ONLY · NO INPUT, right three ticks and the
        // version plate (a yellow box). The warning triangle and "MOD 1.0" went in 1.5.2 (owner: a warning with nothing
        // behind it, a second number next to the version)
        void PaintBand(Graphics g)
        {
            Func<float, float> V = v => U(v * 1.1f);   // the markings 10 % larger than the sketch
            var r = BandRect;
            var f = NornsFonts.Body(V(5));
            float sp = V(0.72f), cy = r.Top + r.Height / 2, ty = cy - f.GetHeight(g) / 2;
            using (var silk = new SolidBrush(Color.FromArgb(215, BodyTheme.Silk)))
            using (var name = new SolidBrush(BodyTheme.Name))
            {
                float x = r.Left;
                foreach (var ch in "NRN-01")
                {
                    Weighted(g, ch.ToString(), f, BodyTheme.Name, x, ty, V(0.3f));
                    x += g.MeasureString(ch.ToString(), f, 1000, StringFormat.GenericTypographic).Width + sp;
                }
                x += V(6) - sp;
                using (var b = new SolidBrush(Color.FromArgb(191, 236, 235, 228))) g.FillRectangle(b, x, cy - V(2), V(2.5f), V(4));
                x += V(2.5f) + V(6);
                if (TestLabel == null) Spaced(g, "PASSIVE · READ ONLY · NO INPUT", f, silk, x, ty, sp);

                float rx = r.Right;
                float kw = SpacedWidth(g, PlateText, f, sp) + V(6);
                var box = new RectangleF(rx - kw, cy - V(4.5f), kw, V(9));
                updateMark = box;   // the version plate, drawn per frame (it can blink)
                rx = box.Left - V(6);
                for (int i = 2; i >= 0; i--) g.FillRectangle(silk, rx - V(0.75f) - i * V(1.75f), cy - V(2.25f), V(0.75f), V(4.5f));
                // a test build (build.ps1 -Test): TEST BUILD and its short description in place of the promise, in the dread
                // tone, cut with "…" before the ticks (owner, 06.11.2026)
                bool tuned = Tune.Enabled && Tune.AnyChanged;   // a value differs from its default (Tune.cs): TUNED first, never cut
                if (TestLabel != null || tuned)
                {
                    float room = rx - V(5.25f) - V(6) - x;
                    var tf = NornsFonts.Body(V(5) + U(2));   // 2 px larger than the band's markings (owner, 06.11.2026)
                    float tty = cy - tf.GetHeight(g) / 2;
                    var t = ((tuned ? "TUNED · " : "") + (TestLabel != null ? "TEST BUILD · " + TestLabel : "")).TrimEnd(' ', '·').ToUpperInvariant();
                    if (SpacedWidth(g, t, tf, sp) > room)
                    {
                        while (t.Length > 1 && SpacedWidth(g, t + "…", tf, sp) > room) t = t.Substring(0, t.Length - 1).TrimEnd();
                        t += "…";
                    }
                    // on a dark plate (owner, 06.11.2026: on the hull it was 3.4 : 1, unreadable; on the plate 8.8 : 1)
                    float ph = tf.GetHeight(g) + V(3);
                    var plate = new RectangleF(x - V(3), cy - ph / 2, SpacedWidth(g, t, tf, sp) + V(6), ph);
                    using (var p = Round(plate, 3)) using (var pb = new SolidBrush(BodyTheme.KeyRim)) g.FillPath(pb, p);
                    using (var tb = new SolidBrush(BodyTheme.Dread)) Spaced(g, t, tf, tb, x, tty, sp);
                }
            }
        }

        // the label of a test build, embedded by build.ps1 -Test; null in a release build
        internal static string TestLabel = ReadTestLabel();   // not readonly: the self-test draws the band with a label
        static string ReadTestLabel()
        {
            try
            {
                using (var s = typeof(DpsForm).Assembly.GetManifestResourceStream("TheNorns.testbuild.txt"))
                    if (s != null) { var t = new StreamReader(s, Encoding.UTF8).ReadToEnd().Trim(); return t.Length > 0 ? t : null; }
            }
            catch { }
            return null;
        }

        // the band's warning triangle (6 x 4.5 units of v around cx, cy, the mark inside); Settings -> Carousel uses it too
        internal static void WarnTriangle(Graphics g, float cx, float cy, float v, Color c)
        {
            using (var pen = new Pen(c, Math.Max(1f, v * 0.65f)))
                g.DrawPolygon(pen, new[] { new PointF(cx, cy - v * 2.5f), new PointF(cx + v * 3, cy + v * 2), new PointF(cx - v * 3, cy + v * 2) });
            using (var b = new SolidBrush(c)) g.FillRectangle(b, cx - v * 0.35f, cy - v, v * 0.7f, v * 1.6f);
        }

        // the LOG lamp: lit while a combat log is followed, slowly blinking while waiting for one
        float nameLeft, nameRight, nameMid;

        // the body name in Zarame Gothic (by _mokuzai_, SIL OFL 1.1): its outlines only (native\res\name_path.txt, made by
        // tools\make_name_path.ps1 - the font itself is 11 MB), scaled to the ink height asked for
        static PointF[] namePts; static byte[] nameTypes; static SizeF nameSize;
        internal static GraphicsPath NamePath(float inkHeight)
        {
            if (namePts == null)
                try
                {
                    using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.name_path.txt"))
                    {
                        if (st == null) return null;
                        var lines = new StreamReader(st, Encoding.UTF8).ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
                        var wh = lines[0].Split(' ');
                        nameSize = new SizeF(float.Parse(wh[0], CultureInfo.InvariantCulture), float.Parse(wh[1], CultureInfo.InvariantCulture));
                        var pts = new List<PointF>(); var types = new List<byte>();
                        foreach (var l in lines.Skip(1))
                        {
                            var f = l.Split(' ');
                            pts.Add(new PointF(float.Parse(f[0], CultureInfo.InvariantCulture), float.Parse(f[1], CultureInfo.InvariantCulture)));
                            types.Add(byte.Parse(f[2], CultureInfo.InvariantCulture));
                        }
                        namePts = pts.ToArray(); nameTypes = types.ToArray();
                    }
                }
                catch { return null; }
            if (namePts == null || namePts.Length == 0) return null;
            var path = new GraphicsPath(namePts, nameTypes);
            float k = inkHeight / nameSize.Height;
            using (var m = new Matrix()) { m.Scale(k, k); path.Transform(m); }
            return path;
        }
        static Font JapaneseFont(float px)
        {
            foreach (var n in new[] { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS Gothic" })
                try { var f = new Font(n, px, FontStyle.Bold, GraphicsUnit.Pixel); if (f.Name == n) return f; f.Dispose(); } catch { }
            return new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        // the logo at the strip's left: ノルン on the Extended hull, the text THE NORNS on hull B (owner, 30.11.2026: Orbitron
        // SemiBold 9.5 Figma px, #E6E6E6, letter spacing 0.6). The switch cross-fades them with a 2 px slide: the outgoing
        // logo rises and fades in the first 60 %, the incoming one comes up from below in the last 60 %; the lamp moves
        // with the logo's right end. c: the settings key's hover colour (PaintNameKey), null = the printed colours
        GraphicsPath nornLogo, textLogo; float logoUnit = -1;
        void LogoPaths()
        {
            float u = U(1);
            if (u == logoUnit && textLogo != null) return;
            if (nornLogo != null) nornLogo.Dispose(); if (textLogo != null) textLogo.Dispose();
            nornLogo = NamePath(U(9.5f));
            if (nornLogo == null)
                using (var jf = JapaneseFont(U(12.25f))) { nornLogo = new GraphicsPath(); nornLogo.AddString("ノルン", jf.FontFamily, (int)FontStyle.Bold, jf.Size, PointF.Empty, StringFormat.GenericTypographic); }
            textLogo = new GraphicsPath();
            var f = NornsFonts.Screen(U(7.6f)); var sf = StringFormat.GenericTypographic; float x = 0, sp = U(0.48f);
            using (var bmp = new Bitmap(1, 1)) using (var mg = Graphics.FromImage(bmp))
                foreach (var ch in "THE NORNS")
                {
                    if (ch == ' ') { x += mg.MeasureString("n", f, 1000, sf).Width * 0.6f + sp; continue; }
                    textLogo.AddString(ch.ToString(), f.FontFamily, (int)FontStyle.Regular, f.Size, new PointF(x, 0), sf);
                    x += mg.MeasureString(ch.ToString(), f, 1000, sf).Width + sp;
                }
            foreach (var p in new[] { nornLogo, textLogo })
            {
                var b = p.GetBounds();
                using (var m = new Matrix()) { m.Translate(-b.X, -b.Y); p.Transform(m); }
            }
            logoUnit = u;
        }
        void PaintLogo(Graphics g, Color? c)
        {
            LogoPaths();
            float p = HullP, x0 = U(Pad + 7);
            float mid = U(Lerp(Pad + Strip / 2, MidB, p));
            var nb = nornLogo.GetBounds(); var tb = textLogo.GetBounds();
            // the lamp leaves ノルン while it fades and stands at the text's end before the text comes in
            nameLeft = x0; nameRight = x0 + Lerp(nb.Width, tb.Width, Smooth(p / 0.45f)); nameMid = mid;
            float aN = 1 - Smooth(p / 0.6f), aT = Smooth((p - 0.4f) / 0.6f);
            Action<GraphicsPath, RectangleF, float, float, Color, float> draw = (path, b, a, dy, col, weight) =>
            {
                if (a <= 0.004f) return;
                var st = g.Save();
                g.TranslateTransform(x0, mid - b.Height / 2 + dy);
                using (var br = new SolidBrush(Color.FromArgb((int)(a * col.A), col))) g.FillPath(br, path);
                // SemiBold: GDI+ reaches only the variable font's default weight, so the outline is stroked a little
                if (weight > 0) using (var pen = new Pen(Color.FromArgb((int)(a * col.A), col), weight) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                g.Restore(st);
            };
            draw(nornLogo, nb, aN, -U(2) * (1 - aN), c ?? Color.FromArgb(244, 245, 247), 0);
            draw(textLogo, tb, aT, U(2) * (1 - aT), c ?? Color.FromArgb(230, 230, 230), U(0.3f));
        }

        // a part drawn at a part of its opacity (the switch fades the Extended-only parts: power display, band)
        void Faded(Graphics g, float a, Action<Graphics> paint)
        {
            if (a >= 0.999f) { paint(g); return; }
            if (a <= 0.004f) return;
            using (var layer = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (var lg = Graphics.FromImage(layer))
                {
                    lg.SmoothingMode = g.SmoothingMode; lg.TextRenderingHint = g.TextRenderingHint; lg.PixelOffsetMode = g.PixelOffsetMode;
                    paint(lg);
                }
                using (var ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(new ColorMatrix { Matrix33 = a });
                    g.DrawImage(layer, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, ia);
                }
            }
        }

        void PaintLamp(Graphics g, bool following, bool noClients, double secs)
        {
            float d = U(6.825f), x = nameRight + U(Lerp(6, 5.6f, HullP)), y = nameMid - d / 2;
            if (noClients) { PaintAlarmLamp(g, x, y, d, secs); return; }
            double level = following ? 1 : 0.25 + 0.75 * Math.Max(0, Math.Sin(secs * Math.PI / 1.2));
            var a = BodyTheme.Accent;
            SoftGlow(g, new PointF(x + d / 2, y + d / 2), d / 2 + U(5), a, (int)(level * 150));
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(x, y, d, d);
                using (var pb = new PathGradientBrush(path))
                {
                    pb.CenterColor = Mix(BodyTheme.LampCoreOff, BodyTheme.LampCoreOn, level);
                    pb.SurroundColors = new[] { Mix(BodyTheme.LampEdgeOff, BodyTheme.LampEdgeOn, level) };
                    g.FillPath(pb, path);
                }
            }
            using (var pen = new Pen(Color.FromArgb(80, 12, 13, 15), U(0.6f))) g.DrawEllipse(pen, x, y, d, d);
        }

        // no EVE client found: the lamp flashes red (the Close key's red) in bursts of 6, from very fast to one last slow
        // flash - flash i lasts 0.07 + 0.8 * ln(1 + i) / ln 6 s - then 1.4 s dark before the next burst
        internal static readonly Color AlarmRed = BodyTheme.Alarm;   // one red (owner, 1.5.2): the Lightning rod's, 232 22 14 is gone
        internal static double AlarmLevel(double secs)
        {
            double total = 0;
            for (int i = 0; i < 6; i++) total += Flash(i);
            double t = secs % (total + 1.4);
            for (int i = 0; i < 6; i++)
            {
                double f = Flash(i);
                if (t < f) { double s = Math.Sin(Math.PI * t / f); return s * s; }
                t -= f;
            }
            return 0;
        }
        static double Flash(int i) { return 0.07 + 0.8 * Math.Log(1 + i) / Math.Log(6); }

        void PaintAlarmLamp(Graphics g, float x, float y, float d, double secs)
        {
            double level = AlarmLevel(secs);
            var red = AlarmRed;
            SoftGlow(g, new PointF(x + d / 2, y + d / 2), d / 2 + U(5), red, (int)(level * 170));
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(x, y, d, d);
                using (var pb = new PathGradientBrush(path))
                {
                    pb.CenterColor = Mix(Color.FromArgb(70, 22, 18), Color.FromArgb(255, 200, 190), level);
                    pb.SurroundColors = new[] { Mix(Color.FromArgb(45, 14, 12), red, level) };
                    g.FillPath(pb, path);
                }
            }
            using (var pen = new Pen(Color.FromArgb(80, 12, 13, 15), U(0.6f))) g.DrawEllipse(pen, x, y, d, d);
        }

        // a soft, blurred halo: a radial gradient with a bell-shaped falloff (GDI+ has no blur)
        internal static void SoftGlow(Graphics g, PointF c, float radius, Color col, int alpha)
        {
            if (alpha <= 2 || radius <= 0 || Potato || EyeComfort) return;   // eye comfort: no glow (Palette.cs)
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(c.X - radius, c.Y - radius, 2 * radius, 2 * radius);
                using (var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(Math.Min(255, alpha), col), SurroundColors = new[] { Color.FromArgb(0, col) } })
                {
                    pb.SetSigmaBellShape(1f, 1f);
                    g.FillPath(pb, path);
                }
            }
        }

        // the power display's clock: it runs at full speed in a site and slows down smoothly while the fleet warps
        // (a fleet warp, and no damage on NPCs for more than 8 s since it), then picks up again with the first hit
        double animTime, animSpeed = 1, animLast = -1;
        double AnimTime(DateTime now)
        {
            double t = Clock, dt = animLast < 0 ? 0 : Math.Min(0.2, t - animLast);
            animLast = t;
            var warp = stats.Tracker.LastWarpTime;
            bool warping = warp > DateTime.MinValue && stats.LastNpcHit < warp && (now - warp).TotalSeconds > Tune.WarpingAfterS.V;
            animSpeed += ((warping ? 0.08 : 1.0) - animSpeed) * 0.04;
            animTime += dt * animSpeed;
            return animTime;
        }

        // the fleet is in warp: from the fleet's warp (the leader's warp in the log) until the first hit on an NPC after it,
        // at most Tune.WarpAnimS (the log does not say when the warp ends). The log's times are EVE time (UTC): "now" is UTC
        // too (24.11.2026: the local time put every warp an hour in the past, so the display never jumped)
        public bool? DemoFleetWarp;   // selftest
        bool FleetInWarp()
        {
            var now = DemoNow ?? DateTime.UtcNow;
            var warp = stats.Tracker.LastWarpTime;
            return warp > DateTime.MinValue && now >= warp && stats.LastNpcHit < warp && (now - warp).TotalSeconds < Tune.WarpAnimS.V;
        }

        internal static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // the power display: a small black glass, tilted back a little (its top edge narrower, the bottom lip thicker),
        // running the working animation while a log is followed; a wipe texture lies on the glass
        static Bitmap glassTexture;
        internal static Bitmap GlassTexture
        {
            get
            {
                if (glassTexture == null)
                    try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.power_glass.png")) if (s != null) glassTexture = new Bitmap(s); }
                    catch { }
                return glassTexture;
            }
        }

        // no EVE client (owner, 27.10.2026): the power display turns slowly in the lamp's red and now and then fails like a
        // short circuit, at random: in about one of five half-seconds it goes out for a moment (40-160 ms) or dims and
        // stutters. 1 = lit, 0 = off
        internal static double ShortLevel(double secs)
        {
            Func<double, double> hash = e => { double t = Math.Sin(e * 12.9898 + 78.233) * 43758.5453; return t - Math.Floor(t); };
            double slot = Math.Floor(secs / 0.5);
            if (hash(slot) > 0.2) return 1;
            double start = slot * 0.5 + hash(slot + 0.31) * 0.3, len = 0.04 + hash(slot + 0.67) * 0.12;
            if (secs < start || secs > start + len) return 1;
            if (hash(slot + 0.93) < 0.5) return 0;                                  // out for a moment
            return hash(Math.Floor(secs / 0.03) + 0.17) < 0.5 ? 0.25 : 0.7;      // dims and stutters
        }

        // and a failing column of the glass (owner's reference, 28.10.2026): now and then a thin vertical line of broken
        // pixels lights up at a random place for 0.08-0.3 s, flickering, sometimes with a fainter twin next to it.
        // Returns the line's place (0..1 of the width) and brightness, or null
        static double ShortHash(double e) { double t = Math.Sin(e * 12.9898 + 78.233) * 43758.5453; return t - Math.Floor(t); }
        internal static Tuple<double, double> ShortLine(double secs)
        {
            double slot = Math.Floor(secs / 0.7);
            if (ShortHash(slot + 0.11) > 0.3) return null;
            double start = slot * 0.7 + ShortHash(slot + 0.41) * 0.35, len = 0.08 + ShortHash(slot + 0.77) * 0.22;
            if (secs < start || secs > start + len) return null;
            double flick = ShortHash(Math.Floor(secs / 0.03) + 0.29);
            return Tuple.Create(0.12 + ShortHash(slot + 0.53) * 0.76, flick < 0.25 ? 0.15 : 0.55 + 0.45 * flick);
        }

        void PaintLineOfBrokenPixels(Graphics g, RectangleF face, double x, double bright, double seed)
        {
            float px = Math.Max(1f, U(1)), lx = face.Left + (float)(face.Width * x);
            for (float y = face.Top; y < face.Bottom; )
            {
                double h = ShortHash(seed + y * 0.37);
                float seg = px * (2 + (float)(h * 9));
                int a = h < 0.18 ? 0 : (int)(bright * (120 + 135 * ShortHash(seed + y * 1.7)));   // gaps and uneven pixels
                if (a > 0) using (var b = new SolidBrush(Color.FromArgb(Math.Min(255, a), Mix(AlarmRed, Color.FromArgb(255, 210, 200), 0.35)))) g.FillRectangle(b, lx, y, px, seg);
                y += seg;
            }
        }

        void PaintPower(Graphics g, bool following, double animSecs, bool noClients, double secs)
        {
            double shortLevel = noClients ? ShortLevel(secs) : 0;
            if (noClients) animSecs = secs * 0.15;   // slowed down, as while the fleet warps
            if (Potato) animSecs = 0;
            var r = PowerRect;
            var sh = r; sh.Offset(0, U(3.5f)); sh.Inflate(-U(1), 0);
            using (var sp = Round(sh, 11)) using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillPath(b, sp);
            using (var lip = Round(new RectangleF(r.X, r.Y + U(1.5f), r.Width, r.Height), 11)) using (var b = new SolidBrush(Color.FromArgb(8, 9, 11))) g.FillPath(b, lip);
            var face = PowerFace;
            using (var fp = Round(face, 11))
            {
                using (var pb = new PathGradientBrush(fp) { CenterColor = Color.FromArgb(12, 13, 16), SurroundColors = new[] { Color.FromArgb(3, 3, 4) } }) g.FillPath(pb, fp);
                var st = g.Save();
                g.SetClip(fp);
                if (DemoPreview != null)
                {
                    // selftest: a made-up client picture where the client module's live one lies (Fleet.cs), cut the same way
                    var area = Rectangle.Round(face);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(DemoPreview, area, LivePreview.Crop(DemoPreview.Size, area.Size), GraphicsUnit.Pixel);
                    PaintPreviewName(g, face, DemoPreviewName, secs);
                }
                else if (fleet == null || !fleet.Preview.Shown)   // under the live picture nothing needs drawing
                {
                    var dotColor = noClients ? Mix(Color.FromArgb(12, 13, 16), AlarmRed, shortLevel) : BodyTheme.Lamp;
                    if (!noClients || shortLevel > 0)
                        // it runs while a log is followed - and always while the client module is on (owner, 29.10.2026: with
                        // the live picture turned off the animation stood still)
                    {
                        double at = following || noClients || fleet != null ? animSecs : 0;
                        // Warp: its own clock (the slow-down between sites would slow the jump itself), and the jump in step
                        // with the fleet's warp (owner, 24.11.2026)
                        if (PowerAnimName == "warp" && at != 0 && !Potato) at = secs;
                        PowerAnims.FleetWarp = DemoFleetWarp ?? FleetInWarp();
                        // Carousel on, the live picture off: a switch blurs it and shows the character's name (SwitchName.cs)
                        if (!noClients) { WatchSwitch(); PaintAnimWithSwitch(g, face, (ag, af) => PowerAnims.Draw(PowerAnimName, "body", ag, af, at, dotColor)); }
                        else PowerAnims.Draw(PowerAnimName, "body", g, face, at, dotColor);
                    }
                    var line = noClients ? ShortLine(secs) : null;
                    if (line != null)
                    {
                        double seed = Math.Floor(secs / 0.7);
                        PaintLineOfBrokenPixels(g, face, line.Item1, line.Item2, seed);
                        if (ShortHash(seed + 0.83) < 0.4) PaintLineOfBrokenPixels(g, face, line.Item1 + 2.5 * U(1) / face.Width, line.Item2 * 0.45, seed + 3);
                    }
                }
                g.Restore(st);
                PaintPowerGlass(g, face, fp);
            }
        }

        // tilted back: the face is a touch narrower than the display
        RectangleF PowerFace { get { var r = PowerRect; return new RectangleF(r.X + U(0.6f), r.Y, r.Width - U(1.2f), r.Height); } }
        public Bitmap DemoPreview;   // selftest: a client picture on the power display
        public string DemoPreviewName;   // selftest: its character

        // the active client's character over its live picture (owner, 29.10.2026): at the glass's foot in the module
        // titles' Orbitron caps, on a dark fade; a name too long for the glass runs by quickly (Potato: cut with "…")
        void PaintPreviewName(Graphics g, RectangleF face, string name, double secs, double alpha = 1)
        {
            if (alpha <= 0.004) return;
            int a8 = (int)(255 * Math.Min(1, alpha));
            if (string.IsNullOrEmpty(name)) return;
            var text = name.ToUpperInvariant();
            var f = NornsFonts.Screen(U(7));   // 25 % larger than at first (owner, 29.10.2026)
            float th = f.GetHeight(g), bandH = th + U(5.5f);
            var band = RectangleF.FromLTRB(face.Left, face.Bottom - bandH, face.Right, face.Bottom);
            using (var lg = new LinearGradientBrush(RectangleF.Inflate(band, 0, 1), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(200 * a8 / 255, 0, 0, 0), 90f)) g.FillRectangle(lg, band);
            float pad = U(5), avail = face.Width - 2 * pad, ty = face.Bottom - U(2.5f) - th;
            float tw = g.MeasureString(text, f, 10000, StringFormat.GenericTypographic).Width;
            var st = g.Save();
            g.IntersectClip(RectangleF.FromLTRB(face.Left + U(2), band.Top, face.Right - U(2), face.Bottom));
            using (var b = new SolidBrush(Color.FromArgb(a8, BodyTheme.Ink)))
            {
                if (tw <= avail) g.DrawString(text, f, b, face.Left + (face.Width - tw) / 2, ty, StringFormat.GenericTypographic);
                else if (Potato)
                    g.DrawString(text, f, b, new RectangleF(face.Left + pad, ty, avail, th + U(1)), new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                else
                {
                    // the running line: from the left edge on, then again after a gap; 39 units a second (15 % slower than
                    // at first, owner 29.10.2026)
                    float gap = U(18), loop = tw + gap;
                    float x = face.Left + pad - (float)(secs * U(39.1f) % loop);
                    g.DrawString(text, f, b, x, ty, StringFormat.GenericTypographic);
                    g.DrawString(text, f, b, x + loop, ty, StringFormat.GenericTypographic);
                }
            }
            g.Restore(st);
        }

        // over the glass's content: the texture's light marks and the rim
        void PaintPowerGlass(Graphics g, RectangleF face, GraphicsPath fp)
        {
            var tex = Potato ? null : GlassTexture;
            if (tex != null)
            {
                var st = g.Save();
                g.SetClip(fp);
                // the texture's light marks only (white, alpha = their brightness x 0.19), 150 % of the glass
                var cm = new ColorMatrix(new[]
                {
                    new float[] { 0, 0, 0, 0.19f * 0.30f, 0 }, new float[] { 0, 0, 0, 0.19f * 0.59f, 0 }, new float[] { 0, 0, 0, 0.19f * 0.11f, 0 },
                    new float[] { 0, 0, 0, 0, 0 }, new float[] { 1, 1, 1, 0, 1 }
                });
                using (var ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(cm);
                    float tw = face.Width * 1.5f, th = face.Height * 1.5f;
                    g.DrawImage(tex, new Rectangle((int)(face.Left - (tw - face.Width) / 2), (int)(face.Top - (th - face.Height) / 2), (int)tw, (int)th), 0, 0, tex.Width, tex.Height, GraphicsUnit.Pixel, ia);
                }
                g.Restore(st);
            }
            using (var pen = new Pen(Color.FromArgb(28, 29, 32), U(1))) g.DrawPath(pen, fp);
            using (var pen = new Pen(Color.FromArgb(15, 255, 255, 255), 1f)) g.DrawPath(pen, fp);
        }

        // the client module's live picture (Fleet.cs) lies over the face; its lid carries what the body has there: the
        // body's own pixels around the rounded glass (cut from this frame, so a heated hull shows too), the light marks, the rim
        Rectangle PreviewArea { get { var f = PowerFace; return Rectangle.FromLTRB((int)Math.Floor(f.Left), (int)Math.Floor(f.Top), (int)Math.Ceiling(f.Right), (int)Math.Ceiling(f.Bottom)); } }
        Bitmap PowerLid(Bitmap frame, Rectangle area, string name)
        {
            var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            using (var cut = frame.Clone(area, frame.PixelFormat))
            using (var tb = new TextureBrush(cut))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;   // on a transparent lid the default hint breaks the letters
                g.TranslateTransform(-area.X, -area.Y);
                tb.TranslateTransform(area.X, area.Y);
                var face = PowerFace;
                using (var fp = Round(face, 11))
                using (var corners = new GraphicsPath(FillMode.Alternate))
                {
                    corners.AddRectangle(area); corners.AddPath(fp, false);
                    g.FillPath(tb, corners);
                    var st = g.Save();
                    g.SetClip(fp);
                    PaintPreviewName(g, face, name, DemoSeconds ?? Clock);
                    g.Restore(st);
                    PaintPowerGlass(g, face, fp);
                }
            }
            return bmp;
        }

        // Close: a pale grey anodised key in a dark casing, red under the mouse. Each key carries a small dark Material
        // mark (owner, 1.5.2: three alike keys told apart only under the mouse): remove, unfold_less / unfold_more, close
        void PaintClose(Graphics g, bool hover, bool down)
        {
            if (!Standalone) return;
            KeyAt(g, CloseRect, keyHv[0], keyDn[0], U(1), AlarmRed, MaterialIcon.Close);
        }

        // Minimize: the same key, the dread tone under the mouse (owner, 04.11.2026: a yellow; 1.5.2: the one yellow)
        void PaintMinimize(Graphics g, bool hover, bool down)
        {
            if (!Standalone) return;
            KeyAt(g, MinRect, keyHv[1], keyDn[1], U(1), MinYellow, MaterialIcon.Remove);
        }
        internal static readonly Color MinYellow = BodyTheme.Dread;
        // the mode key (compact / full): green under the mouse, the same tone (owner, 04.11.2026)
        void PaintModeKey(Graphics g, bool hover, bool down)
        {
            if (!Standalone) return;
            bool on = ModeUsable;
            KeyAt(g, ModeRect, on ? keyHv[2] : 0, on ? keyDn[2] : 0, U(1), ModeGreen, Compact ? MaterialIcon.UnfoldMore : MaterialIcon.UnfoldLess, !on);
        }
        internal static readonly Color ModeGreen = Color.FromArgb(86, 168, 56);   // softer and darker, a touch of yellow (owner, 04.11.2026)

        // u = one logical px (U(1)) of the window that draws it
        internal static void CloseKey(Graphics g, RectangleF r, bool hover, bool down, float u) { Key(g, r, hover, down, u, AlarmRed, MaterialIcon.Close); }
        static readonly Color KeyMark = Color.FromArgb(150, BodyTheme.KeyRim);   // the mark on the key's face: dark, so it reads on the pale face and on the lit one
        // off: the disabled state (a dark face, a faint mark; the caller gives no hover and no down)
        internal static void Key(Graphics g, RectangleF r, bool hover, bool down, float u, Color hot, string icon, bool off = false) { KeyAt(g, r, hover ? 1 : 0, down ? 1 : 0, u, hot, icon, off); }
        // hl, dl: how far the key is under the mouse and pressed, 0..1 (the main body's keys ease in and out, StepKeys);
        // pressed, the face sinks half a px and draws in by a third of a px a side (owner, 30.11.2026: a micro-animation)
        internal static void KeyAt(Graphics g, RectangleF r, float hl, float dl, float u, Color hot, string icon, bool off = false)
        {
            var pressed = Mix(hot, Color.Black, 0.36);
            Func<RectangleF, float, GraphicsPath> round = (rr, lr) => Theme.Round(rr, u * lr * 0.6f, 0.6f);
            using (var cp = round(r, 5))
            using (var lg = new LinearGradientBrush(r, Color.FromArgb(44, 46, 49), Color.FromArgb(23, 24, 26), 90f))
            {
                g.FillPath(lg, cp);
                using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f)) g.DrawPath(pen, cp);
            }
            var face = RectangleF.Inflate(r, -2 * u, -2 * u);
            if (dl > 0) { face.Inflate(-0.35f * u * dl, -0.35f * u * dl); face.Offset(0, 0.5f * u * dl); }
            var c = off ? Color.FromArgb(78, 80, 85) : Mix(Mix(Color.FromArgb(150, 154, 162), hot, hl), pressed, dl);
            using (var fp = round(face, 3.5f))
            {
                using (var b = new SolidBrush(c)) g.FillPath(b, fp);
                using (var lg = new LinearGradientBrush(face, Color.Black, Color.White, 0f))
                {
                    lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(46, 0, 0, 0), Color.FromArgb(41, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), Color.FromArgb(56, 0, 0, 0) }, Positions = new[] { 0f, 0.3f, 0.6f, 1f } };
                    g.FillPath(lg, fp);
                }
                using (var lg = new LinearGradientBrush(face, Color.FromArgb(31, 255, 255, 255), Color.FromArgb(38, 0, 0, 0), 90f)) g.FillPath(lg, fp);
            }
            if (icon != null)
            {
                float ic = Math.Min(face.Width, face.Height) * 0.82f;
                using (var b = new SolidBrush(off ? Color.FromArgb(70, KeyMark) : KeyMark)) MaterialIcon.Draw(g, icon, new RectangleF(face.Left + (face.Width - ic) / 2, face.Top + (face.Height - ic) / 2, ic, ic), b);
            }
        }

        // ---------------- titan / dreadnought alarm ----------------
        // a titan on grid (a hit to or from it in the last 20 s): the hull glows like heated metal, up to bright red in
        // about a second, and cools down slowly (about 10 s) once it is gone. A dreadnought heats it the same way, in a rich
        // yellow (owner, 28.10.2026); a titan's red goes over it
        double heat, heatY, heatClock = -1;
        public double? DemoHeat, DemoHeatY;   // selftest
        DateTime dreadDemo = DateTime.MinValue; bool dreadDemoHot;
        // --preview-dread: a dreadnought on grid for 6 s, then gone, every 16 s
        public void StartDreadDemo() { dreadDemo = DateTime.UtcNow; }
        // the heat's stops from the one alarm and dread tokens (owner, 1.5.2): dark, deep, the tone, and white-hot
        internal static readonly Color[] HotRed = HeatRamp(BodyTheme.Alarm), HotYellow = HeatRamp(BodyTheme.Dread);
        static Color[] HeatRamp(Color c) { return new[] { Mix(c, Color.Black, 0.42), Mix(c, Color.Black, 0.16), c, Mix(c, Color.White, 0.3) }; }
        void PaintHeat(Graphics g, DateTime now)
        {
            double t = Clock, dt = heatClock < 0 ? 0 : Math.Min(0.5, t - heatClock);
            heatClock = t;
            bool titan = (now - stats.LastTitan).TotalSeconds < Tune.OnGridS.V;
            bool demoHot = dreadDemo != DateTime.MinValue && (DateTime.UtcNow - dreadDemo).TotalSeconds % 16 < 6;
            if (demoHot && !dreadDemoHot && SpawnSound) PlayAlert();   // the demo's dreadnought spawns: the alert, if it is on
            dreadDemoHot = demoHot;
            bool dread = (now - stats.LastDread).TotalSeconds < Tune.OnGridS.V || demoHot;
            heat += ((titan ? 1 : 0) - heat) * (1 - Math.Exp(-dt / (titan ? Tune.HeatRiseTau.V : Tune.HeatFallTau.V)));
            heatY += ((dread ? 1 : 0) - heatY) * (1 - Math.Exp(-dt / (dread ? Tune.HeatRiseTau.V : Tune.HeatFallTau.V)));
            PaintHot(g, DemoHeatY ?? heatY, HotYellow, t);
            PaintHot(g, DemoHeat ?? heat, HotRed, t);
        }
        // c: the top, the middle, the bottom of the heated hull, and the glow under it
        void PaintHot(Graphics g, double h, Color[] c, double t)
        {
            if (h < 0.01) return;
            var all = new RectangleF(0, 0, Width, Height);
            using (var body = Round(all, 24))
            using (var region = new Region(body))
            {
                using (var cav = Round(CavityRect, 17)) region.Exclude(cav);
                if (!Pvp) { region.Exclude(DamageRect); region.Exclude(PowerRect); } region.Exclude(CloseRect); if (Standalone) { region.Exclude(MinRect); region.Exclude(ModeRect); }   // the glass and the key stay as they are
                var st = g.Save();
                g.SetClip(region, CombineMode.Replace);
                double flick = 0.94 + 0.06 * Math.Sin(t * 7.3) * Math.Sin(t * 3.1);
                // heated steel: dull red at the top, bright red-orange at the bottom where the "heat" sits
                using (var lg = new LinearGradientBrush(all, Color.Black, Color.Black, 90f))
                {
                    lg.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb((int)(h * 125 * flick), c[0]), Color.FromArgb((int)(h * 150 * flick), c[1]), Color.FromArgb((int)(h * 170 * flick), c[2]) },
                        Positions = new[] { 0f, 0.55f, 1f }
                    };
                    g.FillRectangle(lg, all);
                }
                SoftGlow(g, new PointF(Width / 2f, Height), Width * 0.7f, c[3], (int)(h * 70 * flick));
                g.Restore(st);
            }
        }

        // ---------------- the damage display ----------------
        // a small black glass on the strip, level with the power display, between ノルン + lamp and the LOG / RST plate:
        // the detected NPC faction's name, and the damage types it deals with their share (EVE University wiki, "NPC damage
        // types", 27.10.2026). A new faction fades in. Icons: Material bolt / local_fire_department / trip_origin / flare.
        RectangleF DamageRect
        {
            get
            {
                // hull B (owner, 30.11.2026): 68 wide (85 Figma px), 8 left of the first key, on the centre line
                var mini = new RectangleF(StripRect.Right - KeysW - U(8) - U(68), U(MidB - 8.5f), U(68), U(17));
                if (HullP >= 1) return mini;
                // right-aligned to the printed dot, as far from it as the power display on its other side (owner 27.10.2026)
                var p = PowerRect; float right = DotCenter.X - (p.Left - DotCenter.X), minLeft = nameRight + U(6) + U(6.825f) + U(9);
                var full = RectangleF.FromLTRB(Math.Max(minLeft, right - U(74)), p.Top, right, p.Bottom);
                return Lerp(full, mini, HullP);
            }
        }

        enum Dmg { EM, Thermal, Kinetic, Explosive }
        // the faction's damage dealt in %, the larger first; null = omni (all four alike); empty = varies / unknown
        static readonly Dictionary<string, Tuple<Dmg, int>[]> DamageDealt = new Dictionary<string, Tuple<Dmg, int>[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Serpentis", new[] { Tuple.Create(Dmg.Thermal, 55), Tuple.Create(Dmg.Kinetic, 45) } },
            { "Angel Cartel", new[] { Tuple.Create(Dmg.Explosive, 62), Tuple.Create(Dmg.Kinetic, 22) } },
            { "Blood Raiders", new[] { Tuple.Create(Dmg.EM, 50), Tuple.Create(Dmg.Thermal, 48) } },
            { "Guristas", new[] { Tuple.Create(Dmg.Kinetic, 79), Tuple.Create(Dmg.Thermal, 18) } },
            { "Sansha", new[] { Tuple.Create(Dmg.EM, 53), Tuple.Create(Dmg.Thermal, 47) } },
            { "Rogue Drones", new Tuple<Dmg, int>[0] },
            { "Sleepers", null },
            { "Drifters", null },   // not on the wiki page: they deal all four types
            { "Triglavian", new[] { Tuple.Create(Dmg.Thermal, 60), Tuple.Create(Dmg.Explosive, 40) } },
            { "Amarr", new[] { Tuple.Create(Dmg.EM, 47), Tuple.Create(Dmg.Thermal, 42) } },
            { "Caldari", new[] { Tuple.Create(Dmg.Kinetic, 51), Tuple.Create(Dmg.Thermal, 48) } },
            { "Gallente", new[] { Tuple.Create(Dmg.Kinetic, 60), Tuple.Create(Dmg.Thermal, 39) } },
            { "Minmatar", new[] { Tuple.Create(Dmg.Explosive, 50), Tuple.Create(Dmg.Kinetic, 31) } },
            { "CONCORD", null },
            { "Mordu", new[] { Tuple.Create(Dmg.Kinetic, 70), Tuple.Create(Dmg.Thermal, 30) } },
        };
        static string DamageIcon(Dmg d)
        {
            switch (d)
            {
                case Dmg.EM: return MaterialIcon.Bolt;
                case Dmg.Thermal: return MaterialIcon.Fire;
                case Dmg.Kinetic: return MaterialIcon.TripOrigin;
                default: return MaterialIcon.Flare;
            }
        }
        static Color DamageColor(Dmg d)
        {
            switch (d)
            {
                case Dmg.EM: return Color.FromArgb(96, 160, 240);
                case Dmg.Thermal: return Color.FromArgb(232, 84, 56);
                case Dmg.Kinetic: return Color.FromArgb(196, 200, 210);
                default: return Color.FromArgb(238, 164, 50);
            }
        }

        string damageFaction; double damageSince = -10;
        public bool DemoDamageSettled = true;   // selftest: the faction shown fully (no fade)

        void PaintDamage(Graphics g)
        {
            var r = DamageRect;
            // the glass in a dark lip with its shadow on the hull, like the power display
            var sh = r; sh.Offset(0, U(3.5f)); sh.Inflate(-U(1), 0);
            using (var sp = Round(sh, 9)) using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillPath(b, sp);
            using (var lip = Round(new RectangleF(r.X, r.Y + U(1.5f), r.Width, r.Height), 9)) using (var b = new SolidBrush(Color.FromArgb(8, 9, 11))) g.FillPath(b, lip);
            using (var fp = Round(r, 9))
            {
                using (var pb = new PathGradientBrush(fp) { CenterColor = Color.FromArgb(12, 13, 16), SurroundColors = new[] { Color.FromArgb(3, 3, 4) } }) g.FillPath(pb, fp);
                using (var pen = new Pen(Color.FromArgb(28, 29, 32), U(1))) g.DrawPath(pen, fp);
                using (var pen = new Pen(Color.FromArgb(15, 255, 255, 255), 1f)) g.DrawPath(pen, fp);
            }
            // the switch: the content fades out to the half way point and in with the other layout after it
            bool mini = HullP >= 0.5f; float morphA = Morphing ? Math.Abs(2 * HullP - 1) : 1;
            var clip = g.Save(); g.IntersectClip(r);
            try { PaintDamageContent(g, r, mini, morphA); } finally { g.Restore(clip); }
        }
        void PaintDamageContent(Graphics g, RectangleF r, bool mini, float morphA)
        {
            var faction = stats.DetectedFaction;
            double t = Clock;
            if (faction != damageFaction) { damageFaction = faction; damageSince = t; }
            if (string.IsNullOrEmpty(faction))
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(70 * morphA), BodyTheme.Ink))) Centered(g, L.T("NO NPC"), NornsFonts.Body(U(5.5f)), b, r);
                return;
            }
            double a = DemoDamageSettled && DemoNow != null ? 1 : Math.Min(1, (t - damageSince) / 0.9);
            a = a * a * (3 - 2 * a) * morphA;   // a smooth fade in
            float pad = U(4);
            var nf = NornsFonts.Body(U(5.5f) + K);   // 1 px larger and 2 px lower (owner, 27.10.2026)
            if (!mini)
            using (var b = new SolidBrush(Color.FromArgb((int)(a * 230), Mix(FactionColor(faction), BodyTheme.Ink, 0.35))))
                g.DrawString(faction.ToUpperInvariant(), nf, b, new RectangleF(r.Left + pad, r.Top + U(3) + 2 * K, r.Width - 2 * pad, nf.GetHeight(g) + U(1)),
                    new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            Tuple<Dmg, int>[] dealt;
            DamageDealt.TryGetValue(faction, out dealt);
            // hull B: the resists only, 12 Figma px of air at each end (owner, 30.11.2026)
            var row = mini ? RectangleF.FromLTRB(r.Left + U(9.6f), r.Top, r.Right - U(9.6f), r.Bottom) : RectangleF.FromLTRB(r.Left + pad, r.Top + U(12), r.Right - pad, r.Bottom - U(3));
            var vf = NornsFonts.Screen(U(mini ? 7.5f : 6.5f));
            if (dealt == null && DamageDealt.ContainsKey(faction))
            {
                // omni: the four icons side by side
                float ic = U(7.5f), step = row.Width / 4;
                for (int i = 0; i < 4; i++)
                    using (var b = new SolidBrush(Color.FromArgb((int)(a * 255), DamageColor((Dmg)i))))
                        MaterialIcon.Draw(g, DamageIcon((Dmg)i), new RectangleF(row.Left + step * i + (step - ic) / 2, row.Top + (row.Height - ic) / 2, ic, ic), b);
                return;
            }
            if (dealt == null || dealt.Length == 0)
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(a * 150), BodyTheme.Ink))) Centered(g, dealt == null ? "?" : L.T("VARIES"), NornsFonts.Body(U(5.5f)), b, row);
                return;
            }
            // icon + share for each type, the cells spread across the glass
            float cell = row.Width / dealt.Length, isz = U(mini ? 7 : 8);
            for (int i = 0; i < dealt.Length; i++)
            {
                var d = dealt[i];
                string v = d.Item2.ToString(CultureInfo.InvariantCulture);
                float tw = g.MeasureString(v, vf, 1000, StringFormat.GenericTypographic).Width, w = isz + U(2) + tw;
                float x = row.Left + cell * i + (cell - w) / 2, cy = row.Top + row.Height / 2;
                using (var ib = new SolidBrush(Color.FromArgb((int)(a * 255), DamageColor(d.Item1))))
                    MaterialIcon.Draw(g, DamageIcon(d.Item1), new RectangleF(x, cy - isz / 2, isz, isz), ib);
                using (var tb = new SolidBrush(Color.FromArgb((int)(a * 240), BodyTheme.Ink)))
                    g.DrawString(v, vf, tb, x + isz + U(2), cy - vf.GetHeight(g) / 2 + U(0.3f), StringFormat.GenericTypographic);
            }
        }

        static void Centered(Graphics g, string text, Font f, Brush b, RectangleF r)
        {
            var sz = g.MeasureString(text, f, 1000, StringFormat.GenericTypographic);
            g.DrawString(text, f, b, r.Left + (r.Width - sz.Width) / 2, r.Top + (r.Height - sz.Height) / 2, StringFormat.GenericTypographic);
        }

        // ---------------- the OLED screen ----------------
        void PaintScreen(Graphics g, DateTime now)
        {
            var glassR = GlassRect;
            using (var gp = Round(glassR, 13))
            {
                var st = g.Save();
                g.SetClip(gp);
                var c = RectangleF.FromLTRB(glassR.Left + U(10), glassR.Top + U(9), glassR.Right - U(10), glassR.Bottom - U(8));
                float gap = U(6), line = Math.Max(1f, U(0.5f));
                float avail = c.Height - 4 * gap - 2 * line;
                float h1 = avail * 1.1f / 3.7f, h2 = avail * 0.9f / 3.7f, h3 = avail * 1.7f / 3.7f;
                if (Compact) { h1 = U(60.8f); h2 = U(49.7f); h3 = avail - h1 - h2; }   // the graphs as tall as in the full body
                float y = c.Top;
                if (settingsOpen) PaintSettings(g, c);
                else if (Pvp) PaintPvp(g, c, now);   // PvP mode: the HUD in place of the three modules (PvpHud.cs)
                else
                {
                    PaintDpsOut(g, new RectangleF(c.Left, y, c.Width, h1), now); y += h1 + gap;
                    using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, y, c.Width, line); y += line + gap;
                    if (Competition) PaintLightningRod(g, new RectangleF(c.Left, y, c.Width, h2), now);   // Competition: the runner
                    else PaintSmartbombs(g, new RectangleF(c.Left, y, c.Width, h2), now);
                    y += h2 + gap;
                    using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, y, c.Width, line); y += line + gap;
                    PaintIsk(g, new RectangleF(c.Left, y, c.Width, c.Bottom - y));
                }

                // where the mouse is, it lights the dirt on the glass, not the display (owner, 31.10.2026)
                var m = Potato ? null : DemoMouse ?? glare;
                if (m != null)
                {
                    // the keys on the glass stay clear: the settings' keys, or the modules' fx keys
                    var keys = settingsOpen ? KeyRects() : new[] { vortonFx, sbFx };
                    foreach (var k in keys) if (!k.IsEmpty) g.SetClip(k, CombineMode.Exclude);
                    GlassDirt.Paint(g, glassR, m.Value, U(1));
                }
                g.Restore(st);
            }
        }

        // emissive text: a faint halo, then the glyphs
        void Glow(Graphics g, string text, Font f, Color c, float x, float y, bool rightAligned = false)
        {
            text = text.ToUpperInvariant();
            if (rightAligned) x -= g.MeasureString(text, f, 1000, StringFormat.GenericTypographic).Width;
            if (!Potato && !EyeComfort)
            using (var halo = new SolidBrush(Color.FromArgb(28, c)))
                foreach (var o in new[] { new PointF(-0.6f, 0), new PointF(0.6f, 0), new PointF(0, -0.6f), new PointF(0, 0.6f) })
                    g.DrawString(text, f, halo, x + o.X * K, y + o.Y * K, StringFormat.GenericTypographic);
            using (var b = new SolidBrush(c)) g.DrawString(text, f, b, x, y, StringFormat.GenericTypographic);
        }

        Color Muted { get { return Color.FromArgb(175, BodyTheme.Ink); } }


        // the anomaly's clear time (owner, 27.10.2026): from warp to warp. After the fleet warp the Vorton lines sink, then
        // the time of the site just left counts up from 00:00 mid-graph in the headings' Orbitron; the first hit on an NPC
        // fades it out fast and the lines come back. The first warp of a session has no site before it: no time
        float quiet, timerA;            // 0..1: how far the lines are down, how much of the timer shows
        double lastQuietFrame = -1;
        public float? DemoQuiet, DemoTimerA, DemoCount;   // selftest
        public bool? DemoRewarp;                            // selftest
        double countStart = -1;            // when the count-up began (the timer's fade-in)
        DateTime countWarp;                // the warp the count belongs to
        static double CountSecs { get { return Tune.CountUpS.V; } }
        public float TimerThin = 1.4f;          // how much of the stroke is eaten (both edges together; owner, 27.10.2026)
        void StepQuiet(DateTime now)
        {
            var warp = stats.Tracker.LastWarpTime;
            double t = Clock, dt = lastQuietFrame < 0 ? 0 : Math.Min(0.2, t - lastQuietFrame);
            lastQuietFrame = t;
            // no EVE client for NoClientAfter s (owner, 06.11.2026; one empty poll - a relog, the character select - is
            // not enough): the timer fades out as after a site and the lines sink, the graph says no client is running;
            // the warp it belonged to is not shown again when a client comes back - only the next warp pair is
            if (!NoClientNow) noClientSince = -1; else if (noClientSince < 0) noClientSince = t;
            if (ClientsGone) hiddenWarp = warp;
            bool still = warp != DateTime.MinValue && warp != hiddenWarp && now >= warp && stats.LastNpcHit < warp;   // no hit since the warp
            double down = Tune.LinesDownS.V, tin = Tune.TimerInS.V, tout = Tune.TimerOutS.V, back = Tune.LinesBackS.V;
            if (ClientsGone)
            {
                timerA = Math.Max(0, timerA - (float)(dt / tout));
                if (timerA <= 0) quiet = Math.Min(1, quiet + (float)(dt / down));
            }
            else if (still)
            {
                quiet = Math.Min(1, quiet + (float)(dt / down));                                       // lines down in 0.7 s
                if (quiet >= 1)
                {
                    if (timerA <= 0) countStart = t;
                    timerA = Math.Min(1, timerA + (float)(dt / tin));                                   // then the timer in 0.6 s
                }
            }
            else
            {
                timerA = Math.Max(0, timerA - (float)(dt / tout));                                   // out fast
                if (timerA <= 0) quiet = Math.Max(0, quiet - (float)(dt / back));                     // then the lines back
            }
            // a new warp while the timer is out (re-warps one after another): its count starts again
            if (warp != countWarp) { countWarp = warp; if (timerA > 0) countStart = t; }
            if (DemoQuiet != null) quiet = DemoQuiet.Value;
            if (DemoTimerA != null) timerA = DemoTimerA.Value;
        }
        DateTime hiddenWarp = DateTime.MinValue;   // the warp whose timer went with the clients
        double noClientSince = -1;                 // since when no client is found (Clock), -1 while there is one
        static double NoClientAfter { get { return Tune.NoClientAfterS.V; } }
        bool NoClientNow { get { return DemoNoClients ?? clients == 0; } }
        bool ClientsGone { get { return noClientSince >= 0 && Clock - noClientSince >= NoClientAfter; } }
        void PaintAnomalyTimer(Graphics g, RectangleF plot, DateTime now)
        {
            var tr = stats.Tracker;
            if (timerA <= 0 || tr.LastWarpTime == DateTime.MinValue || tr.PrevWarpTime == DateTime.MinValue) return;
            double a = timerA * timerA * (3 - 2 * timerA);
            // counts up from 00:00 to the clear time, slowing down at the end. A false re-warp (no hit on an NPC between the two
            // warps: the site was taken) is not a clear time: in red, a random time under a minute counted down to 00:00 in a
            // rush (owner, 05.11.2026; before: the re-warp's own time in real seconds). No hit and more than 2 minutes between
            // the warps: the pack was not active (a dock-up, a break, a new session) - nothing is shown, the glass stays black
            bool rewarp = DemoRewarp ?? stats.LastNpcHit < tr.PrevWarpTime;
            double secs = Math.Min(99 * 60 + 59, (tr.LastWarpTime - tr.PrevWarpTime).TotalSeconds);
            if (rewarp && secs > IdleGap && DemoRewarp == null) return;
            if (rewarp) SoundRewarp(tr.LastWarpTime);   // the red count-down is up: its sound, if it is on (SpawnSounds.cs)
            int total;
            if (rewarp)
            {
                // the start and the rush's length drawn from the warp's own time: the same for the whole re-warp, new at the next
                long seed = tr.LastWarpTime.Ticks / TimeSpan.TicksPerSecond;
                double r1 = RewarpHash(seed), r2 = RewarpHash(seed + 7919);
                int start = 1 + (int)(r1 * 59);                 // 00:01 .. 00:59
                double rush = 0.9 + r2 * 0.9;                   // 0.9 .. 1.8 s, a different pace each time
                double since = DemoCount.HasValue ? DemoCount.Value * (rush + 0.15) : countStart < 0 ? 0 : Clock - countStart;
                double p = Math.Max(0, Math.Min(1, (since - 0.15) / rush));   // a blink on the start number, then the rush
                p = 1 - Math.Pow(1 - p, 3);                     // fast at first, settling onto 00:00
                total = (int)Math.Ceiling(start * (1 - p));
            }
            else
            {
                double p = DemoCount ?? (countStart < 0 ? 1 : Math.Min(1, (Clock - countStart) / CountSecs));
                p = 1 - Math.Pow(1 - p, 3);
                total = (int)Math.Round(secs * p);
            }
            var text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
            var f = NornsFonts.Screen(U(26));
            // the digits in equal cells, so the time does not jitter as it counts
            float cell = g.MeasureString("0", f, 1000, StringFormat.GenericTypographic).Width, colon = g.MeasureString(":", f, 1000, StringFormat.GenericTypographic).Width;
            float w = 4 * cell + colon, h = f.GetHeight(g), x = plot.Left + (plot.Width - w) / 2, y = plot.Top + (plot.Height - h) / 2;
            // thinner than Orbitron's lightest (400): the glyph outlines, their edge eaten by the glass black
            using (var path = new GraphicsPath())
            {
                foreach (var ch in text)
                {
                    float cw = ch == ':' ? colon : cell;
                    float gw = g.MeasureString(ch.ToString(), f, 1000, StringFormat.GenericTypographic).Width;
                    path.AddString(ch.ToString(), f.FontFamily, (int)f.Style, f.Size, new PointF(x + (cw - gw) / 2, y + U(4) * (float)(1 - a)), StringFormat.GenericTypographic);
                    x += cw;
                }
                using (var b = new SolidBrush(Color.FromArgb((int)(a * 235), rewarp ? AlarmRed : BodyTheme.Ink))) g.FillPath(b, path);
                using (var pen = new Pen(Color.Black, U(TimerThin)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
        }

        const string SbKey = "\0smartbombs";
        static double IdleGap { get { return Tune.IdleGapS.V; } }   // s between two warps with no hit: the pack was not active (owner, 05.11.2026)
        static double RewarpHash(long n) { double t = Math.Sin(n * 12.9898 + 78.233) * 43758.5453; return t - Math.Floor(t); }
        static Color SbLineColor { get { return BodyTheme.Ink; } }   // the smartbomb line: dotted, in the pilots' white (owner, 27.10.2026)
        // a line's points on the plot, into one buffer kept for every line of every frame (drawn at once, never kept)
        readonly PointF[] curvePts = new PointF[DpsStats.N];
        PointF[] CurvePoints(float[] s, RectangleF plot, double vmax, float lift)
        {
            for (int j = 0; j < curvePts.Length; j++) curvePts[j] = new PointF(plot.Left + plot.Width * j / (DpsStats.N - 1), Math.Max(plot.Top, plot.Bottom - (float)(plot.Height * (s[j] / vmax)) * lift));
            return curvePts;
        }
        void PaintDpsOut(Graphics g, RectangleF r, DateTime now)
        {
            var label = NornsFonts.Screen(U(8.8f));
            var val = NornsFonts.Screen(U(8.8f));
            double total = stats.Now(null, true, now);
            var state = stateOut;
            var pilots = stats.Pilots;
            var target = pilots.Select(p => stats.Series(p, true, now)).ToList();
            // the anchor's smartbombs as one more line, in the accent blue (owner, 27.10.2026)
            var sbr = stats.Smartbombs(now);
            var sbLine = sbr == null ? null : stats.Series(sbr.Pilot, true, now, "Smartbomb");
            if (sbLine != null) target.Add(sbLine);
            double tMax = Math.Max(100.0, target.SelectMany(s => s).DefaultIfEmpty(0).Max()) * 1.15;
            bool snap = DemoNow != null && !DemoLive || state.VisualMax <= 0 || Potato;
            const double ease = 0.08;   // per frame at 25 fps
            state.VisualMax = snap ? tMax : state.VisualMax + (tMax - state.VisualMax) * ease;
            state.VisualTotal = snap ? total : state.VisualTotal + (total - state.VisualTotal) * ease * 2;
            for (int i = 0; i < target.Count; i++)
            {
                string key = i < pilots.Count ? pilots[i] : SbKey;
                float[] cur;
                if (snap || !state.VisualSeries.TryGetValue(key, out cur) || cur.Length != DpsStats.N) state.VisualSeries[key] = target[i].Select(v => (float)v).ToArray();
                else for (int j = 0; j < DpsStats.N; j++) cur[j] += (float)((target[i][j] - cur[j]) * ease);
            }
            if (sbLine == null) state.VisualSeries.Remove(SbKey);

            vortonFx = FormulaBadge(g, "Eff. DPS · Vorton Projector", label, r.Left, r.Top);
            Glow(g, Num(state.VisualTotal), val, BodyTheme.Ink, r.Right, r.Top, true);
            var plot = RectangleF.FromLTRB(r.Left, r.Top + U(14), r.Right, r.Bottom - U(1));
            using (var pen = new Pen(Color.FromArgb(46, BodyTheme.Ink), 1f)) g.DrawLine(pen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            StepQuiet(now);
            PaintAnomalyTimer(g, plot, now);
            PaintNoClient(g, plot, state.VisualTotal);
            float lift = 1 - quiet * quiet * (3 - 2 * quiet);   // the lines sink and fade after a warp
            var st = g.Save();
            g.SetClip(RectangleF.Inflate(plot, U(1), U(1)));
            for (int i = pilots.Count - 1; i >= 0; i--)   // pilot 1 (white) on top
            {
                float[] s;
                if (!state.VisualSeries.TryGetValue(pilots[i], out s)) continue;
                var pts = CurvePoints(s, plot, state.VisualMax, lift);
                using (var pen = new Pen(Color.FromArgb((int)(255 * lift), PilotGrey(i, pilots.Count)), U(0.8f)) { LineJoin = LineJoin.Round }) g.DrawCurve(pen, pts, 0.5f);
            }
            float[] sbs;
            if (state.VisualSeries.TryGetValue(SbKey, out sbs))
            {
                var pts = CurvePoints(sbs, plot, state.VisualMax, lift);
                // as quiet as the pilots' lines, dotted (owner, 27.10.2026: the solid blue drew too much attention)
                using (var pen = new Pen(Color.FromArgb((int)(SbLineColor.A * lift), SbLineColor), U(0.8f)) { LineJoin = LineJoin.Round, DashCap = DashCap.Round, DashPattern = new[] { 0.01f, 2.7f } })
                    g.DrawCurve(pen, pts, 0.5f);
            }
            g.Restore(st);
        }

        // no EVE client and nothing on the graph (owner, 1.5.2): the empty plot says so, two lines mid-graph, quiet,
        // smaller than the anomaly timer
        void PaintNoClient(Graphics g, RectangleF plot, double total)
        {
            if (!NoClientNow || !(ClientsGone && timerA <= 0 || total < 1)) return;   // at once with no data, else once the timer is out
            string a = L.T("No EVE client running"), b = L.T("Start EVE — The Norns finds it by itself");
            var fa = TextFont(a, U(7.5f)); var fb = TextFont(b, U(6.6f));
            float ha = fa.GetHeight(g), hb = fb.GetHeight(g), y = plot.Top + (plot.Height - ha - hb - U(2)) / 2;
            using (var ba = new SolidBrush(Color.FromArgb(150, BodyTheme.Ink))) using (var bb = new SolidBrush(Color.FromArgb(95, BodyTheme.Ink)))
            {
                g.DrawString(a, fa, ba, plot.Left + (plot.Width - g.MeasureString(a, fa, 1000, StringFormat.GenericTypographic).Width) / 2, y, StringFormat.GenericTypographic);
                g.DrawString(b, fb, bb, plot.Left + (plot.Width - g.MeasureString(b, fb, 1000, StringFormat.GenericTypographic).Width) / 2, y + ha + U(2), StringFormat.GenericTypographic);
            }
        }

        // a section title and, right of it, a badge with the Material "function" symbol: a click opens the formula window
        RectangleF vortonFx, sbFx;
        RectangleF FormulaBadge(Graphics g, string title, Font f, float x, float y)
        {
            Glow(g, title, f, Muted, x, y);
            float w = g.MeasureString(title.ToUpperInvariant(), f, 1000, StringFormat.GenericTypographic).Width;
            var r = new RectangleF(x + w + U(5), y + (f.GetHeight(g) - U(13)) / 2, U(13), U(13));   // square
            bool hover = (r.Contains(mouseAt) && hoverFx) || ShowHoverFx;
            using (var p = Round(r, 4))
            {
                if (hover) using (var b = new SolidBrush(BodyTheme.BadgeFill)) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(hover ? 160 : 89, BodyTheme.Ink), 1f)) g.DrawPath(pen, p);
            }
            var ir = RectangleF.Inflate(r, -(r.Width - U(9)) / 2, -(r.Height - U(9)) / 2);
            using (var b = new SolidBrush(hover ? BodyTheme.Ink : Muted)) MaterialIcon.DrawSymbol(g, MaterialIcon.Function, ir, b);
            return r;
        }
        Point mouseAt; bool hoverFx; int downFx;   // 1 Vorton, 2 smartbombs
        public bool ShowHoverFx;   // selftest

        // pilots from white (#F2F3F5) down to dark grey (#4E5158), in order
        static Color PilotGrey(int i, int n)
        {
            double t = n <= 1 ? 0 : (double)i / (n - 1);
            return Mix(BodyTheme.Ink, Color.FromArgb(78, 81, 88), t);
        }

        void PaintSmartbombs(Graphics g, RectangleF r, DateTime now)
        {
            var reading = stats.Smartbombs(now);
            sbFx = FormulaBadge(g, "Eff. DPS · Smartbombs", NornsFonts.Screen(U(8.8f)), r.Left, r.Top);
            Glow(g, reading != null ? Num(reading.Total) : "0", NornsFonts.Screen(U(8.8f)), BodyTheme.Ink, r.Right, r.Top, true);
            int n = reading != null ? reading.Modules : 7;
            var area = RectangleF.FromLTRB(r.Left, r.Top + U(15), r.Right, r.Bottom);
            float gap = U(4), w = (area.Width - gap * (n - 1)) / n;
            SmartbombMotion(reading, n);
            for (int k = 0; k < n; k++)
            {
                var col = new RectangleF(area.Left + k * (w + gap), area.Top, w, area.Height);
                using (var tp = Round(col, 3.5f)) using (var b = new SolidBrush(Color.FromArgb(20, BodyTheme.Ink))) g.FillPath(b, tp);
                if (reading == null) continue;
                double t = sbShown[k];
                var nb = new List<double>(); if (k > 0) nb.Add(reading.Frac[k - 1]); if (k < n - 1) nb.Add(reading.Frac[k + 1]);
                double m = nb.Count > 0 ? 0.6 * t + 0.4 * nb.Average() : t;   // a column takes part of its neighbours' colour
                var c = SbColor(m);
                float h = (float)(col.Height * Math.Max(0, Math.Min(1, t)));
                if (h >= 0.5f)
                {
                    var bar = new RectangleF(col.Left, col.Bottom - h, col.Width, h);
                    using (var gp = Round(RectangleF.Inflate(bar, U(1.5f), U(1.5f)), 5)) using (var b = new SolidBrush(Color.FromArgb((int)((0.2 + m * 0.4) * 90), c))) g.FillPath(b, gp);
                    using (var bp = Round(bar, 3.5f)) using (var b = new SolidBrush(c)) g.FillPath(b, bp);
                }
            }
        }

        // the columns' motion: each one eases to its new value (time constant SbEase) instead of jumping
        const double SbEase = 0.45;
        double[] sbShown = new double[0], sbTarget = new double[0];
        double sbLastClock = -1;
        void SmartbombMotion(DpsStats.SmartbombReading reading, int n)
        {
            if (sbShown.Length != n) { sbShown = new double[n]; sbTarget = new double[n]; sbLastClock = -1; }
            double t = Clock, dt = DemoSeconds != null || sbLastClock < 0 ? 0 : Math.Min(0.5, t - sbLastClock);
            if (Potato) dt = 1e3;   // the columns jump
            sbLastClock = t;
            for (int k = 0; k < n; k++)
            {
                double target = reading != null && k < reading.Frac.Length ? reading.Frac[k] : 0;
                if (Math.Abs(target - sbTarget[k]) > 0.005)
                {
                    if (sbTarget[k] <= 0) sbShown[k] = target;   // the very first value is shown at once
                    sbTarget[k] = target;
                }
                sbShown[k] += (target - sbShown[k]) * (1 - Math.Exp(-dt / SbEase));
            }
        }

        // selftest: a frame `seconds` after a new cycle replaced `previous` (the columns part way)
        public void DemoSmartbombChange(double[] previous, double seconds)
        {
            var reading = stats.Smartbombs(DemoNow ?? DateTime.UtcNow);
            int n = reading.Modules;
            sbShown = new double[n]; sbTarget = new double[n];
            for (int k = 0; k < n; k++)
            {
                sbTarget[k] = reading.Frac[k];
                sbShown[k] = previous[k] + (reading.Frac[k] - previous[k]) * (1 - Math.Exp(-seconds / SbEase));
            }
        }

        // light violet for a weak module -> the second accent -> deep blue at full damage (owner, 26.10.2026)
        static Color SbColor(double t)
        {
            return t < 0.5 ? Mix(BodyTheme.Accent2Hi, BodyTheme.Accent2, t * 2) : Mix(BodyTheme.Accent2, BodyTheme.Accent2Lo, (t - 0.5) * 2);
        }

        public RectangleF IskRect { get; private set; }

        // the version plate on the bottom band (owner, 28.10.2026): the box shows the app's version; while a newer one is
        // out it blinks slowly, its glow in the same accent. A click opens About
        RectangleF updateMark; bool hoverUpdate, downUpdate;
        static string PlateText { get { return AppInfo.Version; } }
        void PaintVersionPlate(Graphics g)
        {
            var box = updateMark;
            if (box.IsEmpty) return;
            Func<float, float> V = v => U(v * 1.1f);
            var f = NornsFonts.Body(V(5));
            float sp = V(0.72f), ty = box.Top + box.Height / 2 - f.GetHeight(g) / 2;
            // a newer version: the settings' accent, blinking every 2.4 s with quick edges and a held light (owner, 28.10.2026)
            double a = 1; var col = BodyTheme.Accent;   // the plate in the accent (owner, 31.10.2026)
            if (updateState == 3)
            {
                double t = DemoSeconds ?? Clock, c = 0.5 + 0.5 * Math.Cos(t * Math.PI * 2 / 2.4);
                double e = Math.Max(0, Math.Min(1, (c - 0.25) / 0.5)); e = e * e * (3 - 2 * e);
                a = 0.15 + 0.85 * e;
                SoftGlow(g, new PointF(box.Left + box.Width / 2, box.Top + box.Height / 2), box.Width * 0.7f, col, (int)(e * 60));
            }
            if (hoverUpdate || ShowHoverUpdate) using (var hb = new SolidBrush(Color.FromArgb(40, col))) g.FillRectangle(hb, box);
            using (var pen = new Pen(Color.FromArgb((int)(217 * a), col), Math.Max(1f, V(0.5f)))) g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
            using (var yb = new SolidBrush(Color.FromArgb((int)(255 * a), col))) Spaced(g, PlateText, f, yb, box.Left + V(3), ty, sp);
        }
        public bool ShowHoverUpdate;   // selftest
        RectangleF spawnChip; bool hoverSpawns, downSpawns;
        public bool ShowHoverSpawns;   // selftest

        // the heat grid's animation state: shown heat and presence per cell, and each cell's own pace and shimmer beat
        readonly float[] cellHeat = new float[260], cellLit = new float[260];
        static readonly double[] cellPace = new double[260], cellBeat = new double[260], cellPhase = new double[260];
        static DpsForm()
        {
            var rnd = new Random(11);
            for (int i = 0; i < 260; i++) { cellPace[i] = 0.03 + rnd.NextDouble() * 0.09; cellBeat[i] = 0.6 + rnd.NextDouble() * 1.4; cellPhase[i] = rnd.NextDouble() * Math.PI * 2; }
        }

        void PaintIsk(Graphics g, RectangleF r)
        {
            IskRect = r;
            double secs = DemoSeconds ?? Clock;
            var tr = stats.Tracker;
            var bf = NornsFonts.Body(U(8.5f));
            float bh = U(15), x = r.Left;
            x = Badge(g, tr.AnomalyCount + " " + L.T("anom"), bf, x, r.Top, bh, false) + U(4);
            // the rare spawns of this session (owner, 27.10.2026: the count is enough); a click opens the statistics
            float sx = x;
            x = Badge(g, stats.Spawns.Count.ToString(CultureInfo.InvariantCulture), bf, x, r.Top, bh, hoverSpawns || ShowHoverSpawns, null, null, MaterialIcon.Star) + U(4);
            spawnChip = RectangleF.FromLTRB(sx, r.Top, x - U(4), r.Top + bh);
            x = Badge(g, FormatIsk(tr.TotalSessionIsk), bf, x, r.Top, bh, false, "Σ") + U(4);   // outlined like the two before it (owner, 1.5.2)
            Glow(g, FormatIsk(tr.CurrentAnomalyIsk), NornsFonts.Screen(U(8.8f)), BodyTheme.Ink, r.Right, r.Top, true);

            if (Compact) { PaintIskRow(g, RectangleF.FromLTRB(r.Left, r.Top + bh + U(5), r.Right, r.Bottom)); return; }
            // the heat grid: every bounty tick of the anomaly (all clients), filled column by column, 10 rows
            const int Rows = GridRows, Cols = GridCols;
            var grid = RectangleF.FromLTRB(r.Left, r.Top + bh + U(5), r.Right, r.Bottom);
            float gap = U(1.5f), cw = (grid.Width - gap * (Cols - 1)) / Cols, ch = (grid.Height - gap * (Rows - 1)) / Rows, d = Math.Min(cw, ch);
            var ticks = tr.Bounties;
            int first = Math.Max(0, ticks.Count - Rows * Cols);   // more ticks than cells: the newest ones
            int count = ticks.Count - first;
            var raw = new double[count];
            var sorted = ticks.Skip(first).OrderBy(v => v).ToList(); long median = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0;
            for (int i = 0; i < count; i++) raw[i] = IskHeat(ticks[first + i]);
            var spawnDots = new List<Tuple<RectangleF, int, bool>>();   // drawn last: on top of the grid
            for (int i = 0; i < Rows * Cols; i++)
            {
                int col = i / Rows, row = i % Rows;
                float cx = grid.Left + col * (cw + gap) + cw / 2, cy = grid.Top + row * (ch + gap) + ch / 2;
                var cell = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                // target: lit (presence 1) at its heat, or an empty dot (presence 0)
                double target = 0, presence = i < count ? 1 : 0;
                if (i < count)
                {
                    // a cell takes 40 % of its 8 neighbours' heat (the nearer ones twice as much as the diagonal ones)
                    double sum = 0, wsum = 0;
                    for (int dc = -1; dc <= 1; dc++)
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            if (dc == 0 && dr == 0) continue;
                            int nr = row + dr, nc = col + dc, ni = nc * Rows + nr;
                            if (nr < 0 || nr >= Rows || nc < 0 || ni >= count) continue;
                            double kw = dc != 0 && dr != 0 ? Tune.IskDiagonalWeight.V : 1;
                            sum += raw[ni] * kw; wsum += kw;
                        }
                    double share = Tune.IskNeighbourShare.V;
                    target = wsum > 0 ? (1 - share) * raw[i] + share * sum / wsum : raw[i];
                    // a slow shimmer, each cell on its own beat
                    if (!Potato) target *= 0.9 + 0.1 * Math.Sin(secs * cellBeat[i] + cellPhase[i]);
                }
                // every cell fades towards its target at its own pace: new ticks appear and a reset clears the grid
                // unevenly, not all at once (snapped in self-tests)
                // a spawn's own tick (at least 4x the site's median: its bounty, not the small ships dying with it) is not
                // faded in: it is there at once, in its colour, over the grid (owner, 31.10.2026)
                int kind = i < count && first + i < tr.BountyTimes.Count && ticks[first + i] >= Tune.IskSpawnTickX.V * median ? stats.KindNear(tr.BountyTimes[first + i]) : 0;
                if (DemoNow != null && !DemoLive || Potato || kind != 0) { cellHeat[i] = (float)target; cellLit[i] = (float)presence; }
                else { cellHeat[i] += (float)((target - cellHeat[i]) * cellPace[i]); cellLit[i] += (float)((presence - cellLit[i]) * cellPace[i]); }
                double t = cellHeat[i], lit = cellLit[i];
                if (kind != 0) { spawnDots.Add(Tuple.Create(cell, kind, i == count - 1)); continue; }
                if (lit < 0.999) using (var b = new SolidBrush(Color.FromArgb((int)(89 * (1 - lit)), 30, 32, 20))) g.FillEllipse(b, cell);
                if (lit < 0.01) continue;
                var c = HeatColor(t);
                bool newest = i == count - 1;
                SoftGlow(g, new PointF(cx, cy), d / 2 + U(3 + (float)t * 7), c, (int)(t * t * 255 * lit * 0.3));
                using (var b = new SolidBrush(Color.FromArgb((int)((0.6 + t * 0.4) * 255 * lit), c))) g.FillEllipse(b, cell);
                if (!Potato) using (var lg = new LinearGradientBrush(cell, Color.FromArgb((int)(56 * lit), 255, 255, 255), Color.FromArgb((int)(71 * lit), 0, 0, 0), 90f)) g.FillEllipse(lg, cell);
                if (newest) using (var pen = new Pen(BodyTheme.Ink, Math.Max(1f, U(0.5f)))) g.DrawEllipse(pen, cell);
            }
            // the spawns on grid without their bounty yet: in the cells after the last tick (the last cells when it is full)
            var pending = PendingSpawns();
            for (int j = 0; j < pending.Count; j++)
            {
                int i = Math.Min(Rows * Cols - pending.Count + j, count + j), col = i / Rows, row = i % Rows;
                float cx = grid.Left + col * (cw + gap) + cw / 2, cy = grid.Top + row * (ch + gap) + ch / 2;
                spawnDots.Add(Tuple.Create(new RectangleF(cx - d / 2, cy - d / 2, d, d), pending[j], false));
            }
            foreach (var sd in spawnDots) PaintSpawnDot(g, sd.Item1, sd.Item2, sd.Item3, secs);
        }

        // compact: the grid folded into one row - each dot is one column of the full grid (10 ticks), at their average
        // ISK. A column with a commander's or a titan's tick takes its colour outright, full and a little larger, drawn
        // over its neighbours (owner, 28.10.2026)
        const int GridRows = 10, GridCols = 26;
        // a tick's heat 0..1 on the log scale between the coldest and the hottest tick (Tune: ISK grid)
        static double IskHeat(double isk)
        {
            double lo = Math.Log(Tune.IskHeatMin.V), hi = Math.Log(Math.Max(Tune.IskHeatMin.V * 1.01, Tune.IskHeatMax.V));
            return Math.Max(0, Math.Min(1, (Math.Log(Math.Max(1, isk)) - lo) / (hi - lo)));
        }
        void PaintIskRow(Graphics g, RectangleF r)
        {
            const int Rows = GridRows, Cols = GridCols;
            var tr = stats.Tracker; var ticks = tr.Bounties;
            float gap = U(1.5f), cw = (r.Width - gap * (Cols - 1)) / Cols, d = Math.Min(cw, r.Height);
            int first = Math.Max(0, ticks.Count - Rows * Cols), count = ticks.Count - first;
            var sorted = ticks.Skip(first).OrderBy(v => v).ToList(); long median = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0;
            var marked = new List<Tuple<RectangleF, int, bool>>();   // drawn last: on top
            for (int col = 0; col < Cols; col++)
            {
                float cx = r.Left + col * (cw + gap) + cw / 2, cy = r.Top + r.Height / 2;
                var cell = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                int a = col * Rows, b = Math.Min(count, a + Rows);
                if (a >= count) { using (var e = new SolidBrush(Color.FromArgb(89, 30, 32, 20))) g.FillEllipse(e, cell); continue; }
                double avg = 0; int kind = 0;
                for (int i = a; i < b; i++)
                {
                    avg += ticks[first + i];
                    if (first + i < tr.BountyTimes.Count && ticks[first + i] >= Tune.IskSpawnTickX.V * median) { int k = stats.KindNear(tr.BountyTimes[first + i]); if (DpsStats.Rank(k) > DpsStats.Rank(kind)) kind = k; }
                }
                avg /= b - a;
                double t = IskHeat(avg);
                if (kind != 0) { marked.Add(Tuple.Create(cell, kind, b == count)); continue; }
                var c = HeatColor(t);
                SoftGlow(g, new PointF(cx, cy), d / 2 + U(3 + (float)t * 7), c, (int)(t * t * 255 * 0.3));
                using (var br = new SolidBrush(Color.FromArgb((int)((0.6 + t * 0.4) * 255), c))) g.FillEllipse(br, cell);
                if (!Potato) using (var lg = new LinearGradientBrush(cell, Color.FromArgb(56, 255, 255, 255), Color.FromArgb(71, 0, 0, 0), 90f)) g.FillEllipse(lg, cell);
                if (b == count) using (var pen = new Pen(BodyTheme.Ink, Math.Max(1f, U(0.5f)))) g.DrawEllipse(pen, cell);
            }
            var pending = PendingSpawns();
            int next = (count + Rows - 1) / Rows;   // the first column without a tick
            for (int j = 0; j < pending.Count; j++)
            {
                int col = Math.Min(Cols - pending.Count + j, next + j);
                float cx = r.Left + col * (cw + gap) + cw / 2, cy = r.Top + r.Height / 2;
                marked.Add(Tuple.Create(new RectangleF(cx - d / 2, cy - d / 2, d, d), pending[j], false));
            }
            double secs = DemoSeconds ?? Clock;
            foreach (var m in marked) PaintSpawnDot(g, m.Item1, m.Item2, m.Item3, secs);
        }

        // the accent as a scale: almost black -> saturated acid yellow
        // a rare spawn's colour on the grid: a faction NPC or commander in the second accent, a titan in the alarm red,
        // a pirate dreadnought in orange (the hull's yellow would sink into the grid's yellow)
        static Color SpawnColor(int kind) { return kind == 2 ? AlarmRed : kind == 3 ? BodyTheme.Dread : BodyTheme.Faction; }

        // the spawns on grid now that have no bounty tick yet (owner, 31.10.2026: shown as soon as they are seen, on top
        // of everything): hit in the last 90 s, no tick of their kind since they came; at most 3, the highest kind first
        List<int> PendingSpawns()
        {
            var now = DemoNow ?? DateTime.UtcNow;
            var tr = stats.Tracker;
            var list = new List<DpsStats.Sighting>();
            foreach (var sg in stats.Sightings)
            {
                if ((now - sg.Last).TotalSeconds > Tune.IskPendingS.V) continue;
                bool paid = false;
                for (int k = tr.BountyTimes.Count - 1; k >= 0 && tr.BountyTimes[k] >= sg.First.AddSeconds(-Tune.KindNearBeforeS.V); k--)
                    if (stats.KindNear(tr.BountyTimes[k]) == sg.Kind) { paid = true; break; }
                if (!paid) list.Add(sg);
            }
            return list.OrderByDescending(x => DpsStats.Rank(x.Kind)).ThenBy(x => x.First).Take(Tune.IskPendingMax.I).Select(x => x.Kind).ToList();
        }

        // one spawn's dot, drawn over the grid: full colour, a little larger, a strong glow that breathes (still in Potato)
        void PaintSpawnDot(Graphics g, RectangleF cell, int kind, bool ring, double secs)
        {
            var c = SpawnColor(kind);
            var mc = RectangleF.Inflate(cell, cell.Width * 0.15f, cell.Height * 0.15f);
            double beat = Potato ? 1 : 0.75 + 0.25 * Math.Sin(secs * 5.0);
            SoftGlow(g, new PointF(mc.X + mc.Width / 2, mc.Y + mc.Height / 2), mc.Width / 2 + U(9), c, (int)(130 * beat));
            using (var br = new SolidBrush(c)) g.FillEllipse(br, mc);
            if (!Potato) using (var lg = new LinearGradientBrush(mc, Color.FromArgb(56, 255, 255, 255), Color.FromArgb(71, 0, 0, 0), 90f)) g.FillEllipse(lg, mc);
            if (ring) using (var pen = new Pen(BodyTheme.Ink, Math.Max(1f, U(0.5f)))) g.DrawEllipse(pen, mc);
        }

        static Color HeatColor(double t)
        {
            var stops = BodyTheme.HeatStops;
            double x = Math.Max(0, Math.Min(0.999, t)) * (stops.Length - 1);
            int j = (int)x;
            return Mix(stops[j], stops[j + 1], x - j);
        }

        // NPC factions in the colours of their ships and emblems (no official palette exists): Guristas yellow-black,
        // Blood Raiders crimson, Angels rust red, Serpentis green, Sansha jade, Sleepers cold blue, ...
        static Color FactionColor(string f)
        {
            switch (f)
            {
                case "Serpentis": return Color.FromArgb(127, 178, 65);
                case "Guristas": return Color.FromArgb(226, 182, 48);
                case "Angel Cartel": return Color.FromArgb(181, 64, 47);
                case "Blood Raiders": return Color.FromArgb(163, 22, 33);
                case "Sansha": return Color.FromArgb(63, 160, 106);
                case "Rogue Drones": return Color.FromArgb(138, 154, 123);
                case "Sleepers": return Color.FromArgb(90, 169, 200);
                case "Drifters": return Color.FromArgb(62, 143, 176);
                case "Triglavian": return Color.FromArgb(208, 38, 42);
                case "Amarr": return Color.FromArgb(212, 167, 44);
                case "Caldari": return Color.FromArgb(62, 124, 192);
                case "Gallente": return Color.FromArgb(62, 158, 107);
                case "Minmatar": return Color.FromArgb(176, 74, 50);
                case "CONCORD": return Color.FromArgb(58, 123, 213);
                case "Mordu": return Color.FromArgb(111, 125, 140);
                default: return BodyTheme.BadgeFill;
            }
        }

        // prefix: a symbol Orbitron has no glyph for (Σ), drawn in Segoe UI before the text
        // icon: a Material icon in place of the prefix
        float Badge(Graphics g, string text, Font f, float x, float y, float h, bool filled, string prefix = null, Color? fill = null, string icon = null)
        {
            text = text.ToUpperInvariant();
            var sf = StringFormat.GenericTypographic;
            var pf = prefix != null ? new Font("Segoe UI Semibold", f.Size, GraphicsUnit.Pixel) : null;
            try
            {
                float pw = pf != null ? g.MeasureString(prefix, pf, 1000, sf).Width + U(2.5f) : icon != null ? U(9) + U(2.5f) : 0;
                var sz = g.MeasureString(text, f, 1000, sf);
                var r = new RectangleF(x, y, pw + sz.Width + U(9), h);
                using (var p = Round(r, 4))
                {
                    if (filled) using (var b = new SolidBrush(fill ?? BodyTheme.BadgeFill)) g.FillPath(b, p);
                    else using (var pen = new Pen(Color.FromArgb(89, BodyTheme.Ink), 1f)) g.DrawPath(pen, p);
                }
                if (pf != null) using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(prefix, pf, b, r.Left + U(4.5f), r.Top + (h - pf.GetHeight(g)) / 2, sf);
                if (icon != null) using (var b = new SolidBrush(BodyTheme.Ink)) MaterialIcon.Draw(g, icon, new RectangleF(r.Left + U(4), r.Top + (h - U(9)) / 2, U(9), U(9)), b);
                // dark text on a light faction colour, white otherwise
                var ink = fill != null && (fill.Value.R * 0.299 + fill.Value.G * 0.587 + fill.Value.B * 0.114) > 150 ? Color.FromArgb(16, 17, 20) : BodyTheme.Ink;
                Glow(g, text, f, ink, r.Left + U(4.5f) + pw, r.Top + (h - f.GetHeight(g)) / 2 + U(0.5f));
                return r.Right;
            }
            finally { if (pf != null) pf.Dispose(); }
        }

        protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); tip.Dispose(); if (shell != null) shell.Dispose(); if (frame != null) frame.Dispose(); if (fleet != null) fleet.Dispose(); StopTray(); } base.Dispose(disposing); }

        // ================= self-test =================

        // --selftest-dps <dir>: the parser on sample log lines, the smartbomb module count, and the window drawn with
        // made-up combat for 3, 5 and 8 pilots plus its states
        // self-test: the body in compact or full mode, resized and its shell redrawn
        static void TestCompact(DpsForm f, bool on) { Compact = on; f.SnapMode(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight); if (f.shell != null) { f.shell.Dispose(); f.shell = null; } }

        public static void SelfTest(string dir)
        {
            SelfTesting = true;
            Directory.CreateDirectory(dir);
            EyeComfort = false; HullSaturation = 50; HullBrightness = 50; FactionSound = false; ApplyTheme();   // the shipped colours, not this PC's choice
            var sb = new StringBuilder();
            var samples = new[]
            {
                "[ 2026.10.24 14:46:35 ] (combat) <color=0xff00ffff><b>1234</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Sleepless Warden</b><font size=10><color=0x77ffffff> - Ultratidal Entropic Disintegrator II - Hits",
                "[ 2026.10.24 14:46:36 ] (combat) <color=0xffcc0000><b>345</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Emergent Warden</b><font size=10><color=0x77ffffff> - Smashes",
                "[ 2026.10.24 14:46:37 ] (combat) <color=0xff00ffff><b>88</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Awakened Warden</b><font size=10><color=0x77ffffff> - Quad 800mm Repeating Cannon II - Glances Off",
                "[ 2026.10.24 14:46:38 ] (combat) Your group of Quad 800mm Repeating Cannon II misses Awakened Warden completely - Quad 800mm Repeating Cannon II",
                "[ 2026.10.24 14:46:39 ] (combat) Sleepless Sentinel misses you completely",
                "[ 2026.10.24 14:46:40 ] (notify) Your Siege Module II is now active",
                "[ 2026.10.26 09:12:00 ] (combat) <color=0xff00ffff><b>13295</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Pilot-5[DEMO](Nestor)</b><font size=10><color=0x77ffffff> - Large Vorton Projector II - Penetrates",
                "[ 2026.10.26 09:12:00 ] (combat) <color=0xff00ffff><b>13159</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Core Grand Admiral</b><font size=10><color=0x77ffffff> - Large Vorton Projector II - Hits",
                "[ 2026.10.26 09:12:05 ] (combat) <color=0xff00ffff><b>224</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Core Lord Admiral</b><font size=10><color=0x77ffffff> - Caldari Navy Large Graviton Smartbomb - Hits",
                "[ 2026.10.26 09:12:05 ] (combat) <color=0xffcc0000><b>224</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Pilot-5[DEMO](Nestor)</b><font size=10><color=0x77ffffff> - Caldari Navy Large Graviton Smartbomb - Hits",
                "[ 2026.10.26 09:12:06 ] (combat) <color=0xffcc0000><b>580</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Core Grand Admiral</b><font size=10><color=0x77ffffff> - Smashes",
            };
            foreach (var l in samples)
            {
                var e = GameLogParser.Parse(l, "Pilot-1");
                if (e == null) { sb.AppendLine("- (not damage)"); continue; }
                bool isFriendly = DpsStats.IsPlayerOrFriendly(e.Other);
                string faction = DpsStats.IdentifyFaction(e.Other);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} [{3}] weapon:'{4}' faction:{5} -> friendly:{6} kept_in_thundpack:{7}",
                    e.T.ToString("HH:mm:ss"), e.Out ? "out" : "in", e.Amount, e.Quality, e.Weapon, faction ?? "none", isFriendly, !isFriendly));
            }

            var now = new DateTime(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
            var q = new[] { "Hits", "Smashes", "Penetrates", "Glances Off", "Misses" };
            Func<string[], List<DmgEvent>> makeDemo = pls =>
            {
                var rnd = new Random(7); var list = new List<DmgEvent>();
                for (int sec = 60; sec >= 0; sec--)
                    for (int i = 0; i < pls.Length; i++)
                    {
                        double ramp = 1 - sec / 90.0;
                        if (rnd.NextDouble() < 0.8)
                        {
                            var kq = q[rnd.Next(q.Length - (i == 2 ? 0 : 1))];
                            list.Add(new DmgEvent { T = now.AddSeconds(-sec), Pilot = pls[i], Out = true, Quality = kq, Other = "Sleepless Warden", Weapon = "Large Vorton Projector II", Amount = kq == "Misses" ? 0 : (2200 + 900 * (i % 3)) * ramp * (0.7 + rnd.NextDouble() * 0.6) });
                        }
                    }
                return list;
            };

            // smartbombs as in a real log (7 x Caldari Navy Large Graviton): every 9 s, 7 hits per NPC in range;
            // the last cycle loses NPCs halfway (modules 4-7 hit fewer of them)
            Func<string, List<DmgEvent>> makeSmartbombs = pilot =>
            {
                var list = new List<DmgEvent>();
                var npcs = new[] { "Core Grand Admiral", "Corelatis High Captain", "Corelatis High Captain", "Corelatis Captain Sentry", "Core Grand Admiral", "Core Grand Admiral" };
                for (int c = 5; c >= 0; c--)
                {
                    var t = now.AddSeconds(-c * 9 - 1);
                    for (int m = 0; m < 7; m++)
                        for (int i = 0; i < npcs.Length; i++)
                        {
                            if (c == 0 && m >= 3 && i >= 2 + (m - 3) / 2) continue;
                            list.Add(new DmgEvent { T = t, Pilot = pilot, Out = true, Amount = npcs[i].StartsWith("Core Grand") ? 195 : 263, Other = npcs[i], Quality = "Hits", Weapon = "Caldari Navy Large Graviton Smartbomb" });
                        }
                }
                // friendly fire on the fleet is not counted
                list.Add(new DmgEvent { T = now.AddSeconds(-1), Pilot = pilot, Out = true, Amount = 224, Other = "Pilot-1[DEMO](Thunderchild)", Quality = "Hits", Weapon = "Caldari Navy Large Graviton Smartbomb" });
                return list;
            };
            // the bounty ticks of one real anomaly (all clients, in time order)
            long[] realTicks = { 27000, 27000, 27000, 27000, 27000, 27750, 27750, 27750, 27750, 27750, 27750, 27750, 27750, 27750, 27750, 29250, 29250, 29250, 29250, 29250, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 5175, 5175, 5175, 5175, 5175, 5400, 5400, 5400, 5400, 5400, 5400, 5400, 5400, 5400, 5400, 5625, 5625, 5625, 5625, 5625, 240000, 240000, 240000, 240000, 240000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 3600, 3600, 3600, 3600, 3600, 4050, 4050, 4050, 4050, 4050, 4050, 4050, 4050, 4050, 4050, 4275, 4275, 4275, 4275, 4275, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 4500, 4500, 4500, 4500, 4500, 4500, 4500, 4500, 4500, 4500, 4725, 4725, 4725, 4725, 4725, 4725, 4725, 4725, 4725, 4725, 240000, 240000, 240000, 240000, 240000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 42750, 42750, 42750, 42750, 42750, 42750, 42750, 42750, 42750, 42750, 45000, 45000, 45000, 45000, 45000, 47250, 47250, 47250, 47250, 47250, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 27750, 27750, 27750, 27750, 27750, 30750, 30750, 30750, 30750, 30750, 27000, 27000, 27000, 27000, 27000, 27750, 27750, 27750, 27750, 27750, 29250, 29250, 29250, 29250, 29250, 27750, 27750, 27750, 27750, 27750, 30750, 30750, 30750, 30750, 30750, 27750, 27750, 27750, 27750, 27750, 240000, 240000, 240000, 240000, 240000, 260000, 260000, 260000, 260000, 260000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 240000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000, 260000 };

            Action<DpsForm, int> fill = (f, nTicks) =>
            {
                f.Stats.Tracker.ResetAll();
                f.Stats.Tracker.AnomalyCount = 1;
                long sum = 0;
                for (int i = 0; i < nTicks; i++) { f.Stats.Tracker.Bounties.Add(realTicks[i]); f.Stats.Tracker.BountyTimes.Add(now.AddSeconds(-4 * (nTicks - i))); sum += realTicks[i]; }
                f.Stats.Tracker.CurrentAnomalyIsk = sum;
                f.Stats.Tracker.TotalSessionIsk = 951781750;
            };
            Action<DpsForm, string> save = (f, name) => { using (var b = f.Draw()) b.Save(Path.Combine(dir, name), ImageFormat.Png); };

            var pilots3 = new[] { "Pilot-1", "Pilot-2", "Pilot-3" };
            var pilots5 = new[] { "Pilot-1", "Pilot-2", "Pilot-3", "Pilot-4", "Pilot-5" };
            var pilots8 = new[] { "Pilot-1", "Pilot-2", "Pilot-3", "Pilot-4", "Pilot-5", "Pilot-6", "Pilot-7", "Pilot-8" };

            // 1) 5 pilots in a site: smartbombs, the whole anomaly's ticks, the lamp lit, the animation running
            using (var f = new DpsForm(pilots5, () => null, true) { DemoNow = now, DemoSeconds = 1.3, DemoFollowing = true })
            {
                f.AddDemo(makeDemo(pilots5)); f.AddDemo(makeSmartbombs("Pilot-5"));
                fill(f, realTicks.Length);
                f.Stats.Spawns.Add(Tuple.Create(now.AddMinutes(-62), "Shadow Serpentis Vice Admiral"));
                f.Stats.Spawns.Add(Tuple.Create(now.AddMinutes(-24), "Shadow Serpentis Flotilla Admiral"));
                save(f, "dps_window.png");
                TuneWindow.SelfTest(f, dir, now, sb);
                TuneWarnWindow.SelfTest(f, dir);   // the warning before Tuning (TuneWarn.cs)   // the Tuning window and its Inspector (TuneWindow.cs)
                // the palette (Palette.cs): the window in every accent, the hull at 0 / 100 %; then back to the shipped colours
                foreach (var ec in new[] { false, true }) { EyeComfort = ec; f.ThemeChanged(); save(f, ec ? "palette_eye_comfort.png" : "palette_shipped.png"); }
                EyeComfort = false;
                foreach (var hs in new[] { 0, 100 }) { HullSaturation = hs; f.ThemeChanged(); save(f, "palette_hull_" + hs + ".png"); }
                HullSaturation = 50;
                foreach (var hb in new[] { 0, 100 }) { HullBrightness = hb; f.ThemeChanged(); save(f, "palette_bright_" + hb + ".png"); }
                HullBrightness = 50; f.ThemeChanged();
                f.ShowHoverSpawns = true; save(f, "dps_spawns_hover.png"); f.ShowHoverSpawns = false;
                // the version plate as it is, then blinking for a newer version (bright, dim, under the mouse); the General
                // switch; About with the download key
                save(f, "dps_version_plate.png");
                Potato = true; if (f.shell != null) { f.shell.Dispose(); f.shell = null; }
                save(f, "dps_potato.png");
                f.DemoSettings(true, null, false, "general"); save(f, "dps_potato_general.png"); f.DemoSettings(false, null, false);
                Potato = false; if (f.shell != null) { f.shell.Dispose(); f.shell = null; }
                TestCompact(f, true);
                save(f, "dps_compact.png");
                f.ShowHoverMode = true; save(f, "dps_compact_hover_mode.png"); f.ShowHoverMode = false;
                f.DemoSettings(true, null, false, "general"); save(f, "dps_compact_general.png"); f.DemoSettings(false, null, false);
                {
                    // hull B (owner, 30.11.2026): the height, the square keys on one centre line with the mini display
                    // the Standard body: the owner's saved mode may be PvP, whose height follows its content
                    bool keepPvpB = Pvp; Pvp = false; f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                    var hb = Path.Combine(dir, "dps_compact_hull_b.txt");
                    var ck = f.CloseRect; var dr = f.DamageRect;
                    File.WriteAllText(hb, "height " + f.Height + " = " + (int)Math.Round(f.U(CompactH)) + ": " + (f.Height == (int)Math.Round(f.U(CompactH)) ? "PASS" : "FAIL") + "\r\n");
                    File.AppendAllText(hb, "keys square: " + (Math.Abs(ck.Width - ck.Height) < 0.01f ? "PASS" : "FAIL") + "\r\n");
                    File.AppendAllText(hb, "one centre line (keys, mini display): " + (Math.Abs((ck.Top + ck.Height / 2) - (dr.Top + dr.Height / 2)) < f.U(0.5f) ? "PASS" : "FAIL") + "\r\n");
                    File.AppendAllText(hb, "8 px from the mini display to the first key: " + (Math.Abs(f.MinRect.Left - dr.Right - f.U(8)) < f.U(0.1f) ? "PASS" : "FAIL") + "\r\n");
                    Pvp = keepPvpB; f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                }
                // the switch as a frame strip: Extended -> Compact (top row) and back (bottom row), at 0, 25, 50, 75, 100 %
                {
                    var frames = new List<Bitmap>();
                    foreach (bool toCompact in new[] { true, false })
                        foreach (float k in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                        {
                            Compact = toCompact; DemoModeP = toCompact ? k : 1 - k;
                            f.StepMode(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                            frames.Add(f.Draw());
                        }
                    DemoModeP = null;
                    int fw = frames[0].Width, fh = frames.Max(b => b.Height), gap = 12;
                    using (var strip = new Bitmap(5 * fw + 6 * gap, 2 * fh + 3 * gap, PixelFormat.Format32bppArgb))
                    {
                        using (var sg = Graphics.FromImage(strip))
                        {
                            sg.Clear(Color.FromArgb(40, 42, 46));
                            for (int i = 0; i < frames.Count; i++) sg.DrawImageUnscaled(frames[i], gap + (i % 5) * (fw + gap), gap + (i / 5) * (fh + gap));
                        }
                        strip.Save(Path.Combine(dir, "dps_compact_switch_strip.png"), ImageFormat.Png);
                    }
                    foreach (var b in frames) b.Dispose();
                    Compact = true; f.SnapMode(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                    // no NPC on grid: NO NPC in the mini display
                    var keepFaction = f.Stats.DetectedFaction; f.Stats.DetectedFaction = null; save(f, "dps_compact_no_npc.png"); f.Stats.DetectedFaction = keepFaction;
                }
                TestCompact(f, false);
                // the mode key (owner, 29.11.2026): on where Compact changes the view, off (dim, no click) over the settings
                {
                    var mk = Path.Combine(dir, "dps_mode_key.txt");
                    bool keepPvpMode = Pvp; Pvp = false; f.Size = new Size(f.DesiredWidth, f.DesiredHeight);   // the owner's saved mode may be PvP
                    File.WriteAllText(mk, "main window, the modules: " + (f.ModeUsable ? "on PASS" : "off FAIL") + "\r\n");
                    f.ShowHoverMode = true; save(f, "dps_mode_key_on_hover.png");
                    f.DemoSettings(true, null, false, "general");
                    File.AppendAllText(mk, "settings open: " + (!f.ModeUsable ? "off PASS" : "on FAIL") + "\r\n");
                    save(f, "dps_mode_key_off_settings.png");
                    f.DemoSettings(false, null, false); f.ShowHoverMode = false; Pvp = keepPvpMode; f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                }
                f.DemoUpdate("1.6.0");
                var keepSecs = f.DemoSeconds;
                f.DemoSeconds = 0; save(f, "dps_version_plate_new_bright.png");
                f.DemoSeconds = 1.2; save(f, "dps_version_plate_new_dim.png");
                f.ShowHoverUpdate = true; save(f, "dps_version_plate_hover.png"); f.ShowHoverUpdate = false;
                var pd = Path.Combine(dir, "plate_frames"); Directory.CreateDirectory(pd);
                var band = Rectangle.Intersect(Rectangle.Round(RectangleF.FromLTRB(f.Width * 0.5f, f.BandRect.Top - f.U(4), f.Width, f.BandRect.Bottom + f.U(4))), new Rectangle(0, 0, f.Width, f.Height));
                for (int i = 0; i < 60; i++) { f.DemoSeconds = i * 0.08; using (var fr = f.Draw()) using (var c = fr.Clone(band, fr.PixelFormat)) c.Save(Path.Combine(pd, i.ToString("00") + ".png"), ImageFormat.Png); }
                f.DemoSeconds = keepSecs;
                f.DemoSettings(true, null, false, "general"); save(f, "dps_update_general.png");
                f.DemoSettings(true, null, false, "about"); save(f, "dps_update_about.png");
                f.DemoUpdateState(6, 42); save(f, "dps_update_downloading.png");
                f.DemoUpdateState(7); save(f, "dps_update_failed.png");
                f.DemoUpdateState(3);
                f.DemoSettings(false, null, false);
                var r = f.Stats.Smartbombs(now);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "smartbombs: pilot {0}, modules {1}, total {2:0} DPS, per module {3}",
                    r.Pilot, r.Modules, r.Total, string.Join(" ", r.Dps.Select(v => v.ToString("0", CultureInfo.InvariantCulture)))));
                if (r.Modules != 7) throw new Exception("Expected 7 smartbombs, got " + r.Modules);
                // the animation moves; hovers; the glass lit by the mouse
                f.DemoSeconds = 2.9; save(f, "dps_power_frame2.png"); f.DemoSeconds = 1.3;
                f.ShowHoverName = true; save(f, "dps_hover_name.png"); f.ShowHoverName = false;
                // the key pointer's loop: 12 frames at 4x on a dark strip, the time under each
                {
                    const int n = 12; float z = 4;
                    int cw = (int)(32 * z);
                    using (var strip = new Bitmap(cw * n, cw + 24, PixelFormat.Format32bppArgb))
                    using (var sg = Graphics.FromImage(strip))
                    using (var tf = new Font("Segoe UI", 11, GraphicsUnit.Pixel))
                    {
                        sg.Clear(Color.FromArgb(38, 40, 46)); sg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                        for (int i = 0; i < n; i++)
                        {
                            double ft = (double)i / n;
                            using (var fr = Glass.PulseFrame(ft, BodyTheme.Pointer, BodyTheme.PointerOutline, z)) sg.DrawImageUnscaled(fr, i * cw, 0);
                            sg.DrawString((int)Math.Round(ft * Glass.PulseLoop * 1000) + " ms", tf, Brushes.Gainsboro, i * cw + 6, cw + 4);
                        }
                        strip.Save(Path.Combine(dir, "cursor_pulse_storyboard.png"), ImageFormat.Png);
                    }
                }
                // the settings in place of the meter: as opened, a language row under the mouse, after a reset
                f.DemoSettings(true, null, false); save(f, "dps_settings.png");
                FactionSound = true; RewarpSound = true; f.DemoSettings(true, "rewarpsound", false); save(f, "palette_settings_general_sound.png"); FactionSound = false; RewarpSound = false;
                // Settings -> Modes: standard, then competition with the owner's runner (29.10.2026)
                {
                    bool keepC = Competition; var keepR = RunnerResists; double keepRep = RunnerRepair; var keepS = VortonShot;
                    Competition = false; f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_standard.png");
                    Competition = true; RunnerResists = new double[] { 87, 60, 87, 50 }; RunnerRepair = 74.7; VortonShot = new double[] { 1801, 1789 };
                    f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_competition.png");
                    f.focusField = "repair"; save(f, "dps_settings_modes_typing.png");
                    f.focusField = "res1"; f.editText = "60"; f.DemoFieldError("res1"); save(f, "dps_settings_modes_error.png"); f.errField = null; f.focusField = null; f.editText = null;
                    f.hotSpot = "help:runner"; save(f, "dps_settings_modes_help_hover.png"); f.hotSpot = null;
                    using (var mb = f.Draw())
                    {
                        FormulaWindow.SaveDemo(mb, HelpRunner, 1, Path.Combine(dir, "dps_settings_modes_help_runner.png"));
                        FormulaWindow.SaveDemo(mb, HelpRunner, 1, Path.Combine(dir, "dps_settings_modes_help_scrolled.png"), 150 * Theme.K * UiScale);
                    }
                    Competition = keepC; RunnerResists = keepR; RunnerRepair = keepRep; VortonShot = keepS;
                }
                // Settings -> Carousel (EveO.cs): off; on with Ctrl+2 forward; setting the previous key; a key another program holds
                {
                    bool keepF = FleetOn, keepP = FleetPreview; FleetPreview = true;
                    f.DemoClients = Enumerable.Range(1, 7).Select(i => "Pilot-" + i).ToList();
                    f.DemoOpen = new HashSet<string>(f.DemoClients.Where(n => n != "Pilot-6"));
                    f.DemoKeys = new Dictionary<string, string[]> { { "fleet_next", new[] { "Control+2" } }, { "fleet_prev", new string[0] } };
                    FleetOn = false; f.DemoSettings(true, null, false, "eveo"); save(f, "dps_settings_eveo_off.png");
                    FleetOn = true; f.DemoSettings(true, null, false, "eveo"); save(f, "dps_settings_eveo.png");
                    // every tab can be clicked from Carousel, the hotkey warning shown (owner, 31.10.2026: Data could not)
                    foreach (var pg in Pages)
                    {
                        var ts = f.spots.FirstOrDefault(s => s.Item1 == "page:" + pg[0]);
                        var at = ts == null ? Point.Empty : new Point((int)(ts.Item2.Left + ts.Item2.Width / 2), (int)(ts.Item2.Top + ts.Item2.Height / 2));
                        sb.AppendLine("carousel: tab " + pg[0] + (ts != null && f.SpotAt(at) == ts.Item1 ? " clickable" : " NOT clickable"));
                    }
                    FleetPreview = false; save(f, "dps_settings_eveo_nopreview.png"); FleetPreview = true;
                    f.keyCapture = "fleet_prev"; save(f, "dps_settings_eveo_capture.png"); f.keyCapture = null;
                    f.DemoKeys["fleet_prev"] = new[] { "2" }; f.DemoKeyState = new Dictionary<string, string> { { "fleet_prev", "taken" } };
                    save(f, "dps_settings_eveo_taken.png");
                    f.DemoKeyState = null; f.DemoKeys["fleet_prev"] = new string[0];
                    // the clients' table: scrolled to its end, then Pilot-2 dragged down two rows
                    bool keepM = Fleet.MinimizeOthers; var keepK = Fleet.KeepOpen.ToList();
                    Fleet.MinimizeOthers = true; Fleet.KeepOpen.Clear(); Fleet.KeepOpen.Add("Pilot-1");
                    f.DemoSettings(true, null, false, "eveo"); save(f, "dps_settings_eveo_minimize.png");
                    f.eveoScroll = 1000;
                    using (f.Draw()) { }   // the first frame finds how far the page goes
                    save(f, "dps_settings_eveo_scrolled.png");
                    f.dragRow = 1; f.dragY0 = 0; f.dragDy = f.U(16) * 2.3f; save(f, "dps_settings_eveo_drag.png");
                    f.dragRow = -1; f.eveoScroll = 0;
                    Fleet.MinimizeOthers = keepM; Fleet.KeepOpen.Clear(); foreach (var k in keepK) Fleet.KeepOpen.Add(k);
                    f.DemoClients = null; f.DemoOpen = null; f.DemoKeys = null; FleetOn = keepF; FleetPreview = keepP;
                }
                f.DemoSettings(true, "lang:de", false); save(f, "dps_settings_hover.png");
                // the body at 100 % and 150 %
                foreach (var sc in new[] { 1f, 1.5f })
                    using (var fs = new DpsForm(pilots5, () => null, true) { DemoNow = now, DemoSeconds = 1.3, DemoFollowing = true })
                    {
                        UiScale = sc; fs.Size = new Size(fs.DesiredWidth, fs.DesiredHeight);
                        fs.AddDemo(makeDemo(pilots5)); fs.AddDemo(makeSmartbombs("Pilot-5")); fs.Stats.DetectedFaction = "Serpentis";
                        fs.DemoSettings(true, null, false); save(fs, "dps_settings_scale_" + (int)(sc * 100) + ".png");
                    }
                UiScale = 1.25f;
                f.DemoLogDirOk = true; f.DemoSettings(true, "reset", true, "data"); save(f, "dps_settings_data.png");
                f.DemoLogDirOk = false; f.DemoSettings(true, "dir:detect", false, "data"); save(f, "dps_settings_data_missing.png"); f.DemoLogDirOk = null;
                // Settings -> Modes -> PvP (PvpTab.cs): no fit, the owner's Wolf read (and scrolled to the HUD switches), a ship
                // that is not found, a paste that is no fit, the read fit unfolded, and the read page at 150 %
                {
                    var keepFit = PvpFitText; bool keepPvp = Pvp, keepComp = Competition; Pvp = true; Competition = false;
                    var wolf = "[Wolf, **Wolf]\nShadow Serpentis Kinetic Coating\nSmall Ancillary Armor Repairer\nDark Blood Explosive Coating\nGyrostabilizer II\nAssault Damage Control II\n\nWarp Scrambler II\n5MN Y-T8 Compact Microwarpdrive\n\n200mm AutoCannon II\n200mm AutoCannon II\n200mm AutoCannon II\n200mm AutoCannon II\nSmall Ghoul Compact Energy Nosferatu\n\nSmall Projectile Collision Accelerator I\nSmall Projectile Burst Aerator I\n\nHail S x3000\nBarrage S x2136\nRepublic Fleet EMP S x2500\nRepublic Fleet Phased Plasma S x2500\nNanite Repair Paste x100\nRepublic Fleet Large Cap Battery x1";
                    f.DemoPvp(""); f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_pvp_empty.png"); f.pageScroll["modes"] = 160; f.DemoSettings(true, null, false, "modes"); f.Draw().Dispose(); save(f, "dps_settings_modes_pvp_empty_scrolled.png"); f.pageScroll["modes"] = 0;   // the hint stays in the page (1.8.2)
                    f.DemoPvp(wolf); f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_pvp_read.png");
                    f.pageScroll["modes"] = 1000; f.DemoSettings(true, null, false, "modes"); f.Draw().Dispose(); save(f, "dps_settings_modes_pvp_read_scrolled.png"); f.pageScroll["modes"] = 0;
                    // SKILLS (Esi.cs): two characters logged in (one read 12 min ago, one whose token EVE refused), then the
                    // browser open (Cancel); no network and no file in the self-test
                    {
                        Esi.Offline = true;
                        var demoNow = new DateTime(2026, 11, 28, 20, 0, 0, DateTimeKind.Utc); EsiDemoNow = demoNow;
                        var lvDemo = new Dictionary<int, int>(); for (int sk = 0; sk < 412; sk++) lvDemo[3300 + sk] = 4;
                        Esi.Demo(new Esi.Pilot { Id = 1, Name = "Pilot-S", Skills = new PilotSkills { Levels = lvDemo, Implants = new List<int> { 27088, 13219, 10228 } }, Updated = demoNow.AddMinutes(-12) });
                        Esi.Demo(new Esi.Pilot { Id = 2, Name = "Pilot-Q", Error = L.T("Log in again.") });
                        Esi.Demo(new Esi.Pilot { Id = 3, Name = "Pilot-K", Kills = false, Skills = new PilotSkills { Levels = lvDemo, Implants = new List<int>() }, Updated = demoNow.AddMinutes(-40) });
                        f.DemoPvp(wolf); f.pageScroll["modes"] = 1000; f.DemoSettings(true, null, false, "modes"); f.Draw().Dispose(); save(f, "dps_settings_modes_pvp_skills.png");
                        Esi.LoginState = "wait"; f.DemoSettings(true, null, false, "modes"); f.Draw().Dispose(); save(f, "dps_settings_modes_pvp_skills_login.png");
                        Esi.LoginState = null; foreach (var pl in Esi.Pilots) Esi.Remove(pl.Id); EsiDemoNow = null; f.pageScroll["modes"] = 0;
                    }
                    f.DemoPvp(wolf.Replace("[Wolf,", "[Wollf,")); f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_pvp_error.png");
                    f.DemoPvp("", L.T("Not a fit: the first line must be [Ship, Fit name].")); f.DemoSettings(true, "pvp:paste", false, "modes"); save(f, "dps_settings_modes_pvp_notfit.png");
                    f.DemoPvp(wolf, null, true); f.DemoSettings(true, "pvp:unfold", false, "modes"); save(f, "dps_settings_modes_pvp_unfolded.png");
                    UiScale = 1.5f; if (f.shell != null) { f.shell.Dispose(); f.shell = null; } f.DemoPvp(wolf); f.DemoSettings(true, null, false, "modes"); save(f, "dps_settings_modes_pvp_read_150.png");
                    UiScale = 1.25f; if (f.shell != null) { f.shell.Dispose(); f.shell = null; } f.DemoPvp(keepFit); Pvp = keepPvp; Competition = keepComp; f.DemoSettings(false, null, false);
                }
                // PvP mode's HUD (PvpHud.cs): the owner's real fight from the Gnosis side (res\pvp_demo.log, names replaced)
                // read by GameLogParser; the enemy's 200mm AutoCannon II deals KIN with any ammo (an alarm on a weak KIN)
                {
                    var keepFit = PvpFitText; bool keepPvp = Pvp, keepComp = Competition; int keepLayer = PvpTankLayer; var keepNow = f.DemoNow;
                    bool keepDronesBar = PvpDronesBar, keepRecapCard = PvpFightRecap, keepMyShip = PvpMyShip, keepLines = PvpFightLines; string keepPodSide = PvpPodSide;
                    Pvp = true; Competition = false; PvpTankLayer = -1; PvpDronesBar = false; PvpFightRecap = true; PvpMyShip = true; PvpFightLines = true; PvpPodSide = "left";
                    var gnosis = "[Gnosis, PvP demo]\nDamage Control II\n1600mm Steel Plates II\nExplosive Coating II\nThermal Coating II\n\nWarp Disruptor II\nMedium Infectious Scoped Energy Neutralizer\n\n150mm Light AutoCannon I\n150mm Light AutoCannon I\nSmall Gremlin Compact Energy Neutralizer\n\nMedium Trimark Armor Pump I\n\nHobgoblin II x5";
                    var demoLog = new List<string>();
                    using (var rs = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("TheNorns.pvp_demo.log"))
                    using (var rd = new StreamReader(rs, System.Text.Encoding.UTF8)) { string ln; while ((ln = rd.ReadLine()) != null) if (!ln.StartsWith("#")) demoLog.Add(ln); }
                    Func<string, IEnumerable<string>> until = hms => demoLog.Where(l => string.CompareOrdinal(l.Substring(13, 8), hms) <= 0);
                    Action<string> at = hms => f.DemoNow = new DateTime(2026, 11, 28, int.Parse(hms.Substring(0, 2)), int.Parse(hms.Substring(3, 2)), int.Parse(hms.Substring(6, 2)), DateTimeKind.Utc);
                    // the body follows the HUD's height: one frame to measure it, then the render at that size
                    Action<string> pvpSave = name => { f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight); save(f, name); };
                    f.DemoSettings(false, null, false);
                    f.DemoPvp(gnosis);
                    f.DemoPvpLogs = new List<string> { "Pilot-G", "Pilot-3", "Pilot-5" }; f.pvpPilot = null; f.pvpFight.Clear();
                    pvpSave("dps_pvp_pick.png");
                    File.AppendAllText(Path.Combine(dir, "dps_mode_key.txt"), "PvP, the log pick: " + (!f.ModeUsable ? "off PASS" : "on FAIL") + "\r\n");
                    f.ShowHoverMode = true; pvpSave("dps_mode_key_off_pvp_pick.png"); f.ShowHoverMode = false;
                    f.hotSpot = "pvp:log:Pilot-G"; pvpSave("dps_pvp_pick_hover.png"); f.hotSpot = null;
                    f.DemoPvpLogs = new List<string> { "Pilot-G" };
                    f.DemoPvpLines("Pilot-G", new string[0]); at("07:39:50"); pvpSave("dps_pvp_idle.png");
                    f.DemoPvpLines("Pilot-G", until("07:40:40")); at("07:40:41"); pvpSave("dps_pvp_fight.png");
                    // the same fight with KIN coated: the autocannons hit a closed resist
                    f.DemoPvp(gnosis.Replace("Thermal Coating II", "Kinetic Coating II")); f.DemoPvpLines("Pilot-G", until("07:40:40")); pvpSave("dps_pvp_holds.png"); f.DemoPvp(gnosis);
                    f.DemoPvpLines("Pilot-G", until("07:45:40")); at("07:45:41"); pvpSave("dps_pvp_wreck.png");
                    // kills from EVE killmails only (owner, 29.11.2026): the wreck shots set no kill. The recap's outcome per
                    // state: not logged in, checking, the killmail of the Ibis, no kill after 15 min, an old token
                    {
                        var kchk = new System.Text.StringBuilder();
                        Func<DateTime, Esi.KillState> kstate = n => { f.pvpFight.CheckKills(n); return f.pvpFight.KillState; };
                        f.DemoPvpLines("Pilot-G", until("07:59:59")); at("07:46:20");
                        kchk.AppendLine("wreck shots, no login: " + kstate(f.DemoNow.Value) + (f.pvpFight.TargetKill == null ? " PASS" : " FAIL"));
                        f.DemoAtRecap(); pvpSave("dps_pvp_kill_unknown.png");
                        var kp = new Esi.Pilot { Id = 7, Name = "Pilot-G", Kills = true, KillsRead = new DateTime(2026, 11, 28, 7, 45, 0, DateTimeKind.Utc) };
                        Esi.Demo(kp);
                        kchk.AppendLine("logged in, no read since the fight: " + kstate(f.DemoNow.Value) + (f.pvpFight.KillState == Esi.KillState.Checking ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_checking.png");
                        kp.KillList = new List<Esi.Kill>
                        {
                            new Esi.Kill { Id = 1, T = new DateTime(2026, 11, 28, 7, 45, 24, DateTimeKind.Utc), VictimId = 9, Victim = "Pilot-W", ShipType = PvpDb.IdOf("Ibis") },
                            new Esi.Kill { Id = 2, T = new DateTime(2026, 11, 28, 6, 10, 0, DateTimeKind.Utc), VictimId = 9, Victim = "Pilot-W", ShipType = PvpDb.IdOf("Ibis") },   // another fight
                        };
                        kp.KillsRead = new DateTime(2026, 11, 28, 7, 46, 10, DateTimeKind.Utc);
                        kchk.AppendLine("killmail of the Ibis: " + kstate(f.DemoNow.Value) + (f.pvpFight.TargetKill != null && f.pvpFight.Kills.Count == 1 ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_found.png");
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_kill_text.txt"), f.RecapText(), new System.Text.UTF8Encoding(false));
                        // several kills in one fight (owner, 29.11.2026): the outcome counts them, the timeline lists each with my
                        // damage on it and FB for my final blows
                        var keepKills = kp.KillList;
                        kp.KillList = new List<Esi.Kill>
                        {
                            new Esi.Kill { Id = 11, T = new DateTime(2026, 11, 28, 7, 45, 24, DateTimeKind.Utc), VictimId = 9, Victim = "Pilot-W", ShipType = PvpDb.IdOf("Ibis"), MyDamage = 637, FinalBlow = true, Attackers = 1 },
                            new Esi.Kill { Id = 12, T = new DateTime(2026, 11, 28, 7, 45, 5, DateTimeKind.Utc), VictimId = 10, Victim = "Pilot-V", ShipType = PvpDb.IdOf("Rifter"), MyDamage = 1240, Attackers = 3 },
                            new Esi.Kill { Id = 13, T = new DateTime(2026, 11, 28, 7, 45, 40, DateTimeKind.Utc), VictimId = 11, Victim = "Pilot-U", ShipType = PvpDb.IdOf("Merlin"), MyDamage = 410, FinalBlow = true, Attackers = 4 },
                        };
                        kchk.AppendLine("three kills: " + kstate(f.DemoNow.Value) + (f.pvpFight.Kills.Count == 3 && f.pvpFight.TargetKill != null ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_multi.png");
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_kill_multi_text.txt"), f.RecapText(), new System.Text.UTF8Encoding(false));
                        // the timeline longer than its view (owner, 29.11.2026): 3 kills and my loss = 7 rows, 6 in view; the
                        // wheel scrolls to the end; the picture holds all 7
                        kp.KillList.Add(new Esi.Kill { Id = 14, T = new DateTime(2026, 11, 28, 7, 45, 48, DateTimeKind.Utc), VictimId = 7, Victim = "Pilot-G", ShipType = PvpDb.IdOf("Gnosis"), Mine = true });
                        pvpSave("dps_pvp_recap_scroll.png");
                        kchk.AppendLine("timeline 7 rows, 6 in view, scrolls: " + (f.recapTlMax > 0 ? "PASS" : "FAIL"));
                        f.recapTlScroll = 1000; pvpSave("dps_pvp_recap_scrolled.png");
                        kchk.AppendLine("scrolled to the end: " + (Math.Abs(f.recapTlScroll - f.recapTlMax) < 0.5f ? "PASS" : "FAIL"));
                        int hBefore = f.Height;
                        using (var pic = f.RecapPicture()) { pic.Save(Path.Combine(dir, "dps_pvp_recap_picture_full.png"), ImageFormat.Png); kchk.AppendLine("picture taller than the body, body size back: " + (pic.Height > hBefore && f.Height == hBefore ? "PASS" : "FAIL")); }
                        f.recapTlScroll = 0;
                        kp.KillList = keepKills;
                        // my own Gnosis lost in the same fight (owner, 29.11.2026): the loss line under the kill, red in the timeline
                        kp.KillList.Add(new Esi.Kill { Id = 4, T = new DateTime(2026, 11, 28, 7, 45, 48, DateTimeKind.Utc), VictimId = 7, Victim = "Pilot-G", ShipType = PvpDb.IdOf("Gnosis"), Mine = true });
                        kchk.AppendLine("the kill and my loss: " + kstate(f.DemoNow.Value) + (f.pvpFight.TargetKill != null && f.pvpFight.Loss != null && f.pvpFight.Kills.Count == 1 ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_loss.png");
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_kill_loss_text.txt"), f.RecapText(), new System.Text.UTF8Encoding(false));
                        kp.KillList.RemoveAll(k => k.Id != 4);
                        kchk.AppendLine("only my loss, in the watch time: " + kstate(f.DemoNow.Value) + (f.pvpFight.KillState == Esi.KillState.Checking && f.pvpFight.Loss != null ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_lossonly.png");
                        kp.KillList.RemoveAll(k => k.Id == 4);
                        kp.KillList.Add(new Esi.Kill { Id = 1, T = new DateTime(2026, 11, 28, 7, 45, 24, DateTimeKind.Utc), VictimId = 9, Victim = "Pilot-W", ShipType = PvpDb.IdOf("Ibis") });
                        f.DemoPvpLines("Pilot-G", until("07:45:40")); at("07:45:41"); pvpSave("dps_pvp_wreck_kill.png");
                        kp.KillList = new List<Esi.Kill> { new Esi.Kill { Id = 3, T = new DateTime(2026, 11, 28, 7, 45, 24, DateTimeKind.Utc), VictimId = 9, Victim = "Pilot-Y", ShipType = PvpDb.IdOf("Ibis") } };
                        f.DemoPvpLines("Pilot-G", until("07:59:59")); at("07:46:20");
                        kchk.AppendLine("killmail of another pilot's Ibis: " + kstate(f.DemoNow.Value) + (f.pvpFight.TargetKill == null && f.pvpFight.Kills.Count == 1 ? " PASS" : " FAIL"));
                        kp.KillList = new List<Esi.Kill>(); kp.KillsRead = new DateTime(2026, 11, 28, 8, 1, 0, DateTimeKind.Utc); at("08:01:30");
                        kchk.AppendLine("read 15 min after the fight, no kill: " + kstate(f.DemoNow.Value) + (f.pvpFight.KillState == Esi.KillState.None ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_none.png");
                        kp.Kills = false; at("07:46:20");
                        kchk.AppendLine("old token, no kills scope: " + kstate(f.DemoNow.Value) + (f.pvpFight.KillState == Esi.KillState.NoScope ? " PASS" : " FAIL"));
                        pvpSave("dps_pvp_kill_noscope.png");
                        Esi.Remove(7);
                        // a real log (29.11.2026): hits at +0, +3, +7, +19 s (a pause longer than 2 cycles), then misses on a
                        // drone: the peak is not below the average, the recap names the last pilot's ship, not the drone
                        {
                            var rf = new PvpFight(); var t0 = new DateTime(2026, 11, 29, 10, 40, 44, DateTimeKind.Utc);
                            Action<int, double, string> hit = (sec, dmg, who) => rf.Add(new DmgEvent { T = t0.AddSeconds(sec), Pilot = "P", Out = true, Amount = dmg, Other = who, Weapon = "Heavy Beam Laser II", Quality = dmg > 0 ? "Hits" : "Misses" });
                            hit(0, 407, "Pilot-X[TICK](Pontifex)"); hit(3, 366, "Pilot-X[TICK](Pontifex)"); hit(7, 334, "Pilot-X[TICK](Pontifex)"); hit(19, 461, "Pilot-X[TICK](Pontifex)");
                            double avg = 1568 / 19.0, pk = rf.PeakDps();
                            kchk.AppendLine("peak, a pause of 12 s: " + Math.Round(pk) + "/s, average " + Math.Round(avg) + "/s" + (pk >= avg - 0.01 ? " PASS" : " FAIL"));
                            hit(21, 0, "Hornet II"); hit(23, 0, "Hornet II");
                            kchk.AppendLine("misses on a drone last: target " + rf.TargetName + ", recap " + rf.FoeName + " (" + rf.FoeShip + ")" + (rf.FoeShip == "Pontifex" && rf.TargetName == "Hornet II" ? " PASS" : " FAIL"));
                            // the fit in Settings is not the ship in the log (owner, 29.11.2026): the HUD warns
                            string lasers = "[Maller, Test]\nHeavy Beam Laser II\nHeavy Beam Laser II\n\nHobgoblin II x5";
                            var nf1 = rf.NotInFit(lasers);
                            kchk.AppendLine("fit matches the log (lasers): " + nf1.Count + " not in fit" + (nf1.Count == 0 ? " PASS" : " FAIL"));
                            hit(25, 300, "Pilot-X[TICK](Pontifex)");
                            rf.Events[rf.Events.Count - 1].Weapon = "220mm Vulcan AutoCannon II";
                            rf.Add(new PvpEvent { T = t0.AddSeconds(26), Pilot = "P", Kind = "capempty", Dir = 1, Module = "X-Large Ancillary Shield Booster", Amount = 12 });
                            var nf2 = rf.NotInFit(lasers);
                            kchk.AppendLine("autocannon and a shield booster in the log, lasers in the fit: " + string.Join(", ", nf2) + (nf2.Count == 2 && nf2[0] == "220mm Vulcan AutoCannon II" && nf2[1] == "X-Large Ancillary Shield Booster" ? " PASS" : " FAIL"));
                            // the fight's end (owner, 29.11.2026): the grid left, the quiet by the weapons' cycle, structures
                            Func<PvpFight> nf = () => new PvpFight();
                            Action<PvpFight, int, string, string> shoot = (ff, sec, who, wpn) => ff.Add(new DmgEvent { T = t0.AddSeconds(sec), Pilot = "P", Out = true, Amount = 500, Other = who, Weapon = wpn, Quality = "Hits" });
                            Action<PvpFight, int, string> leave = (ff, sec, kind) => ff.Add(new PvpEvent { T = t0.AddSeconds(sec), Pilot = "P", Kind = kind, Dir = -1, Other = "FC" });
                            var b1 = nf(); shoot(b1, 0, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II"); shoot(b1, 10, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II");
                            leave(b1, 12, "warp");
                            bool overAtWarp = b1.Over(t0.AddSeconds(12));
                            shoot(b1, 25, "Pilot-Y[TICK](Huginn)", "720mm Howitzer Artillery II");
                            kchk.AppendLine("fleet warp ends the fight: recap at once " + overAtWarp + ", the next hit starts a new one at +" + (b1.First - t0).TotalSeconds + "s" + (overAtWarp && b1.First == t0.AddSeconds(25) ? " PASS" : " FAIL"));
                            var b2 = nf(); shoot(b2, 0, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II"); leave(b2, 5, "jump"); shoot(b2, 8, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II");
                            kchk.AppendLine("gate jump ends the fight" + (b2.First == t0.AddSeconds(8) ? " PASS" : " FAIL"));
                            var b3 = nf(); for (int k = 0; k <= 60; k += 15) shoot(b3, k, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II");
                            shoot(b3, 100, "Pilot-X[TICK](Typhoon)", "720mm Howitzer Artillery II");   // 40 s quiet, a 15 s cycle: 45 s
                            kchk.AppendLine("quiet 40 s with a 15 s cycle (3 cycles = 45 s): one fight, quiet " + b3.QuietS + " s" + (b3.First == t0 && b3.QuietS >= 44 ? " PASS" : " FAIL"));
                            var b4 = nf(); for (int k = 0; k <= 12; k += 3) shoot(b4, k, "Pilot-X[TICK](Typhoon)", "125mm Gatling AutoCannon II");
                            shoot(b4, 50, "Pilot-X[TICK](Typhoon)", "125mm Gatling AutoCannon II");   // 38 s quiet, a 3 s cycle: 30 s
                            kchk.AppendLine("quiet 38 s with a 3 s cycle (30 s at least): a new fight" + (b4.First == t0.AddSeconds(50) ? " PASS" : " FAIL"));
                            var b5 = nf(); shoot(b5, 0, "3T7-M8 » E3UY-6 - Highway Express[ARTOS](Ansiblex Jump Bridge)", "720mm Howitzer Artillery II"); shoot(b5, 2, "Mobile Large Warp Disruptor I[F4L5E](Mobile Large Warp Disruptor I)", "720mm Howitzer Artillery II");
                            kchk.AppendLine("Ansiblex and a bubble: no fight (" + b5.Events.Count + " events)" + (b5.Events.Count == 0 && b5.Last == DateTime.MinValue ? " PASS" : " FAIL"));
                            var b6 = nf(); shoot(b6, 0, "Pilot-X[TICK](Typhoon)", "125mm Gatling AutoCannon II");
                            b6.Add(new PvpEvent { T = t0.AddSeconds(20), Pilot = "P", Kind = "scram", Dir = 0, Other = "Pilot-A <INIT.>(Stiletto)", Module = "Pilot-B <SLYCE>(Typhoon)" });
                            shoot(b6, 45, "Pilot-X[TICK](Typhoon)", "125mm Gatling AutoCannon II");
                            var b7 = nf(); b7.Add(new PvpEvent { T = t0, Pilot = "P", Kind = "scram", Dir = 0, Other = "Pilot-A <INIT.>(Stiletto)", Module = "Pilot-B <SLYCE>(Typhoon)" });
                            kchk.AppendLine("the grid's tackle keeps the fight (45 s between my volleys, a scram at +20 s), starts none" + (b6.First == t0 && b7.Last == DateTime.MinValue ? " PASS" : " FAIL"));
                            var b8 = nf(); shoot(b8, 0, "Pilot-X[TICK](Typhoon)", "125mm Gatling AutoCannon II"); leave(b8, 5, "warp");
                            b8.Add(new PvpEvent { T = t0.AddSeconds(8), Pilot = "P", Kind = "rep", Layer = "shield", Dir = 1, Amount = 300, Other = "Alhpa[TICK](Scimitar)", Module = "Large Remote Shield Booster II" });
                            kchk.AppendLine("reps after the warp start no fight, the recap stays" + (b8.First == t0 && b8.Over(t0.AddSeconds(9)) ? " PASS" : " FAIL"));
                        }
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_kills.txt"), kchk.ToString());
                    }
                    f.DemoPvp(""); f.DemoPvpLines("Pilot-G", until("07:40:40")); at("07:40:41"); pvpSave("dps_pvp_nofit.png");
                    f.DemoPvp(gnosis); f.DemoPvpLines("Pilot-G", until("07:40:40"));
                    TestCompact(f, true); pvpSave("dps_pvp_mini.png"); TestCompact(f, false);
                    UiScale = 1.5f; if (f.shell != null) { f.shell.Dispose(); f.shell = null; } f.Size = new Size(f.DesiredWidth, f.DesiredHeight); pvpSave("dps_pvp_fight_150.png");
                    UiScale = 1.25f; if (f.shell != null) { f.shell.Dispose(); f.shell = null; } f.Size = new Size(f.DesiredWidth, f.DesiredHeight);

                    // HUD part 2 (owner, 28.11.2026): pods, capacitor, reps, spool, DPS in / out, drones, recap. Real fights,
                    // names replaced: res\pvp_demo2.log (a Sabre neuted, repaired, hit by a spooling Entropic Disintegrator),
                    // pvp_demo3.log (a small gang: autocannons, Hobgoblins, enemy drones), pvp_demo4.log (a Wolf: capacitor dry)
                    Func<string, List<string>> readLog = res =>
                    {
                        var l = new List<string>();
                        using (var rs = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                        using (var rd = new StreamReader(rs, System.Text.Encoding.UTF8)) { string ln; while ((ln = rd.ReadLine()) != null) if (!ln.StartsWith("#")) l.Add(ln); }
                        return l;
                    };
                    Func<List<string>, string, IEnumerable<string>> upTo = (log, hms) => log.Where(l => string.CompareOrdinal(l.Substring(13, 8), hms) <= 0);
                    Action<int, int, string> atDay = (mon, day, hms) => f.DemoNow = new DateTime(2026, mon, day, int.Parse(hms.Substring(0, 2)), int.Parse(hms.Substring(3, 2)), int.Parse(hms.Substring(6, 2)), DateTimeKind.Utc);
                    // the body with its EWAR pods beside it, as on the screen
                    Action<string> podSave = name =>
                    {
                        f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                        f.DemoPods = f.pvpFight.Pods(f.DemoNow.Value);
                        using (var b = f.DrawWithPods()) b.Save(Path.Combine(dir, name), ImageFormat.Png);
                        f.DemoPods = null;
                    };
                    // the Sabre: neut on it, armor reps on it, the Kikimora's Entropic Disintegrator spooling
                    var dictor = readLog("TheNorns.pvp_demo2.log");
                    var sabre = "[Sabre, PvP demo]\nDamage Control II\n200mm Steel Plates II\nEnergized Adaptive Nano Membrane II\n\n5MN Y-T8 Compact Microwarpdrive\nWarp Scrambler II\n\nInterdiction Sphere Launcher I\n125mm Gatling AutoCannon II\n125mm Gatling AutoCannon II\n125mm Gatling AutoCannon II\n125mm Gatling AutoCannon II\n125mm Gatling AutoCannon II\n\nSmall Trimark Armor Pump I\nSmall Trimark Armor Pump I";
                    f.DemoPvp(sabre); f.DemoPvpLogs = new List<string> { "Pilot-D" }; f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-D", upTo(dictor, "19:47:53")); atDay(11, 27, "19:47:53"); podSave("dps_pvp_sabre_pods.png");
                    PvpPodSide = "right"; podSave("dps_pvp_sabre_pods_right.png");
                    PvpPodSide = "top"; podSave("dps_pvp_sabre_pods_top.png");
                    // Carousel on: its squares are the first row by the hull, the pods the next one (owner, 30.11.2026), on every side
                    PvpPodSide = "left"; f.DemoDock = new List<string> { "Pilot-D", "Pilot-2", "Pilot-3" }; f.DemoDockActive = 0; DockSide = "left"; podSave("dps_pvp_sabre_pods_dock.png");
                    PvpPodSide = "right"; DockSide = "right"; podSave("dps_pvp_sabre_pods_dock_right.png");
                    PvpPodSide = "top"; DockSide = "top"; podSave("dps_pvp_sabre_pods_dock_top.png");
                    PvpPodSide = "left"; f.DemoDock = null; DockSide = "right";
                    f.DemoPvpLines("Pilot-D", upTo(dictor, "19:48:35")); atDay(11, 27, "19:48:35"); podSave("dps_pvp_sabre_capdry.png");
                    // the recap: 25 s after the last line
                    f.DemoPvpLines("Pilot-D", dictor); atDay(11, 27, "19:51:40"); f.DemoAtRecap(); pvpSave("dps_pvp_recap_sabre.png");
                    f.hotSpot = "pvp:recap:close"; pvpSave("dps_pvp_recap_hover.png"); f.hotSpot = null;
                    // a past fight from the logs (PvpHistory.cs; owner, 29.11.2026): a temp Gamelogs folder with this log
                    {
                        var hdir = Path.Combine(Path.GetTempPath(), "norns_pvp_history_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                        Directory.CreateDirectory(hdir);
                        File.WriteAllText(Path.Combine(hdir, "20261127_190000_1.txt"), "------------------------------------------------------------\n  Gamelog\n  Listener: Pilot-D\n  Session Started: 2026.11.27 19:00:00\n------------------------------------------------------------\n" + string.Join("\n", dictor) + "\n");
                        f.DemoPvpHistory(hdir);
                        var hchk = new System.Text.StringBuilder();
                        hchk.AppendLine("fights in the logs: " + f.DemoPvpFightCount + (f.DemoPvpFightCount >= 1 ? " PASS" : " FAIL"));
                        hchk.AppendLine("the last one on the screen: " + (f.pvpView != null ? f.pvpView.First.ToString("HH:mm:ss") + "-" + f.pvpView.Last.ToString("HH:mm:ss") + " PASS" : "none FAIL"));
                        pvpSave("dps_pvp_history_last.png");
                        f.hotSpot = "pvp:recap:prev"; pvpSave("dps_pvp_history_hover_prev.png"); f.hotSpot = null;
                        using (var b = f.Draw()) FormulaWindow.SaveDemo(b, f.DemoPvpCalendar(), 1, Path.Combine(dir, "dps_pvp_history_calendar.png"));
                        {
                            // Today (owner, 29.11.2026): a click moves the calendar to this month and picks today; no fight today
                            var tcard = f.DemoPvpCalendar(); var tcal = (SessionCalendar)tcard.Content;
                            using (var b = f.Draw()) FormulaWindow.SaveDemo(b, tcard, 1, Path.Combine(dir, "dps_pvp_history_calendar_month.png"));
                            var tk = tcal.Spot("today");
                            bool clicked = tk != null && tcal.Click(new PointF(tk.Value.X + 2, tk.Value.Y + 2));
                            hchk.AppendLine("Today key: " + (clicked && tcal.From == DateTime.UtcNow.Date && tcal.Month == new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1) ? "PASS" : "FAIL"));
                            using (var b = f.Draw()) FormulaWindow.SaveDemo(b, tcard, 1, Path.Combine(dir, "dps_pvp_history_calendar_today.png"));
                        }
                        // a battle (point 3): two grids joined by a fleet warp; a gate jump starts the next; a time typed by hand
                        {
                            Func<string, string, string> ln = (tm, rest) => "[ 2026.11.27 " + tm + " ] " + rest;
                            var bl = new List<string> { "  Listener: Pilot-D" };
                            for (int k = 0; k < 6; k++) bl.Add(ln("20:00:" + (k * 5).ToString("00"), "(combat) 500 to Pilot-X[TICK](Typhoon) - 125mm Gatling AutoCannon II - Hits"));
                            bl.Add(ln("20:00:40", "(notify) Following Pilot-FC in warp"));
                            for (int k = 0; k < 4; k++) bl.Add(ln("20:01:" + (30 + k * 5).ToString("00"), "(combat) 400 to Pilot-Y[TICK](Huginn) - 125mm Gatling AutoCannon II - Hits"));
                            bl.Add(ln("20:02:00", "(notify) Following Pilot-FC in warp"));
                            bl.Add(ln("20:02:40", "(None) Jumping from Alpha to Beta"));
                            for (int k = 0; k < 3; k++) bl.Add(ln("20:03:" + (10 + k * 5).ToString("00"), "(combat) 300 to Pilot-Z[TICK](Stiletto) - 125mm Gatling AutoCannon II - Hits"));
                            File.WriteAllText(Path.Combine(hdir, "20261127_200000_2.txt"), string.Join("\n", bl) + "\n");
                            f.DemoPvpHistory(hdir);
                            var battle = f.pvpFights.FirstOrDefault(x => x.Grids == 2);
                            hchk.AppendLine("battle of 2 grids (a fleet warp between): " + (battle != null ? battle.First.ToString("HH:mm:ss") + "-" + battle.Last.ToString("HH:mm:ss") + " PASS" : "FAIL"));
                            var after = f.pvpFights.LastOrDefault();
                            hchk.AppendLine("a gate jump starts another: " + (after != null && after != battle && after.First.ToString("HH:mm:ss") == "20:03:10" ? "PASS" : "FAIL"));
                            if (battle != null) { f.ShowPvpFight(battle); pvpSave("dps_pvp_history_battle.png"); }
                            hchk.AppendLine("battle recap, one fight with the warps: " + (f.pvpView != null && f.pvpView.Events.Count == 10 && f.pvpView.Others.Count(o => o.Kind == "warp") >= 1 ? "PASS" : "FAIL (" + (f.pvpView == null ? -1 : f.pvpView.Events.Count) + ")"));
                            var why = f.ShowPvpRange(new DateTime(2026, 11, 27), new TimeSpan(19, 50, 0), new TimeSpan(20, 4, 0));
                            hchk.AppendLine("a typed time 19:50-20:04: " + (why == null && f.pvpViewRef.Manual ? f.pvpView.Events.Count + " hits and misses PASS" : "FAIL " + why));
                            pvpSave("dps_pvp_history_range.png");
                            var why2 = f.ShowPvpRange(new DateTime(2026, 11, 27), new TimeSpan(3, 0, 0), new TimeSpan(3, 10, 0));
                            hchk.AppendLine("a typed time with no lines: " + (why2 != null ? "PASS (" + why2 + ")" : "FAIL"));
                            var rcard = f.DemoPvpCalendar(); var rcal = (SessionCalendar)rcard.Content;
                            using (var b = f.Draw()) FormulaWindow.SaveDemo(b, rcard, 1, Path.Combine(dir, "dps_pvp_history_calendar_times.png"));
                            var fk = rcal.Spot("tf:0");
                            if (fk != null) { rcal.Click(new PointF(fk.Value.X + 2, fk.Value.Y + 2)); foreach (var ch in "1955") rcal.KeyChar(ch); }
                            using (var b = f.Draw()) FormulaWindow.SaveDemo(b, rcard, 1, Path.Combine(dir, "dps_pvp_history_calendar_typing.png"));
                            hchk.AppendLine("typing in the start field: " + (rcal.FromText == "1955" ? "PASS" : "FAIL " + rcal.FromText));
                            // the last 30 min / 1 h / 1.5 h keys (owner, 29.11.2026): up to now, now 20:05 EVE
                            rcal.NowIs = new DateTime(2026, 11, 27, 20, 5, 0, DateTimeKind.Utc);
                            var lk = rcal.Spot("last:30");
                            if (lk != null) rcal.Click(new PointF(lk.Value.X + 2, lk.Value.Y + 2));
                            hchk.AppendLine("30 min key, now 20:05: " + (f.pvpViewRef != null && f.pvpViewRef.Manual && f.pvpViewRef.First.ToString("HH:mm:ss") == "19:35:00" && f.pvpViewRef.Last.ToString("HH:mm:ss") == "20:05:00" && rcal.LastMins == 30 ? f.pvpView.Events.Count + " hits and misses PASS" : "FAIL"));
                            using (var b = f.Draw()) FormulaWindow.SaveDemo(b, rcard, 1, Path.Combine(dir, "dps_pvp_history_calendar_last30.png"));
                            pvpSave("dps_pvp_history_last30.png");
                            rcal.NowIs = new DateTime(2026, 11, 28, 0, 30, 0, DateTimeKind.Utc);
                            var lk2 = rcal.Spot("last:90");
                            if (lk2 != null) rcal.Click(new PointF(lk2.Value.X + 2, lk2.Value.Y + 2));
                            hchk.AppendLine("1.5 h key over midnight, now 00:30: " + (rcal.FromText == "23:00" && rcal.ToText == "00:30" && rcal.From == new DateTime(2026, 11, 27) && rcal.LastMins == 90 ? "PASS" : "FAIL " + rcal.FromText + "-" + rcal.ToText));
                            // the calendar moves by its title band (owner, 29.11.2026)
                            File.WriteAllText(Path.Combine(dir, "dps_card_drag.txt"), FormulaWindow.TestDrag(f, () => f.DemoPvpCalendar()));
                            // the calendar in Ukrainian (the owner's screen, 29.11.2026): the hint line fits, hours and minutes
                            {
                                var keepCode = L.Code; L.Code = "uk";
                                var ucard = f.DemoPvpCalendar(); var ucal = (SessionCalendar)ucard.Content;
                                ucal.NowIs = new DateTime(2026, 11, 27, 20, 5, 0, DateTimeKind.Utc);
                                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, ucard, 1, Path.Combine(dir, "dps_pvp_history_calendar_uk_open.png"));   // a paint: the keys' places
                                var u1 = ucal.Spot("last:60"); if (u1 != null) ucal.Click(new PointF(u1.Value.X + 2, u1.Value.Y + 2));
                                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, ucard, 1, Path.Combine(dir, "dps_pvp_history_calendar_uk.png"));
                                hchk.AppendLine("1 h key, hours and minutes: " + (ucal.FromText == "19:05" && ucal.ToText == "20:05" ? "PASS" : "FAIL " + ucal.FromText + "-" + ucal.ToText));
                                L.Code = keepCode;
                            }
                        }
                        // code review 1.8.1 (hotfix 1.8.2): B2 area hits, C21 "Ship [TICK]" lines, D2 numbers, D3 escaped names
                        {
                            Func<string, string, string> ln = (tm, rest) => "[ 2026.11.27 " + tm + " ] " + rest;
                            Func<string, List<string>, List<FightRef>> scan = (name, lines) =>
                            {
                                var fp = Path.Combine(hdir, name);
                                File.WriteAllText(fp, "  Listener: Pilot-D\n" + string.Join("\n", lines) + "\n");
                                var fr = PvpHistory.ScanFile(fp); File.Delete(fp); return fr;
                            };
                            var vl = new List<string>();
                            for (int k = 0; k < 10; k++) vl.Add(ln("21:00:" + (k * 3).ToString("00"), "(combat) 2874 to Pilot-A[TICK](Nestor) - Large Vorton Projector II - Hits"));
                            vl.Add(ln("21:00:31", "(combat) 300 from Pilot-A[TICK](Nestor) - Heavy Pulse Laser II - Hits"));
                            var v1 = scan("b2a.txt", vl);
                            hchk.AppendLine("B2 Vorton fight, the foe hits me: " + (v1.Count == 1 && v1[0].Hits == 11 && v1[0].First.ToString("HH:mm:ss") == "21:00:00" ? "PASS" : "FAIL (" + string.Join(",", v1.Select(x => x.First.ToString("HH:mm:ss") + "/" + x.Hits)) + ")"));
                            var ml = new List<string>();
                            for (int k = 0; k < 10; k++) ml.Add(ln("21:10:" + (k * 3).ToString("00"), "(combat) 2874 to Pilot-M[TICK](Nestor) - Large Vorton Projector II - Hits"));
                            var v2 = scan("b2b.txt", ml);
                            hchk.AppendLine("B2 Vorton on a fleet mate, nothing hostile: " + (v2.Count == 0 ? "PASS" : "FAIL (" + v2.Count + ")"));
                            var nl = new List<string>();
                            for (int k = 0; k < 6; k++) nl.Add(ln("21:20:" + (k * 3).ToString("00"), "(combat) 2874 to Pilot-N[TICK](Nestor) - Large Vorton Projector II - Hits"));
                            nl.Insert(2, ln("21:20:04", "(combat) <color=0xffe57f7f><b>28 GJ</b> energy neutralized Gnosis [ALLY] - Small Gremlin Compact Energy Neutralizer"));
                            var v3 = scan("b2c.txt", nl);
                            hchk.AppendLine("B2 Vorton with a neut on me (Ship [TICK]): " + (v3.Count == 1 && v3[0].Hits == 6 ? "PASS" : "FAIL (" + v3.Count + ")"));
                            var cl = new List<string>
                            {
                                ln("21:30:00", "(combat) 500 to Pilot-X[TICK](Typhoon) - 125mm Gatling AutoCannon II - Hits"),
                                ln("21:30:02", "(combat) 500 to Pilot-X[TICK](Typhoon) - 125mm Gatling AutoCannon II - Hits"),
                                ln("21:30:25", "(combat) <color=0xffe57f7f><b>28 GJ</b> energy neutralized Gnosis [ALLY] - Small Gremlin Compact Energy Neutralizer"),
                                ln("21:30:50", "(combat) 500 to Pilot-X[TICK](Typhoon) - 125mm Gatling AutoCannon II - Hits"),
                            };
                            var c21 = scan("c21.txt", cl);
                            hchk.AppendLine("C21 a Ship [TICK] neut keeps the fight: " + (c21.Count == 1 ? "PASS" : "FAIL (" + c21.Count + " fights)"));
                            hchk.AppendLine("C21 label: " + (PvpFight.ShipOf("Gnosis [ALLY]") == "Gnosis" && PvpFight.Who("Gnosis [ALLY]") == "Gnosis" && PvpFight.ShipOf("Guristas Pithatis Assassin") == null ? "PASS" : "FAIL"));
                            var nums = new[] { Tuple.Create("1,500", 1500.0), Tuple.Create("5,700,000", 5700000.0), Tuple.Create("40,0", 40.0), Tuple.Create("86.0", 86.0), Tuple.Create("1 578,5", 1578.5), Tuple.Create("1,578.5", 1578.5), Tuple.Create("1.578,5", 1578.5), Tuple.Create("0,125", 0.125) };
                            var badN = nums.Where(x => Math.Abs(GameLogParser.LocalNumber(x.Item1) - x.Item2) > 1e-9).Select(x => x.Item1 + "=" + GameLogParser.LocalNumber(x.Item1)).ToList();
                            hchk.AppendLine("D2 numbers: " + (badN.Count == 0 ? "PASS" : "FAIL " + string.Join(" ", badN)));
                            var d3 = GameLogParser.Parse(ln("21:40:00", "(combat) 500 to Pilot-E &lt;TICK&gt;(Rifter) - 125mm Gatling AutoCannon II - Hits"), "Pilot-D");
                            var d3m = GameLogParser.Parse(ln("21:40:01", "(combat) Your group of 125mm Gatling AutoCannon II misses Pilot-E &lt;TICK&gt;(Rifter) completely - 125mm Gatling AutoCannon II"), "Pilot-D");
                            // B1 / C10: a new log of the same character is followed; a followed log that is gone is let go
                            {
                                var keepDir = GameLogTail.Chosen;
                                var tdir = Path.Combine(hdir, "tail"); Directory.CreateDirectory(tdir);
                                GameLogTail.Chosen = tdir;
                                Func<int, string> hits = nh => string.Join("\n", Enumerable.Range(0, nh).Select(k => "[ " + DateTime.UtcNow.ToString("yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture) + " ] (combat) 100 to Guristas Pithatis Assassin - 125mm Gatling AutoCannon II - Hits")) + "\n";
                                string head = "------------------------------------------------------------\n  Gamelog\n  Listener: Pilot-B1\n  Session Started: 2026.11.29 20:00:00\n------------------------------------------------------------\n";
                                var fa = Path.Combine(tdir, "20261129_200000_1.txt"); File.WriteAllText(fa, head + hits(1));
                                File.SetLastWriteTimeUtc(fa, DateTime.UtcNow.AddMinutes(-1));
                                var lt = new GameLogTail(new[] { "Pilot-B1" });
                                var ns = typeof(GameLogTail).GetField("nextScan", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                int n1 = lt.Poll().Count;
                                var fb = Path.Combine(tdir, "20261129_201000_1.txt"); File.WriteAllText(fb, head + hits(5));
                                ns.SetValue(lt, DateTime.MinValue);
                                int n2 = lt.Poll().Count;
                                bool onB = lt.FollowedFiles.Any(x => x.Item2 == fb);
                                hchk.AppendLine("B1 a new log of the same character: " + (n1 == 1 && n2 == 5 && onB ? "PASS" : "FAIL (" + n1 + ", " + n2 + ", " + onB + ")"));
                                File.Delete(fb);
                                lt.Poll();
                                bool gone = !lt.FollowedFiles.Any(x => x.Item2 == fb);
                                ns.SetValue(lt, DateTime.MinValue); lt.Poll();
                                bool backOnA = lt.FollowedFiles.Any(x => x.Item2 == fa);
                                hchk.AppendLine("C10 a deleted log is let go, the pilot found again: " + (gone && backOnA ? "PASS" : "FAIL (" + gone + ", " + backOnA + ")"));
                                GameLogTail.Chosen = keepDir;
                            }
                            hchk.AppendLine("D3 escaped names: " + (d3 != null && d3.Other == "Pilot-E <TICK>(Rifter)" && d3m != null && d3m.Other == "Pilot-E <TICK>(Rifter)" ? "PASS" : "FAIL " + (d3 == null ? "null" : d3.Other) + " / " + (d3m == null ? "null" : d3m.Other)));
                        }
                        f.pvpView = null;
                        hchk.AppendLine("closed: " + (f.pvpView == null ? "PASS" : "FAIL"));
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_history.txt"), hchk.ToString());
                        f.DemoPvpLogDir = null;
                        try { Directory.Delete(hdir, true); } catch { }
                    }
                    PvpFightRecap = false; pvpSave("dps_pvp_recap_off.png"); PvpFightRecap = true;
                    // the small gang: my Hobgoblins and the enemy's drones, the drones bar on (and off: the place is not kept)
                    var gang = readLog("TheNorns.pvp_demo3.log");
                    var cane = "[Hurricane, PvP demo]\nDamage Control II\n1600mm Steel Plates II\n1600mm Steel Plates II\nEnergized Adaptive Nano Membrane II\nExplosive Coating II\n\n50MN Y-T8 Compact Microwarpdrive\nWarp Scrambler II\n\n425mm AutoCannon II\n425mm AutoCannon II\n425mm AutoCannon II\n425mm AutoCannon II\n425mm AutoCannon II\nSmall Ghoul Compact Energy Nosferatu\n\nMedium Trimark Armor Pump I\n\nHobgoblin II x5";
                    f.DemoPvp(cane); f.DemoPvpLogs = new List<string> { "Pilot-X" }; f.pvpPilot = null;
                    PvpDronesBar = true;
                    f.DemoPvpLines("Pilot-X", upTo(gang, "00:56:30")); atDay(11, 19, "00:56:30"); podSave("dps_pvp_drones.png");
                    f.DemoPvpLines("Pilot-X", upTo(gang, "00:55:05")); atDay(11, 19, "00:55:05"); pvpSave("dps_pvp_drones_empty.png");
                    f.DemoPvpLines("Pilot-X", upTo(gang, "00:57:30")); atDay(11, 19, "00:57:30"); podSave("dps_pvp_drones_late.png");
                    PvpDronesBar = false; f.DemoPvpLines("Pilot-X", upTo(gang, "00:56:30")); atDay(11, 19, "00:56:30"); pvpSave("dps_pvp_drones_off.png");
                    f.DemoPvpLines("Pilot-X", gang); atDay(11, 19, "00:58:30"); f.DemoAtRecap(); pvpSave("dps_pvp_recap_gang.png");
                    // the Wolf: its capacitor dry (a module did not start), full and mini
                    var wolfLog = readLog("TheNorns.pvp_demo4.log");
                    var wolfFit = "[Wolf, **Wolf]\nShadow Serpentis Kinetic Coating\nSmall Ancillary Armor Repairer\nDark Blood Explosive Coating\nGyrostabilizer II\nAssault Damage Control II\n\nWarp Scrambler II\n5MN Y-T8 Compact Microwarpdrive\n\n200mm AutoCannon II\n200mm AutoCannon II\n200mm AutoCannon II\n200mm AutoCannon II\nSmall Ghoul Compact Energy Nosferatu\n\nSmall Projectile Collision Accelerator I\nSmall Projectile Burst Aerator I\n\nHail S x3000\nBarrage S x2136\nRepublic Fleet EMP S x2500\nRepublic Fleet Phased Plasma S x2500\nNanite Repair Paste x100\nRepublic Fleet Large Cap Battery x1";
                    f.DemoPvp(wolfFit); f.DemoPvpLogs = new List<string> { "Pilot-W" }; f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-W", upTo(wolfLog, "07:40:30")); atDay(11, 28, "07:40:30"); podSave("dps_pvp_wolf_capempty.png");
                    TestCompact(f, true); pvpSave("dps_pvp_wolf_capempty_mini.png"); TestCompact(f, false);
                    // the recap of the owner's Nightmare fight (res\pvp_demo5.log, names replaced): the enemy lands, no kill, a heavy neut
                    f.DemoPvpLogs = new List<string> { "Pilot-S" }; f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-S", readLog("TheNorns.pvp_demo5.log")); atDay(11, 28, "18:25:40"); f.DemoAtRecap(); pvpSave("dps_pvp_recap_nightmare.png");
                    // the recap's keys: copy (hover, the note after a click), the saved picture (no keys), the copied text
                    f.hotSpot = "pvp:recap:copy"; f.RecapNote(L.T("Copied"), false); pvpSave("dps_pvp_recap_copied.png"); f.hotSpot = null; f.recapMsg = null;
                    f.recapShooting = true; pvpSave("dps_pvp_recap_picture.png"); f.recapShooting = false;
                    File.WriteAllText(Path.Combine(dir, "dps_pvp_recap_text.txt"), f.RecapText(), new System.Text.UTF8Encoding(false));
                    // MY SHIP off (Modes -> PvP; owner, 28.11.2026): the Sabre's fight, full and mini
                    PvpMyShip = false; f.DemoPvp(sabre); f.DemoPvpLogs = new List<string> { "Pilot-D" }; f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-D", upTo(dictor, "19:47:53")); atDay(11, 27, "19:47:53"); podSave("dps_pvp_myship_off.png");
                    TestCompact(f, true); pvpSave("dps_pvp_myship_off_mini.png"); TestCompact(f, false);
                    PvpFightLines = false; podSave("dps_pvp_lines_off.png");
                    PvpMyShip = true; podSave("dps_pvp_lines_off_myship_on.png"); PvpFightLines = keepLines;
                    // blasters on me (owner, 28.11.2026): THM on my weakest resist (red), KIN on a resist that holds (lit, a thin frame)
                    var kiki = "[Kikimora, blasters demo]\nDamage Control II\n\n5MN Y-T8 Compact Microwarpdrive\nMedium Shield Extender II\nEM Shield Hardener II\nMultispectrum Shield Hardener II Shield Hardener II\n\nLight Entropic Disintegrator II\n\nSmall Core Defense Field Extender I";
                    f.DemoPvp(kiki); f.DemoPvpLogs = new List<string> { "Pilot-K" }; f.pvpPilot = null;
                    var blast = new List<string>();
                    for (int i = 0; i < 12; i++)
                    {
                        string ts = "[ 2026.11.28 08:00:" + (10 + i * 2).ToString("00", CultureInfo.InvariantCulture) + " ] (combat) ";
                        blast.Add(ts + "<color=0xffcc0000><b>" + (60 + i * 3) + "</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Pilot-H[TICK](Hecate)</b><font size=10><color=0x77ffffff> - Light Neutron Blaster II - Hits");
                        blast.Add(ts + "<color=0xff00ffff><b>40</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Pilot-H[TICK](Hecate)</b><font size=10><color=0x77ffffff> - Light Entropic Disintegrator II - Hits");
                    }
                    PvpFightLines = false; f.DemoPvpLines("Pilot-K", blast); atDay(11, 28, "08:00:33"); podSave("dps_pvp_blasters.png"); PvpFightLines = keepLines;
                    // APPLICATION's rows from the fit (owner, 28.11.2026): the Tholos has 3 weapon groups (+2 drone types, bar off)
                    var tholos = "[Tholos, **Tholos 618 DPS Cap]\nCapacitor Power Relay II\nMicro Auxiliary Power Core II\n\nSmall Compact Pb-Acid Cap Battery\nSmall Compact Pb-Acid Cap Battery\nSmall Compact Pb-Acid Cap Battery\nCompact EM Shield Amplifier\nMedium F-S9 Regolith Compact Shield Extender\nMedium Shield Booster II\n\n200mm AutoCannon II\n200mm AutoCannon II\nSmall Breacher Pod Launcher\nRocket Launcher II\nRocket Launcher II\nCovert Ops Cloaking Device II\n\n\n\n\nWarrior II x5\nCaldari Navy Hornet x5\n\nSCARAB Breacher Pod S x537\nBarrage S x3000\nHail S x3416\nNova Rage Rocket x3162\nMjolnir Rage Rocket x3000";
                    var tholosLines = blast.Select(l => l.Replace("Light Entropic Disintegrator II", "200mm AutoCannon II")).ToList();
                    for (int i = 0; i < 4; i++)
                        tholosLines.Add("[ 2026.11.28 08:00:" + (11 + i * 5).ToString("00", CultureInfo.InvariantCulture) + " ] (combat) <color=0xff00ffff><b>55</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Pilot-H[TICK](Hecate)</b><font size=10><color=0x77ffffff> - Rocket Launcher II - Hits");
                    tholosLines.Sort(StringComparer.Ordinal);
                    f.DemoPvp(tholos); f.pvpPilot = null; PvpFightLines = false; bool keepDb = PvpDronesBar;
                    PvpDronesBar = true; f.DemoPvpLines("Pilot-K", tholosLines); atDay(11, 28, "08:00:33"); podSave("dps_pvp_tholos.png"); TestCompact(f, true); podSave("dps_pvp_tholos_mini.png"); atDay(11, 28, "08:00:40"); podSave("dps_pvp_tholos_some_stopped_mini.png"); TestCompact(f, false); atDay(11, 28, "08:00:33");
                    PvpDronesBar = false; podSave("dps_pvp_tholos_dronesbar_off.png"); atDay(11, 28, "08:00:40"); podSave("dps_pvp_tholos_some_stopped.png"); atDay(11, 28, "08:00:44"); podSave("dps_pvp_tholos_all_stopped.png"); atDay(11, 28, "08:01:05"); bool keepRecap = PvpFightRecap; PvpFightRecap = false; podSave("dps_pvp_tholos_idle30.png"); TestCompact(f, true); podSave("dps_pvp_tholos_idle30_mini.png"); TestCompact(f, false); PvpFightRecap = keepRecap;
                    // missiles: the log names the charge; two charges of one launcher are one row (owner, 28.11.2026)
                    var ham = new List<string>();
                    for (int i = 0; i < 6; i++)
                        ham.Add("[ 2026.11.28 08:00:" + (10 + i * 4).ToString("00", CultureInfo.InvariantCulture) + " ] (combat) <color=0xff00ffff><b>" + (300 + i * 10) + "</b> <color=0x77ffffff><font size=10>to</font> <b><color=0xffffffff>Pilot-H[TICK](Hecate)</b><font size=10><color=0x77ffffff> - " + (i < 3 ? "Mjolnir" : "Nova") + " Rage Heavy Assault Missile - Hits");
                    f.DemoPvp("[Caracal, HAM demo]\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II"); f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-K", ham); atDay(11, 28, "08:00:33"); podSave("dps_pvp_ham_fit.png");
                    f.DemoPvp(""); f.DemoPvpLines("Pilot-K", ham); atDay(11, 28, "08:00:33"); podSave("dps_pvp_ham_nofit.png");
                    // DPS by weapon cycles (owner, 28.11.2026): the owner's Sacrilege on a Phoenix Navy Issue (res\pvp_demo6.log,
                    // names replaced), a 5 HAM group every ~3 s: the DPS line each second, and the HAM group's own rate
                    var phx = readLog("TheNorns.pvp_demo6.log");
                    f.DemoPvp("[Sacrilege, demo]\nMedium Armor Repairer II\nMedium Armor Repairer II\nReactive Armor Hardener\nAssault Damage Control II\nShadow Serpentis Multispectrum Energized Membrane\n\nWarp Scrambler II\nRepublic Fleet Large Cap Battery\nStasis Webifier II\n10MN Monopropellant Enduring Afterburner\n\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II\nHeavy Assault Missile Launcher II\nMedium Energy Neutralizer II\n\nMedium Auxiliary Nano Pump I\nMedium Bay Loading Accelerator II");
                    f.DemoPvpLogs = new List<string> { "Pilot-S" }; f.pvpPilot = null;
                    f.DemoPvpLines("Pilot-S", phx);
                    var rates = new System.Text.StringBuilder("time      DPS line   HAM group   drones\r\n");
                    for (int sec = 0; sec <= 60; sec++)
                    {
                        var at2 = new DateTime(2026, 11, 28, 19, 14, 0, DateTimeKind.Utc).AddSeconds(sec);
                        bool act; double cyc;
                        double hamR = PvpFight.RateOf(f.pvpFight.Events.Where(e => e.Out && (e.Weapon ?? "").Contains("Heavy Assault Missile")), at2, out act, out cyc);
                        double drn = PvpFight.RateOf(f.pvpFight.Events.Where(e => e.Out && (e.Weapon ?? "").Contains("Acolyte")), at2, out act, out cyc);
                        rates.AppendLine(at2.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + string.Format(CultureInfo.InvariantCulture, "  {0,8:0}   {1,8:0}   {2,6:0}", f.pvpFight.OutDps(at2), hamR, drn));
                    }
                    File.WriteAllText(Path.Combine(dir, "dps_pvp_phoenix_rates.txt"), rates.ToString());
                    // raw damage from the fit (PvpDamage, skills at V) and what the log gives: Applied per row, the target's resists
                    {
                        var ic = CultureInfo.InvariantCulture;
                        var raw = new System.Text.StringBuilder();
                        PilotSkills psNow = null;
                        Action<string, string> rawOf = (fitText, w) =>
                        {
                            var rw = PvpDamage.For(fitText, w, psNow);
                            raw.AppendLine(rw == null ? "  " + w + ": no raw" : string.Format(ic, "  {0} -> {1} x{2}: alpha {3:0.0} [{4}] cycle {5:0.000} s, DPS {6:0.0}{7}",
                                w, rw.Name, rw.Count, rw.AlphaSum, string.Join(" ", rw.Alpha.Select(v => v.ToString("0.0", ic))), rw.Cycle, rw.Dps, rw.Spool ? " (full spool)" : ""));
                        };
                        string fit = DpsForm.PvpFitText;
                        raw.AppendLine("Sacrilege (the owner's fit, client: 538 DPS, volley 1600, 2.97 s with the owner's skills)");
                        foreach (var w in new[] { "Mjolnir Rage Heavy Assault Missile", "Scourge Rage Heavy Assault Missile", "Imperial Navy Acolyte", "Mosquito EV-600-I", "Medium Energy Neutralizer II" }) rawOf(fit, w);
                        // a fixture of the owner's likely skills (pvp39: client 2.97 s): Rapid Launch IV, Heavy Assault Missile
                        // Specialization IV, the rest at V; then with a 'Snapshot' HAM implant. From the DB's skill list, no network
                        {
                            var dbAll = PvpDb.Get();
                            var lv = (dbAll["skillmods"] as Dictionary<string, object>).ToDictionary(kv => int.Parse(kv.Key, ic), kv => 5);
                            Func<string, int> idOf = nm => int.Parse((dbAll["skillmods"] as Dictionary<string, object>).First(kv => Convert.ToString((kv.Value as Dictionary<string, object>)["n"]) == nm).Key, ic);
                            lv[idOf("Rapid Launch")] = 4; lv[idOf("Heavy Assault Missile Specialization")] = 4;
                            foreach (var kv in (dbAll["ships"] as Dictionary<string, object>).Values.OfType<Dictionary<string, object>>().Where(sh => Convert.ToString(sh["n"]) == "Sacrilege"))
                                foreach (var b in ((object[])kv["dmgBonus"]).OfType<Dictionary<string, object>>()) lv[Convert.ToInt32(b["sk"], ic)] = 5;
                            psNow = new PilotSkills { Levels = lv };
                            raw.AppendLine(" fixture: Rapid Launch IV, Heavy Assault Missile Specialization IV, the rest V");
                            rawOf(fit, "Mjolnir Rage Heavy Assault Missile");
                            var imps = dbAll["implants"] as Dictionary<string, object>;
                            var snap = imps.FirstOrDefault(kv => Convert.ToString((kv.Value as Dictionary<string, object>)["n"]).StartsWith("Zainou 'Snapshot' Heavy Assault Missiles", StringComparison.Ordinal));
                            if (snap.Key != null)
                            {
                                psNow.Implants.Add(int.Parse(snap.Key, ic));
                                raw.AppendLine(" + implant " + (snap.Value as Dictionary<string, object>)["n"]);
                                rawOf(fit, "Mjolnir Rage Heavy Assault Missile");
                            }
                            psNow = null;
                        }
                        foreach (var a in f.pvpFight.AppliedBy(fit).Values)
                            raw.AppendLine(string.Format(ic, "  applied {0}: K {1}, log {2:0}, raw {3:0}, {4:0.0} %", a.Name, a.K, a.Log, a.RawSum, a.Pct * 100));
                        int[] n; var tr = f.pvpFight.TargetResist(fit, "Phoenix Navy Issue", out n);
                        raw.AppendLine("  Phoenix Navy Issue resists from the log: " + string.Join(" ", Enumerable.Range(0, 4).Select(k => (double.IsNaN(tr[k]) ? "-" : tr[k].ToString("0.0", ic)) + " (" + n[k] + ")")));
                        // other ships, other weapons: the same code, the DB's classes and traits
                        var others = new[]
                        {
                            "[Vexor Navy Issue, t]\nDrone Damage Amplifier II\nDrone Damage Amplifier II\nMagnetic Field Stabilizer II\n\nHeavy Neutron Blaster II, Void M\nHeavy Neutron Blaster II, Void M\nHeavy Neutron Blaster II, Void M\nHeavy Neutron Blaster II, Void M\n\nHammerhead II x5|Heavy Neutron Blaster II|Hammerhead II|Ogre II",
                            "[Kikimora, t]\nEntropic Radiation Sink II\n\nLight Entropic Disintegrator II, Occult S|Light Entropic Disintegrator II",
                            "[Talos Navy Issue, t]\nMagnetic Field Stabilizer II\nMagnetic Field Stabilizer II\n\nNeutron Blaster Cannon II, Void L\nNeutron Blaster Cannon II, Void L\nNeutron Blaster Cannon II, Void L\nNeutron Blaster Cannon II, Void L\nNeutron Blaster Cannon II, Void L|Neutron Blaster Cannon II",
                            "[Caracal, t]\nBallistic Control System II\nBallistic Control System II\n\nRapid Light Missile Launcher II\nRapid Light Missile Launcher II\nRapid Light Missile Launcher II\nRapid Light Missile Launcher II\nRapid Light Missile Launcher II|Scourge Fury Light Missile|Caldari Navy Scourge Light Missile",
                            "[Ishtar, t]\nDrone Damage Amplifier II\nDrone Damage Amplifier II\nDrone Damage Amplifier II|Garde II|Ogre II|Hobgoblin II",
                            "[Hurricane, t]\nGyrostabilizer II\nGyrostabilizer II\n\n425mm AutoCannon II, Republic Fleet EMP M\n425mm AutoCannon II, Republic Fleet EMP M\n425mm AutoCannon II, Republic Fleet EMP M|425mm AutoCannon II",
                            "[Gila, t]\nBallistic Control System II\n\nRapid Light Missile Launcher II\nRapid Light Missile Launcher II|Scourge Light Missile|Inferno Light Missile|Vespa II",
                            "[Rifter, t]\n200mm AutoCannon II|200mm AutoCannon II",
                        };
                        foreach (var o2 in others)
                        {
                            var parts = o2.Split('|');
                            raw.AppendLine(parts[0].Substring(1, parts[0].IndexOf(',') - 1));
                            foreach (var w in parts.Skip(1)) rawOf(parts[0], w);
                        }
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_raw.txt"), raw.ToString());
                    }
                    atDay(11, 28, "19:14:30"); podSave("dps_pvp_phoenix.png");
                    atDay(11, 28, "19:26:20"); f.DemoAtRecap(); pvpSave("dps_pvp_phoenix_recap.png");
                    // the recap's tips (owner, 29.11.2026): each tip area outlined and numbered, the texts beside it
                    using (var bm = f.Draw())
                    using (var gg = Graphics.FromImage(bm))
                    {
                        var tipList = new System.Text.StringBuilder();
                        int tn = 1;
                        var tfnt = new Font("Segoe UI", 9f, FontStyle.Bold);
                        foreach (var sp in f.spots.Where(x => x.Item1.StartsWith("tip:") || x.Item1.StartsWith("pvp:recap:")).ToList())
                        {
                            var tr2 = sp.Item2;
                            using (var pen = new Pen(Color.FromArgb(200, 0, 220, 255), 1f)) gg.DrawRectangle(pen, tr2.X, tr2.Y, tr2.Width, tr2.Height);
                            using (var bb = new SolidBrush(Color.FromArgb(230, 0, 220, 255))) gg.DrawString(tn.ToString(CultureInfo.InvariantCulture), tfnt, bb, tr2.X + 1, tr2.Y);
                            tipList.AppendLine(tn + " (" + sp.Item1 + ")" + Environment.NewLine + (f.PvpTip(sp.Item1) ?? "-").Replace("\n", Environment.NewLine) + Environment.NewLine);
                            tn++;
                        }
                        bm.Save(Path.Combine(dir, "dps_pvp_recap_tips.png"), System.Drawing.Imaging.ImageFormat.Png);
                        File.WriteAllText(Path.Combine(dir, "dps_pvp_recap_tips.txt"), tipList.ToString());
                    }                    f.DemoPvpLines("Pilot-K", new string[0]); atDay(11, 28, "07:59:00"); podSave("dps_pvp_tholos_noshots.png"); TestCompact(f, true); podSave("dps_pvp_tholos_noshots_mini.png"); TestCompact(f, false);
                    PvpDronesBar = keepDb; PvpFightLines = keepLines;
                    // MY SHIP = the capacitor (owner, 28.11.2026), the pattern of the owner's Tholos fight 28.11 14:09-14:11 (names
                    // replaced): a Gnosis neuts 28 GJ / 6 s and 91 GJ / 12 s, points; the shield booster fails at 48,8 GJ; then a
                    // neut takes 61 of 91, 3 of 28
                    Func<int, string, string, string, string> neutLine = (sec, gj, who, mod) => "[ 2026.11.28 14:" + (9 + sec / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (sec % 60).ToString("00", CultureInfo.InvariantCulture)
                        + " ] (combat) <color=0xffe57f7f><b>" + gj + " GJ</b><color=0x77ffffff><font size=10> energy neutralized </font><b><color=0xffffffff>" + who + "</b><color=0x77ffffff><font size=10> - " + mod + "</font>";
                    var capLines = new List<string>();
                    for (int sec = 47; sec <= 92; sec += 6) capLines.Add(neutLine(sec, "28", "Pilot-G &lt;TICK&gt;(Gnosis)", "Small Gremlin Compact Energy Neutralizer"));
                    for (int sec = 57; sec <= 81; sec += 12) capLines.Add(neutLine(sec, "91", "Pilot-G &lt;TICK&gt;(Gnosis)", "Medium Infectious Scoped Energy Neutralizer"));
                    capLines.Add("[ 2026.11.28 14:10:08 ] (combat) <color=0xffffffff><b>Warp disruption attempt</b> <color=0x77ffffff><font size=10>from</font> <color=0xffffffff><b>Pilot-G &lt;TICK&gt;(Gnosis)</b> <color=0x77ffffff><font size=10>to <b><color=0xffffffff></font>you!");
                    capLines.Add("[ 2026.11.28 14:10:32 ] (notify) Medium Shield Booster II requires 54,0 units of charge. The capacitor has only 48,8 units.");
                    capLines.Add(neutLine(93, "61", "Pilot-G &lt;TICK&gt;(Gnosis)", "Medium Infectious Scoped Energy Neutralizer"));
                    capLines.Add(neutLine(95, "3", "Pilot-G &lt;TICK&gt;(Gnosis)", "Small Gremlin Compact Energy Neutralizer"));
                    capLines.Sort(StringComparer.Ordinal);
                    f.DemoPvp(tholos); f.pvpPilot = null; f.DemoPvpLogs = new List<string> { "Pilot-K" };
                    f.DemoPvpLines("Pilot-K", new string[0]); atDay(11, 28, "14:09:40"); podSave("dps_pvp_cap_idle.png");
                    f.DemoPvpLines("Pilot-K", capLines.Where(l => string.CompareOrdinal(l, "[ 2026.11.28 14:10:20") < 0)); atDay(11, 28, "14:10:20"); podSave("dps_pvp_cap_holds.png");
                    var gang2 = capLines.Where(l => string.CompareOrdinal(l, "[ 2026.11.28 14:10:20") < 0).ToList();
                    for (int sec = 62; sec <= 80; sec += 6) gang2.Add(neutLine(sec, "45", "Pilot-B &lt;TICK&gt;(Rifter)", "Small Energy Neutralizer II"));
                    gang2.Sort(StringComparer.Ordinal);
                    f.DemoPvpLines("Pilot-K", gang2); atDay(11, 28, "14:10:20"); podSave("dps_pvp_cap_over.png");
                    f.DemoPvpLines("Pilot-K", capLines.Where(l => string.CompareOrdinal(l, "[ 2026.11.28 14:10:33") < 0)); atDay(11, 28, "14:10:32"); podSave("dps_pvp_cap_empty.png");
                    TestCompact(f, true); pvpSave("dps_pvp_cap_empty_mini.png"); TestCompact(f, false);
                    f.DemoPvpLines("Pilot-K", capLines); atDay(11, 28, "14:10:44"); podSave("dps_pvp_cap_dry.png");
                    f.DemoPvp(""); f.pvpPilot = null; f.DemoPvpLines("Pilot-K", capLines.Where(l => string.CompareOrdinal(l, "[ 2026.11.28 14:10:20") < 0)); atDay(11, 28, "14:10:20"); podSave("dps_pvp_cap_nofit.png");
                    // mini pods (owner, 01.12.2026): always, ×N modules beside a pod with its icon and group; point ×2, neut ×3, nos ×1
                    var many = new List<Tuple<string, int, int>> { Tuple.Create("point", 2, 2), Tuple.Create("neut", 3, 2), Tuple.Create("nos", 1, 1) };
                    foreach (var side in new[] { "left", "right", "top" })
                    {
                        PvpPodSide = side; f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                        f.DemoPods = many; using (var bm = f.DrawWithPods()) bm.Save(Path.Combine(dir, "dps_pvp_minipods_" + side + ".png"), ImageFormat.Png); f.DemoPods = null;
                    }
                    // drone pods (owner, 30.11.2026): enemy drones on me by size, beside the EWAR pods
                    var drones = new List<Tuple<string, int, int>> { Tuple.Create("point", 1, 1), Tuple.Create("neut", 3, 2), Tuple.Create("drone:light:1", 5, 0), Tuple.Create("drone:medium:2", 3, 0), Tuple.Create("drone:heavy:0", 2, 0), Tuple.Create("drone:sentry:3", 3, 0), Tuple.Create("drone:fighter:-1", 6, 0), Tuple.Create("drone:medium:-1:mutated", 4, 0) };
                    foreach (var side in new[] { "left", "right", "top" })
                    {
                        PvpPodSide = side; f.Draw().Dispose(); f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                        f.DemoPods = drones; using (var bm = f.DrawWithPods()) bm.Save(Path.Combine(dir, "dps_pvp_dronepods_" + side + ".png"), ImageFormat.Png); f.DemoPods = null;
                    }
                    // the drone kinds from the DB: T2, sentry, fighter, a light fighter with only the missile ability (Equite II),
                    // the 4 mutated drones (owner, 01.12.2026: size, no damage type), a drone with no damage (no pod)
                    var dk = new StringBuilder();
                    foreach (var c in new[] { new[] { "Hobgoblin II", "drone:light:1" }, new[] { "Garde II", "drone:sentry:1" }, new[] { "Templar I", "drone:fighter:0" },
                        new[] { "Equite II", "drone:fighter:0" }, new[] { "Light Mutated Drone", "drone:light:-1:mutated" }, new[] { "Medium Mutated Drone", "drone:medium:-1:mutated" },
                        new[] { "Heavy Mutated Drone", "drone:heavy:-1:mutated" }, new[] { "Sentry Mutated Drone", "drone:sentry:-1:mutated" }, new[] { "Stasis Webifier Drone", null } })
                    {
                        var got = PvpFight.DroneKind(c[0]);
                        dk.AppendLine(c[0] + ": " + (got ?? "none") + (got == c[1] ? " PASS" : " FAIL"));
                    }
                    File.WriteAllText(Path.Combine(dir, "dps_pvp_dronepods.txt"), dk.ToString());
                    PvpPodSide = "left";
                    PvpDronesBar = keepDronesBar; PvpFightRecap = keepRecapCard; PvpPodSide = keepPodSide; PvpMyShip = keepMyShip;
                    f.DemoPvpLogs = null; f.pvpPilot = null; f.pvpFight.Clear(); f.DemoNow = keepNow;
                    f.DemoPvp(keepFit); Pvp = keepPvp; Competition = keepComp; PvpTankLayer = keepLayer; f.Size = new Size(f.DesiredWidth, f.DesiredHeight);
                }
                f.DemoSessions = new List<SessionInfo>
                {
                    new SessionInfo { Start = now.AddDays(-1).AddHours(-3), End = now.AddDays(-1), Sites = 14, Isk = 1840000000, Spawns = 5 },
                    new SessionInfo { Start = now.AddDays(-2).AddHours(-2), End = now.AddDays(-2).AddMinutes(-20), Sites = 9, Isk = 1120000000, Spawns = 4, TunedKeys = new List<string> { "sb.cycle_gap_s", "pvp.gap_s" } },   // saved while tuned (1.8.2, B4)
                    new SessionInfo { Start = now.AddDays(-4).AddHours(-1), End = now.AddDays(-4), Sites = 5, Isk = 610000000, Titans = 1 },
                };
                // a long history: the list scrolls; titans and dreadnoughts in their columns
                for (int k = 5; k < 40; k += 2)
                    f.DemoSessions.Add(new SessionInfo { Start = now.Date.AddDays(-k).AddHours(19), End = now.Date.AddDays(-k).AddHours(20.5), Sites = 3 + k % 7, Isk = 90000000L * (3 + k % 7), Spawns = k % 5 == 0 ? 1 : 0, Titans = k % 11 == 0 ? 1 : 0, Dreads = k % 9 == 0 ? 1 : 0 });
                f.sessions = null; f.DemoSettings(true, null, false, "stats"); save(f, "dps_settings_stats.png");
                {
                    // B4 (1.8.2): the TUNED mark after the date, its tip names the keys; in German too (a longer date column)
                    var tsb = new System.Text.StringBuilder();
                    var tspot = f.spots.FirstOrDefault(x => x.Item1.StartsWith("stats:tuned:"));
                    tsb.AppendLine("TUNED mark on the tuned session: " + (tspot != null ? "PASS" : "FAIL"));
                    tsb.AppendLine("its tip: " + (tspot != null ? f.TunedTip(tspot.Item1) : "none") + (tspot != null && (f.TunedTip(tspot.Item1) ?? "").Contains("sb.cycle_gap_s") ? " PASS" : " FAIL"));
                    tsb.AppendLine("TUNED marks: " + f.spots.Count(x => x.Item1.StartsWith("stats:tuned:")));
                    var keepCode = L.Code; L.Code = "de"; f.DemoSettings(true, null, false, "stats"); save(f, "dps_settings_stats_de.png");
                    tsb.AppendLine("German: TUNED mark shown: " + (f.spots.Any(x => x.Item1.StartsWith("stats:tuned:")) ? "PASS" : "FAIL"));
                    L.Code = keepCode; f.DemoSettings(true, null, false, "stats");
                    File.WriteAllText(Path.Combine(dir, "stats_tuned.txt"), tsb.ToString());
                }
                {
                    // C4/C5 (1.8.2): a whole file or the old one; a broken config.json is read from its .bak, and a save over
                    // it keeps that .bak; no .tmp left
                    var cdir = Path.Combine(Path.GetTempPath(), "norns_cfg_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                    Directory.CreateDirectory(cdir);
                    var cp = Path.Combine(cdir, "config.json");
                    Func<string, int> aOf = path => Convert.ToInt32(ConfigStore.Load(path)["a"]);
                    ConfigStore.Save(cp, new Dictionary<string, object> { { "a", 1 } });
                    ConfigStore.Save(cp, new Dictionary<string, object> { { "a", 2 } });
                    bool bak1 = File.Exists(cp + ".bak") && aOf(cp + ".bak") == 1 && aOf(cp) == 2;
                    File.WriteAllText(cp, "{ \"a\": 3, ");
                    bool fromBak = aOf(cp) == 1;
                    ConfigStore.Save(cp, new Dictionary<string, object> { { "a", 4 } });
                    bool kept = aOf(cp) == 4 && aOf(cp + ".bak") == 1;
                    bool noTmp = !File.Exists(cp + ".tmp");
                    ConfigStore.WriteAtomic(Path.Combine(cdir, "s.json"), "{}", null);
                    ConfigStore.WriteAtomic(Path.Combine(cdir, "s.json"), "{\"x\":1}", null);
                    bool sOk = File.ReadAllText(Path.Combine(cdir, "s.json")) == "{\"x\":1}" && !File.Exists(Path.Combine(cdir, "s.json.tmp"));
                    File.WriteAllText(Path.Combine(dir, "config_atomic.txt"),
                        "save keeps the last good file as .bak: " + (bak1 ? "PASS" : "FAIL") + "\r\n" +
                        "a broken config.json is read from .bak: " + (fromBak ? "PASS" : "FAIL") + "\r\n" +
                        "a save over a broken file keeps the good .bak: " + (kept ? "PASS" : "FAIL") + "\r\n" +
                        "no .tmp left: " + (noTmp && sOk ? "PASS" : "FAIL") + "\r\n");
                    try { Directory.Delete(cdir, true); } catch { }
                }
                f.statsScroll = 1000; save(f, "dps_settings_stats_scrolled.png"); f.statsScroll = 0;
                f.hotSpot = "stats:readlogs"; save(f, "dps_settings_stats_readlogs_hover.png"); f.hotSpot = null;
                f.scanNote = L.F("{0} logs: {1} sessions, +{2} ★ +{3} titans +{4} dreads", 167, 2, 1, 1, 0); f.scanNoteUntil = double.MaxValue;
                save(f, "dps_settings_stats_readlogs.png"); f.scanNote = null;
                f.DemoStatFrom = now.Date.AddDays(-9); f.DemoStatTo = now.Date.AddDays(-2); save(f, "dps_settings_stats_period.png");
                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, f.CalendarCard(), 1, Path.Combine(dir, "dps_stats_calendar.png"));
                f.DemoStatFrom = f.DemoStatTo = null; f.statFrom = f.statTo = null;
                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, f.CalendarCard(), 1, Path.Combine(dir, "dps_stats_calendar_all.png"));
                // the quarter picked in one click: the title names it
                var q0 = new DateTime(now.Year, (now.Month - 1) / 3 * 3 + 1, 1);
                f.DemoStatFrom = q0; f.DemoStatTo = q0.AddMonths(3).AddDays(-1); f.DemoSettings(true, null, false, "stats"); save(f, "dps_settings_stats_quarter.png");
                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, f.CalendarCard(), 1, Path.Combine(dir, "dps_stats_calendar_quarter.png"));
                f.DemoStatFrom = f.DemoStatTo = null; f.statFrom = f.statTo = null;
                f.DemoSessions = null;
                f.DemoSettings(true, "page:about", false, "display"); save(f, "dps_settings_display.png");
                EyeComfort = true; HullSaturation = 50; f.ThemeChanged(); f.DemoSettings(true, "eyecomfort", false, "display"); save(f, "palette_settings_display_comfort.png");
                EyeComfort = false; HullSaturation = 30; HullBrightness = 65; f.ThemeChanged(); f.DemoSettings(true, "hull:bright", false, "display"); f.Draw().Dispose();
                f.pageScroll["display"] = 1000; f.DemoSettings(true, "hull:bright", false, "display"); save(f, "palette_settings_display_scrolled.png"); f.pageScroll.Clear(); HullSaturation = 50; HullBrightness = 50; f.ThemeChanged();
                FactionSound = true; f.DemoSettings(true, null, false); f.Draw().Dispose();
                f.pageScroll["general"] = 1000; f.DemoSettings(true, null, false); save(f, "palette_settings_general_scrolled.png"); f.pageScroll.Clear(); FactionSound = false;
                foreach (var hb in new[] { 0, 100 }) { EyeComfort = false; HullSaturation = 50; HullBrightness = hb; f.ThemeChanged(); f.DemoSettings(true, "page:about", false, "display"); save(f, "palette_bright_settings_" + hb + ".png"); }
                EyeComfort = false; HullSaturation = 50; HullBrightness = 50; f.ThemeChanged(); f.DemoSettings(true, "page:about", false, "display");
                {
                    var keepA = PowerAnimName;
                    f.DemoSettings(false, null, false);
                    foreach (var an in PowerAnims.Names) { PowerAnimName = an; f.DemoSeconds = 4.3; save(f, "dps_anim_" + an + ".png"); }
                    // Warp: cruising, then 1.2 s into the fleet's warp (streaks, roll, the rim lit), and 0.6 s after it ended
                    {
                        PowerAnimName = "warp";
                        double wt = 10;
                        using (var wb = new Bitmap(200, 106)) using (var wg = Graphics.FromImage(wb))
                        {
                            Action<bool, double> run = (on, len) => { PowerAnims.FleetWarp = on; for (double e = 0; e < len; e += 0.04) { wt += 0.04; PowerAnims.Draw("warp", "body", wg, new RectangleF(0, 0, 200, 106), wt, BodyTheme.Lamp); } };
                            run(false, 1); f.DemoFleetWarp = false; f.DemoSeconds = wt += 0.04; save(f, "dps_anim_warp_cruise.png");
                            run(true, 1.2); f.DemoFleetWarp = true; f.DemoSeconds = wt += 0.04; save(f, "dps_anim_warp_jump.png");
                            run(false, 0.6); f.DemoFleetWarp = false; f.DemoSeconds = wt += 0.04; save(f, "dps_anim_warp_out.png");
                        }
                        f.DemoFleetWarp = null;
                        // the real signal on the real clock: a fleet warp 2 s ago is a warp; 25 s ago it is over
                        var tr = f.Stats.Tracker; var keepW = tr.LastWarpTime; var keepNow = f.DemoNow; f.DemoNow = null;
                        tr.LastWarpTime = DateTime.UtcNow.AddSeconds(-2);
                        if (!f.FleetInWarp()) throw new Exception("self-test: a fleet warp 2 s ago did not start the Warp animation's jump");
                        tr.LastWarpTime = DateTime.UtcNow.AddSeconds(-(Tune.WarpAnimS.V + 5));
                        if (f.FleetInWarp()) throw new Exception("self-test: the Warp animation's jump did not end after " + Tune.WarpAnimS.V + " s");
                        tr.LastWarpTime = keepW; f.DemoNow = keepNow;
                        sb.AppendLine("warp animation: in step with a fleet warp on the UTC clock: ok");
                    }
                    // the cost of one frame of each, on a display-sized bitmap (the body redraws ~25 times a second)
                    using (var bb = new Bitmap(80, 44))
                    using (var bg = Graphics.FromImage(bb))
                        foreach (var an in PowerAnims.Names)
                        {
                            var sw = System.Diagnostics.Stopwatch.StartNew();
                            for (int fr = 0; fr < 100; fr++) PowerAnims.Draw(an, "bench", bg, new RectangleF(0, 0, 80, 44), fr * 0.04, BodyTheme.Accent);
                            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "power anim {0}: {1:0.00} ms a frame", an, sw.Elapsed.TotalMilliseconds / 100));
                        }
                    PowerAnimName = "cubewave"; f.DemoSettings(true, "anim:warp", false, "display"); save(f, "dps_settings_display_anims.png");
                    PowerAnimName = keepA; f.DemoSeconds = 1.3; f.DemoSettings(true, "page:about", false, "display");
                }
                f.DemoSettings(true, "page:general", false, "about"); save(f, "dps_settings_about.png");
                {   // a tuned value: the Tuning key's flask breathes in the accent (at the top of a breath, and at its bottom)
                    bool keepT = Tune.Enabled; var tp = Tune.All.First(); var keepV = tp.V; var keepDc = f.DemoClock;
                    Tune.Enabled = true; tp.V = tp.Def == tp.Max ? tp.Min : tp.Max;
                    f.DemoClock = TuneBreath / 4; save(f, "dps_settings_tuned.png");
                    f.DemoClock = TuneBreath * 3 / 4; save(f, "dps_settings_tuned_low.png");
                    tp.V = tp.Def; f.DemoClock = TuneBreath / 4; save(f, "dps_settings_untuned.png");
                    Tune.Enabled = keepT; tp.V = keepV; f.DemoClock = keepDc;
                }
                f.DemoAboutView = "credits"; save(f, "dps_settings_about_credits.png");
                f.DemoAboutView = "legal"; save(f, "dps_settings_about_legal.png"); f.DemoAboutView = "news";
                f.DemoSettings(false, null, false);
                f.ShowHoverClose = true; save(f, "dps_hover_close.png"); f.ShowHoverClose = false;
                // the tray: the menu, and the icon in each state (Tray.cs)
                using (var tm = f.DemoTrayMenu()) tm.Save(Path.Combine(dir, "tray_menu.png"), ImageFormat.Png);
                {
                    var keys = new[] { "plain", "follow", "noclient", "update", "alarm-red", "alarm-yellow" };
                    int s0 = SystemInformation.SmallIconSize.Width, z = 4;
                    using (var strip = new Bitmap(keys.Length * (s0 * z + 12), s0 * z + 12))
                    using (var sg = Graphics.FromImage(strip))
                    {
                        sg.Clear(Color.FromArgb(32, 32, 36)); sg.InterpolationMode = InterpolationMode.NearestNeighbor; sg.PixelOffsetMode = PixelOffsetMode.Half;
                        for (int i = 0; i < keys.Length; i++) using (var ib = TrayIcon(keys[i]).ToBitmap()) sg.DrawImage(ib, new Rectangle(6 + i * (s0 * z + 12), 6, s0 * z, s0 * z));
                        strip.Save(Path.Combine(dir, "tray_icons.png"), ImageFormat.Png);
                    }
                }
                f.ShowHoverMin = true; save(f, "dps_hover_minimize.png"); f.ShowHoverMin = false;
                f.ShowHoverMode = true; save(f, "dps_hover_mode.png"); f.ShowHoverMode = false;
                f.ShowHoverFx = true; save(f, "dps_hover_formula.png"); f.ShowHoverFx = false;
                // a commander and a titan in the site: their ticks on the grid, the hull heated
                {
                    var bt = f.Stats.Tracker.BountyTimes;
                    for (int qi = 0; qi < bt.Count; qi++) if (qi % 23 == 5) { f.Stats.DemoSpecial(bt[qi], 1); f.Stats.Tracker.Bounties[qi] = 1875000; } else if (qi % 37 == 11) { f.Stats.DemoSpecial(bt[qi], 2); f.Stats.Tracker.Bounties[qi] = 9000000; }
                    save(f, "dps_commander_titan_ticks.png");
                    // three spawns seen in the last seconds, no bounty from them yet: on the grid at once, after the last tick
                    // (owner, 31.10.2026): a titan, a dreadnought, a faction commander
                    var dn = f.DemoNow.Value;
                    f.Stats.Sightings.Add(new DpsStats.Sighting { Name = "Shadow Serpentis Rear Admiral", Kind = 1, First = dn.AddSeconds(-30), Last = dn.AddSeconds(-2) });
                    f.Stats.Sightings.Add(new DpsStats.Sighting { Name = "Serpentis Dreadnought", Kind = 3, First = dn.AddSeconds(-12), Last = dn.AddSeconds(-1) });
                    f.Stats.Sightings.Add(new DpsStats.Sighting { Name = "Dark Blood Titan", Kind = 2, First = dn.AddSeconds(-5), Last = dn });
                    save(f, "dps_spawns_pending.png");
                    TestCompact(f, true);
                    save(f, "dps_compact_spawns_pending.png");
                    TestCompact(f, false);
                    f.Stats.Sightings.Clear();
                    f.DemoHeat = 0.45; save(f, "dps_titan_heating.png");
                    f.DemoHeat = 1; save(f, "dps_titan_hot.png");
                    f.DemoHeat = null;
                    f.DemoHeatY = 0.45; save(f, "dps_dread_heating.png");
                    f.DemoHeatY = 1; save(f, "dps_dread_hot.png");
                    f.DemoHeatY = null;
                    // compact: one commander and one titan in the site (the other demo spawns' ticks made ordinary)
                    var keepB = f.Stats.Tracker.Bounties.ToList(); int keptC = 0, keptT = 0;
                    long med = keepB.OrderBy(v => v).ElementAt(keepB.Count / 2);
                    for (int qi = 0; qi < bt.Count; qi++)
                    {
                        bool c1 = qi % 23 == 5, t2 = !c1 && qi % 37 == 11;
                        if (c1 && keptC++ == 2) continue;
                        if (t2 && keptT++ == 4) continue;
                        if (c1 || t2) f.Stats.Tracker.Bounties[qi] = med;
                    }
                    TestCompact(f, true);
                    save(f, "dps_compact_commander_titan.png");
                    for (int qi = 0; qi < keepB.Count; qi++) f.Stats.Tracker.Bounties[qi] = keepB[qi];
                    TestCompact(f, false);
                }
                // the damage display for other factions
                foreach (var fa in new[] { "Guristas", "Sleepers", "Rogue Drones", "Angel Cartel" }) { f.Stats.DetectedFaction = fa; save(f, "dps_damage_" + fa.Replace(" ", "_").ToLowerInvariant() + ".png"); }
                f.Stats.DetectedFaction = "Serpentis";
                // smartbombs: 0.2 s after a new cycle replaced a stronger one (the columns ease down)
                var prev = new[] { 1.0, 0.95, 1.0, 0.9, 1.0, 0.85, 0.8 };
                f.DemoSmartbombChange(prev, 0.2); save(f, "dps_sb_change_0.2s.png");
                f.DemoSmartbombChange(f.Stats.Smartbombs(now).Frac, 30);
                var gr = f.GlassRect;
                f.DemoMouse = new Point((int)(gr.Left + gr.Width * 0.35f), (int)(gr.Top + gr.Height * 0.3f)); save(f, "dps_glass_light.png"); f.DemoMouse = null;
                // the settings: the light over the header keys and a wide key, which stay clear
                f.DemoSettings(true, null, false, "data"); f.DemoMouse = new Point((int)(gr.Left + gr.Width * 0.75f), (int)(gr.Top + gr.Height * 0.12f)); save(f, "dps_settings_glass_light.png");
                f.DemoMouse = new Point((int)(gr.Left + gr.Width * 0.4f), (int)(gr.Top + gr.Height * 0.62f)); save(f, "dps_settings_glass_light_keys.png"); f.DemoMouse = null; f.DemoSettings(false, null, false);
                // half the anomaly
                fill(f, 52); save(f, "dps_anomaly_early.png");
            }
            // the anomaly timer: 47 s after a warp with the graph gone quiet, the fade, 3:12 into a site
            using (var f = new DpsForm(pilots5, () => null, true) { DemoNow = now, DemoSeconds = 0.5, DemoFollowing = true })
            {
                f.Stats.DetectedFaction = "Serpentis";
                // the site's lines, then a warp (no hits since): the lines sinking, down, the timer in; then the first
                // hit: the timer out, the lines back
                f.AddDemo(makeDemo(pilots5)); f.AddDemo(makeSmartbombs("Pilot-5"));
                f.DemoQuiet = 0; f.DemoTimerA = 0; save(f, "dps_timer_0_site.png");
                f.Stats.Tracker.PrevWarpTime = now.AddSeconds(-1 - 402);   // a site of 6:42
                f.Stats.Tracker.LastWarpTime = now.AddSeconds(-1);
                f.DemoQuiet = 0.5f; save(f, "dps_timer_1_sinking.png");
                f.DemoQuiet = 1; f.DemoTimerA = 0.45f; f.DemoCount = 0.15f; save(f, "dps_timer_2_fade_in.png");
                f.DemoTimerA = 1; f.DemoCount = 0.5f; save(f, "dps_timer_3_counting.png");
                f.DemoCount = 1; save(f, "dps_timer_3_clear_time.png");
                // the clients gone after a cleared site: no timer (owner, 06.11.2026)
                // through StepQuiet itself: no client for longer than NoClientAfter, a few real frames for the fade
                // the frames' clock driven by hand (40 ms a frame), so the fade runs the same on any PC
                f.DemoNoClients = true; f.DemoTimerA = null; f.DemoQuiet = null; f.DemoClock = 1000; f.noClientSince = 990;
                for (int k = 0; k < 40; k++) { using (f.Draw()) { } f.DemoClock += 0.04; }
                save(f, "dps_timer_noclient.png");
                f.DemoNoClients = null; f.noClientSince = -1; f.hiddenWarp = DateTime.MinValue; f.DemoClock = null; f.DemoTimerA = 1; f.DemoQuiet = 1;
                // a re-warp of 0:48 (no hits between the warps): red, 00:48 at once, then down to 00:00 in real time
                var keepPrev = f.Stats.Tracker.PrevWarpTime;
                f.Stats.Tracker.PrevWarpTime = f.Stats.Tracker.LastWarpTime.AddSeconds(-48); f.DemoRewarp = true;
                f.DemoCount = 0; save(f, "dps_rewarp_0.png");
                f.DemoCount = 0.3f; save(f, "dps_rewarp_1.png");
                f.DemoCount = 0.6f; save(f, "dps_rewarp_2.png");
                f.DemoCount = 1; save(f, "dps_rewarp_3.png");
                f.DemoRewarp = null; f.Stats.Tracker.PrevWarpTime = keepPrev;
                f.DemoTimerA = 0.4f; save(f, "dps_timer_4_first_hit.png");
                f.DemoTimerA = 0; f.DemoQuiet = 0.5f; save(f, "dps_timer_5_back.png");
                f.DemoQuiet = null; f.DemoTimerA = null; f.DemoCount = null;
                f.Stats.Tracker.LastWarpTime = DateTime.MinValue; f.DemoQuiet = 0; f.DemoTimerA = 0; save(f, "dps_sb_line.png");
            }
            // Competition: 4 Thunderchilds shoot the runner (Pilot-5, a Jaguar) about every 8 s each, as in the owner's test of
            // 28.10.2026 (65 a hit, sometimes 61), and the NPCs hit it a little; the Lightning rod module in place of Smartbombs
            using (var f = new DpsForm(pilots5, () => null, true) { DemoNow = now, DemoSeconds = 1.3, DemoFollowing = true })
            {
                var tc = new[] { "Pilot-1", "Pilot-2", "Pilot-3", "Pilot-4" };
                f.AddDemo(makeDemo(tc));
                var rnd = new Random(11); var rod = new List<DmgEvent>();
                for (int i = 0; i < tc.Length; i++)
                    for (double t = 60 - i * 2.1; t >= 0; t -= 7.6 + rnd.NextDouble() * 0.8)
                        if (t > 20 || t < 12) rod.Add(new DmgEvent { T = now.AddSeconds(-t), Pilot = tc[i], Out = true, Quality = "Hits", Other = "Pilot-5[DEMO](Jaguar)", Weapon = "Large Vorton Projector II", Amount = rnd.NextDouble() < 0.75 ? 65 : 61 });
                for (double t = 7.6; t >= 0.5; t -= 2.2 + rnd.NextDouble() * 1.5)
                    rod.Add(new DmgEvent { T = now.AddSeconds(-t), Pilot = "Pilot-5", Out = false, Quality = "Hits", Other = "Core Grand Admiral", Amount = 20 + rnd.Next(25) });
                f.AddDemo(rod.OrderBy(e => e.T).ToList());
                fill(f, 60);
                bool keepC = Competition; var keepR = RunnerResists; double keepRep = RunnerRepair; var keepS = VortonShot;
                Competition = true; RunnerResists = new double[] { 87, 60, 87, 50 }; RunnerRepair = 74.7; VortonShot = new double[] { 1801, 1789 };
                save(f, "dps_competition.png");
                Potato = true; if (f.shell != null) { f.shell.Dispose(); f.shell = null; } save(f, "dps_competition_potato.png");
                Potato = false; if (f.shell != null) { f.shell.Dispose(); f.shell = null; }
                TestCompact(f, true);
                save(f, "dps_competition_compact.png");
                TestCompact(f, false);
                using (var b = f.Draw()) FormulaWindow.SaveDemo(b, RodFormula, 1, Path.Combine(dir, "dps_formula_lightning_rod.png"));
                Competition = keepC; RunnerResists = keepR; RunnerRepair = keepRep; VortonShot = keepS;
            }
            // 2) 3 and 8 pilots, no smartbombs, an empty grid
            using (var f = new DpsForm(pilots3, () => null, true) { DemoNow = now, DemoSeconds = 0.5, DemoFollowing = true })
            {
                f.AddDemo(makeDemo(pilots3));
                save(f, "dps_3pilots.png");
                // the tray menu with tuning on: every item keeps its own text after Opening relabels them (tune1 showed two
                // "Exit" and no "Tuning": the texts were set by index), drawn as it opens
                {
                    bool keepT = Tune.Enabled; Tune.Enabled = true;
                    using (var menu = f.TrayMenu())
                    {
                        typeof(ToolStripDropDown).GetMethod("OnOpening", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(menu, new object[] { new System.ComponentModel.CancelEventArgs() });
                        var texts = string.Join(" | ", menu.Items.OfType<ToolStripMenuItem>().Select(x => x.Text));
                        sb.AppendLine("tray menu (tuning on): " + texts);
                        if (texts != "Show | Settings | Statistics | Compact mode | Potato mode | Tuning | Check for updates | Exit" && L.Code == "en")
                            throw new Exception("Tray menu texts: " + texts);
                        menu.Size = menu.GetPreferredSize(Size.Empty);
                        using (var b = new Bitmap(menu.Width, menu.Height)) { menu.DrawToBitmap(b, new Rectangle(Point.Empty, menu.Size)); b.Save(Path.Combine(dir, "tune_tray_menu.png"), ImageFormat.Png); }
                    }
                    Tune.Enabled = keepT;
                }
                // the band with a tuned value in a test build: TUNED first, the test label cut with "…"
                {
                    var keepLabel = TestLabel; TestLabel = "tune1: Tuning window + Inspector"; Tune.Enabled = true; Tune.SbCycleGapS.V = 7.5;
                    save(f, "tune_band_tuned.png");
                    Tune.SbCycleGapS.V = Tune.SbCycleGapS.Def; Tune.Enabled = false; TestLabel = keepLabel;
                }
            }
            using (var f = new DpsForm(pilots8, () => null, true) { DemoNow = now, DemoSeconds = 0.5, DemoFollowing = true })
            {
                f.AddDemo(makeDemo(pilots8)); f.AddDemo(makeSmartbombs("Pilot-8"));
                fill(f, 140);
                save(f, "dps_8pilots.png");
            }
            // 3) waiting for a combat log: lamp dim, animation still; no EVE client: the lamp flashes red
            using (var f = new DpsForm(new string[0], () => null, true) { DemoNow = now, DemoSeconds = 0, DemoFollowing = false })
            {
                save(f, "dps_waiting.png");
                f.DemoNoClients = true; f.DemoSeconds = 0.035; save(f, "dps_no_clients_flash.png");
                f.DemoSeconds = 4.6; save(f, "dps_no_clients_dark.png");
                // the power display's short circuit: 40 frames, 40 ms apart, cropped and 3x
                {
                    var pr = Rectangle.Round(RectangleF.Inflate(f.PowerRect, f.U(3), f.U(3)));
                    const int n = 40; int z = 3;
                    double t0 = 0; while (ShortLine(t0) == null && t0 < 60) t0 += 0.01; t0 = Math.Max(0, t0 - 0.2);   // from just before the first broken line
                    using (var strip = new Bitmap(pr.Width * z * 8, (pr.Height * z + 18) * (n / 8), PixelFormat.Format32bppArgb))
                    using (var sg = Graphics.FromImage(strip))
                    using (var tf = new Font("Segoe UI", 11, GraphicsUnit.Pixel))
                    {
                        sg.Clear(Color.FromArgb(38, 40, 46)); sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                        for (int i = 0; i < n; i++)
                        {
                            f.DemoSeconds = t0 + i * 0.04;
                            using (var fr = f.Draw())
                            {
                                int cx = (i % 8) * pr.Width * z, cy = (i / 8) * (pr.Height * z + 18);
                                sg.DrawImage(fr, new Rectangle(cx, cy, pr.Width * z, pr.Height * z), pr, GraphicsUnit.Pixel);
                                sg.DrawString((int)Math.Round((t0 + i * 0.04) * 1000) + " ms", tf, Brushes.Gainsboro, cx + 4, cy + pr.Height * z + 2);
                            }
                        }
                        strip.Save(Path.Combine(dir, "power_short_storyboard.png"), ImageFormat.Png);
                    }
                    // the top strip (lamp and both small displays) for 8 s at 40 ms, for an animated preview
                    var top = new Rectangle(0, 0, f.Width, (int)(pr.Bottom + f.U(6)));
                    var fd = Path.Combine(dir, "short_frames"); Directory.CreateDirectory(fd);
                    for (int i = 0; i < 200; i++) { f.DemoSeconds = t0 + i * 0.04; using (var fr = f.Draw()) using (var c = fr.Clone(top, fr.PixelFormat)) c.Save(Path.Combine(fd, i.ToString("000") + ".png"), ImageFormat.Png); }
                    var frames = new StringBuilder();
                    for (int i = 0; i < 125; i++) frames.Append(i == 0 ? "" : ",").Append(ShortLevel(i * 0.04).ToString("0.00", CultureInfo.InvariantCulture));
                    File.WriteAllText(Path.Combine(dir, "power_short_levels.txt"), frames.ToString());
                }
                var lv = new StringBuilder("no-client lamp, 0.05 s steps over one burst: ");
                for (double t = 0; t < 5.2; t += 0.05) lv.Append(AlarmLevel(t) > 0.5 ? "#" : AlarmLevel(t) > 0.05 ? "+" : ".");
                sb.AppendLine(lv.ToString());
            }
            // the client module (Fleet.cs, off by default): a client's live picture on the power display. Here a made-up
            // 16:9 picture (no game pixels), cut to the glass as the live one is; then the lid the live one gets, over it
            using (var pic = new Bitmap(1600, 900))
            {
                using (var pg = Graphics.FromImage(pic))
                {
                    pg.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 1600, 900), Color.FromArgb(8, 14, 30), Color.FromArgb(34, 18, 44), 35f)) pg.FillRectangle(bg, 0, 0, 1600, 900);
                    var rnd = new Random(7);
                    for (int i = 0; i < 500; i++) using (var b = new SolidBrush(Color.FromArgb(rnd.Next(60, 230), 255, 255, 255))) pg.FillEllipse(b, rnd.Next(1600), rnd.Next(900), 3, 3);
                    using (var b = new SolidBrush(Color.FromArgb(196, 116, 64))) pg.FillEllipse(b, 900, 200, 460, 460);
                    using (var b = new SolidBrush(Color.FromArgb(170, 22, 26, 32))) { pg.FillRectangle(b, 30, 70, 380, 760); pg.FillRectangle(b, 1200, 560, 370, 300); }
                    using (var b = new SolidBrush(BodyTheme.Lamp)) pg.FillRectangle(b, 0, 0, 1600, 16);   // cut away with the top
                }
                Action<Bitmap, Rectangle, string> zoom = (fr, r, name) =>
                {
                    using (var z = new Bitmap(r.Width * 4, r.Height * 4))
                    using (var zg = Graphics.FromImage(z))
                    {
                        zg.InterpolationMode = InterpolationMode.NearestNeighbor; zg.PixelOffsetMode = PixelOffsetMode.Half;
                        zg.DrawImage(fr, new Rectangle(0, 0, z.Width, z.Height), r, GraphicsUnit.Pixel);
                        z.Save(Path.Combine(dir, name), ImageFormat.Png);
                    }
                };
                using (var f = new DpsForm(new string[0], () => null, true) { DemoNow = now, DemoSeconds = 0, DemoFollowing = true })
                {
                    var pr = Rectangle.Round(RectangleF.Inflate(f.PowerRect, f.U(6), f.U(6)));
                    f.DemoPreview = pic; f.DemoPreviewName = "Pilot-3";
                    save(f, "dps_fleet_preview.png");
                    using (var fr = f.Draw()) zoom(fr, pr, "dps_fleet_preview_zoom.png");
                    // a name longer than the glass runs by: 6 frames 0.15 s apart, one under another, 4x
                    f.DemoPreviewName = "Pilot-8 With A Long Name";
                    using (var strip = new Bitmap(pr.Width * 4, pr.Height * 4 * 6))
                    {
                        using (var sg = Graphics.FromImage(strip))
                        {
                            sg.InterpolationMode = InterpolationMode.NearestNeighbor; sg.PixelOffsetMode = PixelOffsetMode.Half;
                            for (int i = 0; i < 6; i++)
                            {
                                f.DemoSeconds = i * 0.15;
                                using (var fr = f.Draw()) sg.DrawImage(fr, new Rectangle(0, i * pr.Height * 4, pr.Width * 4, pr.Height * 4), pr, GraphicsUnit.Pixel);
                            }
                        }
                        strip.Save(Path.Combine(dir, "dps_fleet_name_running.png"), ImageFormat.Png);
                    }
                    f.DemoSeconds = 0; f.DemoPreviewName = null;
                    // Carousel without the live picture: the switch to Pilot-4 (SwitchName.cs) at 0.08 / 0.6 / 4.7 / 5.2 s
                    var keepPic = f.DemoPreview; f.DemoPreview = null; f.DemoSwitchName = "Pilot-4";
                    var ages = new[] { 0.08, 0.6, 4.7, 5.2 };
                    using (var strip = new Bitmap(pr.Width * 3, pr.Height * 3 * ages.Length))
                    {
                        using (var sg = Graphics.FromImage(strip))
                        {
                            sg.InterpolationMode = InterpolationMode.NearestNeighbor; sg.PixelOffsetMode = PixelOffsetMode.Half;
                            for (int i = 0; i < ages.Length; i++)
                            {
                                f.DemoSwitchAge = ages[i]; f.DemoSeconds = 2 + ages[i];
                                using (var fr = f.Draw()) sg.DrawImage(fr, new Rectangle(0, i * pr.Height * 3, pr.Width * 3, pr.Height * 3), pr, GraphicsUnit.Pixel);
                            }
                        }
                        strip.Save(Path.Combine(dir, "dps_switch_name.png"), ImageFormat.Png);
                    }
                    f.DemoSwitchAge = 0.6; f.DemoSwitchName = "Pilot-8 With A Long Name"; save(f, "dps_switch_name_long.png");
                    f.DemoSwitchName = null; f.DemoSwitchAge = null; f.DemoPreview = keepPic; f.DemoSeconds = 0;
                    // the client squares right of the body (Dock.cs): five clients, the second in front; eight, the first
                    f.DemoPreviewName = "Pilot-2";
                    f.DemoDock = Enumerable.Range(1, 5).Select(i => "Pilot-" + i).ToList(); f.DemoDockActive = 1;
                    using (var b = f.DrawWithDock()) b.Save(Path.Combine(dir, "dps_dock.png"), ImageFormat.Png);
                    f.DemoDock = Enumerable.Range(1, 8).Select(i => "Pilot-" + i).ToList(); f.DemoDockActive = 0; f.DemoPreviewName = "Pilot-1";
                    using (var b = f.DrawWithDock()) b.Save(Path.Combine(dir, "dps_dock_8.png"), ImageFormat.Png);
                    var keepSide = DockSide;
                    DockSide = "left"; using (var b = f.DrawWithDock()) b.Save(Path.Combine(dir, "dps_dock_left.png"), ImageFormat.Png);
                    DockSide = "top"; using (var b = f.DrawWithDock()) b.Save(Path.Combine(dir, "dps_dock_top.png"), ImageFormat.Png);
                    DockSide = keepSide;
                    f.DemoDock = null; f.DemoPreviewName = null;
                    // the live path: the frame without the picture, the picture where the DWM window lies, the lid over both
                    f.DemoPreview = null;
                    using (var fr = f.Draw())
                    {
                        var area = f.PreviewArea;
                        using (var lid = f.PowerLid(fr, area, "Pilot-3"))
                        using (var g = Graphics.FromImage(fr))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.DrawImage(pic, area, LivePreview.Crop(pic.Size, area.Size), GraphicsUnit.Pixel);
                            g.CompositingMode = CompositingMode.SourceOver;
                            g.DrawImageUnscaled(lid, area.X, area.Y);
                        }
                        zoom(fr, pr, "dps_fleet_lid_zoom.png");
                    }
                }
            }
            // 4) the formula windows over the body: on the way in, and open
            using (var f = new DpsForm(pilots5, () => null, true) { DemoNow = now, DemoSeconds = 1.3, DemoFollowing = true })
            {
                f.AddDemo(makeDemo(pilots5)); f.AddDemo(makeSmartbombs("Pilot-5"));
                fill(f, realTicks.Length);
                using (var b = f.Draw())
                {
                    FormulaWindow.SaveDemo(b, FormulaWindow.Smartbombs, 0.45, Path.Combine(dir, "dps_formula_opening.png"));
                    FormulaWindow.SaveDemo(b, FormulaWindow.Smartbombs, 1, Path.Combine(dir, "dps_formula_smartbombs.png"));
                    FormulaWindow.SaveDemo(b, FormulaWindow.Vorton, 1, Path.Combine(dir, "dps_formula_vorton.png"));
                    FormulaWindow.SaveDemo(b, FormulaWindow.Vorton, 1, Path.Combine(dir, "dps_formula_glass_light.png"), 0, new PointF(0.72f, 0.78f));
                    FormulaWindow.SaveDemo(b, FormulaWindow.Vorton, 1, Path.Combine(dir, "dps_formula_glass_light_close.png"), 0, new PointF(0.82f, 0.12f));   // the close key stays clear
                    sb.AppendLine(FormulaWindow.Bench(b.Size, FormulaWindow.Smartbombs));
                    sb.AppendLine(FormulaWindow.Bench(b.Size, HelpRunner));
                }
            }
            // the owner's log 21:22 - 21:24: after the warp a cut cycle (5,5,10,14,14), one with NPCs dying mid-volley
            // (3,6,9 -> votes 3), then (21) and (7,21,21) -> 7 modules, not 3
            {
                var st = new DpsStats(new[] { "Pilot-1" }) { Thundpack = true };
                var t0 = now.AddSeconds(-60);
                st.Tracker.OnWarp("Pilot-4", t0);
                var cyclesCounts = new[] { new[] { 5, 5, 10, 14, 14 }, new[] { 3, 6, 9 }, new[] { 21 }, new[] { 7, 21, 21 } };
                var evs = new List<DmgEvent>();
                for (int c = 0; c < cyclesCounts.Length; c++)
                    for (int i = 0; i < cyclesCounts[c].Length; i++)
                        for (int h = 0; h < cyclesCounts[c][i]; h++)
                            evs.Add(new DmgEvent { T = t0.AddSeconds(10 + c * 9), Pilot = "Pilot-1", Out = true, Amount = 200, Other = "NPC " + i, Quality = "Hits", Weapon = "Caldari Navy Large Graviton Smartbomb" });
                st.Add(evs, now);
                var rr = st.Smartbombs(now);
                sb.AppendLine("smartbombs after a cut cycle: modules " + rr.Modules);
                if (rr.Modules != 7) throw new Exception("Expected 7 smartbombs after cut cycles, got " + rr.Modules);
            }
            sb.Append(Fleet.SelfTest());
            File.WriteAllText(Path.Combine(dir, "selftest_dps.txt"), sb.ToString());

            if (FormatIsk(38300000) != "38.3 m. isk") throw new Exception("Expected '38.3 m. isk', got '" + FormatIsk(38300000) + "'");
            if (FormatIsk(1250000000) != "1.3 b. isk") throw new Exception("Expected '1.3 b. isk', got '" + FormatIsk(1250000000) + "'");
            if (FormatIsk(45000) != "45.0 k. isk") throw new Exception("Expected '45.0 k. isk', got '" + FormatIsk(45000) + "'");
            if (FormatIsk(0) != "0.0 m. isk") throw new Exception("Expected '0.0 m. isk', got '" + FormatIsk(0) + "'");
            var dmgObj = GameLogParser.ParseLine("[ 2026.10.26 09:11:55 ] (combat) 613 to Pilot-5[DEMO](Nestor) - Large Vorton Projector II - Hits", "Pilot-1");
            if (!(dmgObj is DmgEvent)) throw new Exception("Expected DmgEvent");
            var bEv = GameLogParser.ParseLine("[ 2026.10.26 09:11:48 ] (bounty) 29 250 ISK added to next bounty payout (payment adjusted)", "Pilot-1") as BountyEvent;
            if (bEv == null || bEv.Amount != 29250) throw new Exception("Expected BountyEvent with 29250 ISK");
            var wEv = GameLogParser.ParseLine("[ 2026.10.26 09:09:47 ] (notify) Following Pilot-4 in warp", "Pilot-1") as WarpFollowEvent;
            if (wEv == null || wEv.Leader != "Pilot-4") throw new Exception("Expected WarpFollowEvent with Pilot-4");
        }
    }
}
