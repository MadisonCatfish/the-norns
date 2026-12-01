// PvpPods.cs - PvP mode: the EWAR pods beside the body (Figma "The Norn", section 10, "PvP / EWAR pods · on the hull").
// A pod = one group of enemy modules on my ship (PvpFight.Pods): scram and point ×N pilots, neut and nos ×N modules. A mini
// pod beside it, away from the body, always (owner, 01.12.2026): ×N, the modules of that group on me (the pod itself has
// only the icon and the group); the pilots no longer show. Drone pods the same: size in the pod, ×N drones in the mini. Only
// what the client writes to the log: scram, point, neut, nos. Web, ECM, damp, TD, TP are never in the log (owner's logs
// 28.11.2026, both the webbed and the webbing pilot): no pod for them (owner: not expected). The pods are a
// column at the left or the right of the body, or a row above it (Settings -> Modes -> PvP; config "pvp_pods"); on the
// side of the client squares (Dock.cs) they go out past them. A layered window that never takes the front from EVE.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace TheNorns
{
    partial class DpsForm
    {
        public static readonly string[] PodSides = { "left", "top", "right" };
        public static string PvpPodSide = PodSides.Contains(AppSetting("pvp_pods") as string) ? (string)AppSetting("pvp_pods") : "left";
        ClientDock podsWin;
        string podsShown;
        public List<Tuple<string, int, int>> DemoPods;   // selftest: the pods to draw beside the body

        float PodW { get { return U(58); } }
        float PodH { get { return U(17); } }
        float PodGap { get { return U(4); } }
        float MiniW { get { return U(21); } }   // only ×N (owner, 01.12.2026: no person icon)
        bool PodRow { get { return PvpPodSide == "top"; } }
        // the pod and its mini pod: column left (mini at the left, away from the body), column right (mini at the right),
        // row on top (mini above)
        RectangleF PodCell(int i)
        {
            float m = U(2);
            if (PodRow) return new RectangleF(m + i * (PodW + PodGap), m + PodH + PodGap, PodW, PodH);
            float x = PvpPodSide == "left" ? m + MiniW + PodGap : m;
            return new RectangleF(x, m + i * (PodH + PodGap), PodW, PodH);
        }
        RectangleF MiniCell(int i)
        {
            var r = PodCell(i);
            if (PodRow) return new RectangleF(r.Left + (PodW - MiniW) / 2, r.Top - PodGap - PodH, MiniW, PodH);
            return PvpPodSide == "left" ? new RectangleF(r.Left - PodGap - MiniW, r.Top, MiniW, PodH) : new RectangleF(r.Right + PodGap, r.Top, MiniW, PodH);
        }
        Size PodsSize(int n)
        {
            var r = PodCell(n - 1); var mc = MiniCell(n - 1);
            return new Size((int)Math.Ceiling(Math.Max(r.Right, mc.Right) + U(2)), (int)Math.Ceiling(Math.Max(r.Bottom, mc.Bottom) + U(2)));
        }
        // where the pods lie from the body's top left corner. Carousel on: its client squares are always the first row by
        // the hull and the pods the next one on that side (owner, 30.11.2026). The row is kept while Carousel is on, also
        // when the squares are hidden for a moment (no client yet), so the pods do not jump when the squares come.
        Point PodsOffset(Size d)
        {
            int m = (int)U(2), away = (int)U(5), midX = (Width - d.Width) / 2, midY = (Height - d.Height) / 2;
            bool squares = DockSide == PvpPodSide && (DemoDock != null ? DemoDock.Count > 0 : !SelfTesting && fleet != null);
            if (squares) away += (int)((DockSide == "top" ? DockSquareH : DockSquare) + U(5));
            if (PvpPodSide == "left") return new Point(-away - d.Width + m, midY);
            if (PodRow) return new Point(midX, -away - d.Height + m);
            return new Point(Width + away - m, midY);
        }

        // every body frame in PvP mode: the pods follow the body and the fight
        void SyncPods()
        {
            var pods = Pvp && !settingsOpen && Visible && PvpLogPilot() != null && !pvpFight.Idle(DemoNow ?? DateTime.UtcNow) ? pvpFight.Pods(DemoNow ?? DateTime.UtcNow) : null;
            if (pods == null || pods.Count == 0) { if (podsWin != null && podsWin.Visible) podsWin.Hide(); podsShown = null; return; }
            var off = PodsOffset(PodsSize(pods.Count));
            var at = new Point(Left + off.X, Top + off.Y);
            string key = string.Join("|", pods.Select(p => p.Item1 + p.Item2 + "p" + p.Item3)) + "/" + at + "/" + UiScale + "/" + PvpPodSide;
            if (podsWin == null)
            {
                podsWin = new ClientDock();
                LocationChanged += (s, e) => SyncPods();
                VisibleChanged += (s, e) => SyncPods();
            }
            if (!podsWin.Visible) { podsWin.Location = at; podsWin.Show(this); podsShown = null; }
            if (key == podsShown) return;
            podsShown = key;
            podsWin.Location = at;
            using (var b = DrawPods(pods)) { podsWin.Size = b.Size; AppChrome.PresentLayered(podsWin, b); }
        }

        // a drone pod (owner, 30.11.2026): the drone icon of its size in its damage type's colour and the size; its mini pod: ×N drones
        static bool IsDronePod(string kind) { return kind.StartsWith("drone:"); }
        static string DronePodPart(string kind, int i) { var p = kind.Split(':'); return p.Length > i ? p[i] : ""; }
        static string DronePodSize(string kind) { var c = DronePodPart(kind, 1); return c == "light" ? L.T("Light") : c == "medium" ? L.T("Medium") : c == "heavy" ? L.T("Heavy") : c == "sentry" ? L.T("Sentry") : c == "fighter" ? L.T("Fighter") : L.T("Drones"); }
        static string DronePodIcon(string kind) { var c = DronePodPart(kind, 1); return c == "medium" ? MaterialIcon.DroneMedium : c == "heavy" ? MaterialIcon.DroneHeavy : c == "sentry" ? MaterialIcon.DroneSentry : c == "fighter" ? MaterialIcon.DroneFighter : MaterialIcon.DroneLight; }
        // the drone's shape fitted to the icon's place: as tall as the other pods' icons, up to 1.5 times as wide (the
        // shapes use the middle of their 24 grid, so drawn on it a light drone was a speck)
        static GraphicsPath DroneIconPath(string kind, RectangleF r)
        {
            var p = MaterialIcon.CreatePath(DronePodIcon(kind), new RectangleF(0, 0, 24, 24));
            p.FillMode = FillMode.Winding;
            var bb = p.GetBounds(); float k = Math.Min(r.Height / bb.Height, r.Height * 1.5f / bb.Width);
            using (var m = new Matrix()) { m.Translate(r.Left + r.Width / 2, r.Top + r.Height / 2); m.Scale(k, k); m.Translate(-(bb.Left + bb.Width / 2), -(bb.Top + bb.Height / 2)); p.Transform(m); }
            return p;
        }
        // the damage type's colour (the NPC damage display's); none in the DB: the screen's ink
        static Color DronePodColour(string kind) { int k; return int.TryParse(DronePodPart(kind, 2), out k) && k >= 0 && k <= 3 ? DamageColor((Dmg)k) : BodyTheme.Ink; }
        static string PodLabel(string kind) { if (IsDronePod(kind)) return DronePodSize(kind); return kind == "scram" ? L.T("Scram") : kind == "point" ? L.T("Point") : kind == "neut" ? L.T("Neut") : L.T("Nos"); }
        static string PodIcon(string kind) { return kind == "scram" || kind == "point" ? MaterialIcon.PushPin : kind == "neut" ? MaterialIcon.Bolt : MaterialIcon.Refresh; }

        // a pod: the body's steel round a dark screen; the icon and the group; its mini pod: ×N; tackle in red
        public Bitmap DrawPods(List<Tuple<string, int, int>> pods)
        {
            var sz = PodsSize(pods.Count);
            var bmp = new Bitmap(sz.Width, sz.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < pods.Count; i++)
                {
                    bool tackle = pods[i].Item1 == "scram" || pods[i].Item1 == "point";
                    var col = tackle ? AlarmRed : BodyTheme.Ink;
                    {
                        // the mini pod, always (owner, 01.12.2026): ×N - the modules of that EWAR group on me, or the drones of
                        // that size and damage type; centred, no icon. The pilots no longer show.
                        var ms = PodShell(g, MiniCell(i));
                        float mcy = ms.Top + ms.Height / 2;
                        var mn = "×" + pods[i].Item2.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        var mnf = NornsFonts.Screen(U(5.6f));
                        float mnw = g.MeasureString(mn, mnf, 1000, StringFormat.GenericTypographic).Width;
                        using (var b = new SolidBrush(col)) g.DrawString(mn, mnf, b, ms.Left + (ms.Width - mnw) / 2, mcy - mnf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                        PodEdge(g, MiniCell(i));
                    }
                    var r = PodCell(i);
                    using (var p = Round(r, 8))
                    {
                        using (var b = new SolidBrush(BodyTheme.Hull)) g.FillPath(b, p);
                        if (!Potato)
                            using (var lg = new LinearGradientBrush(r, Color.White, Color.Black, 80f))
                            {
                                lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(36, 255, 255, 255), Color.FromArgb(5, 255, 255, 255), Color.FromArgb(66, 0, 0, 0) }, Positions = new[] { 0f, 0.45f, 1f } };
                                g.FillPath(lg, p);
                            }
                    }
                    var screen = RectangleF.Inflate(r, -U(2.6f), -U(2.6f));
                    using (var p = Round(screen, 6)) using (var b = new SolidBrush(Color.FromArgb(10, 11, 13))) g.FillPath(b, p);
                    float ic = U(7), cy = screen.Top + screen.Height / 2;
                    var icr = new RectangleF(screen.Left + U(4), cy - ic / 2, ic, ic);
                    // a drone pod: the drone of its size, in its damage type's colour (owner, 30.11.2026)
                    if (IsDronePod(pods[i].Item1)) using (var b = new SolidBrush(DronePodColour(pods[i].Item1))) using (var dp = DroneIconPath(pods[i].Item1, icr)) g.FillPath(b, dp);
                    else using (var b = new SolidBrush(col)) MaterialIcon.Draw(g, PodIcon(pods[i].Item1), icr, b);
                    // the pod: the icon and the group only; its count is in the mini pod (owner, 01.12.2026)
                    var t = PodLabel(pods[i].Item1).ToUpperInvariant();
                    // a long word (FIGHTER, a translation) gets smaller until it fits the screen (owner, 30.11.2026)
                    float tx = screen.Left + U(4) + ic + U(3), room = screen.Right - U(4) - tx, tsz = U(5.4f);
                    var f = TitleFont(t, tsz);
                    while (tsz > U(4) && g.MeasureString(t, f, 1000, StringFormat.GenericTypographic).Width > room) f = TitleFont(t, tsz -= U(0.2f));
                    using (var b = new SolidBrush(col)) g.DrawString(t, f, b, tx, cy - f.GetHeight(g) / 2, StringFormat.GenericTypographic);
                    var edge = r; edge.Inflate(-0.5f, -0.5f);
                    using (var ep = Round(edge, 8))
                    using (var lg = new LinearGradientBrush(r, Color.FromArgb(70, 255, 255, 255), Color.FromArgb(115, 0, 0, 0), 90f))
                    using (var pen = new Pen(lg, 1f))
                        g.DrawPath(pen, ep);
                }
            }
            return bmp;
        }

        // a pod's steel and its dark screen; returns the screen
        RectangleF PodShell(Graphics g, RectangleF r)
        {
            using (var p = Round(r, 8))
            {
                using (var b = new SolidBrush(BodyTheme.Hull)) g.FillPath(b, p);
                if (!Potato)
                    using (var lg = new LinearGradientBrush(r, Color.White, Color.Black, 80f))
                    {
                        lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(36, 255, 255, 255), Color.FromArgb(5, 255, 255, 255), Color.FromArgb(66, 0, 0, 0) }, Positions = new[] { 0f, 0.45f, 1f } };
                        g.FillPath(lg, p);
                    }
            }
            var screen = RectangleF.Inflate(r, -U(2.6f), -U(2.6f));
            using (var p = Round(screen, 6)) using (var b = new SolidBrush(Color.FromArgb(10, 11, 13))) g.FillPath(b, p);
            return screen;
        }
        void PodEdge(Graphics g, RectangleF r)
        {
            var edge = r; edge.Inflate(-0.5f, -0.5f);
            using (var ep = Round(edge, 8))
            using (var lg = new LinearGradientBrush(r, Color.FromArgb(70, 255, 255, 255), Color.FromArgb(115, 0, 0, 0), 90f))
            using (var pen = new Pen(lg, 1f))
                g.DrawPath(pen, ep);
        }

        // selftest: the body with its pods (and the client squares, when set) beside it, as on the screen
        public Bitmap DrawWithPods()
        {
            var body = DrawWithDock();
            if (DemoPods == null || DemoPods.Count == 0) return body;
            using (body)
            using (var d = DrawPods(DemoPods))
            {
                var o = PodsOffset(d.Size);
                // DrawWithDock moved the body over when the squares are left of it or above
                int dx = 0, dy = 0;
                if (DemoDock != null && DemoDock.Count > 0) { var dd = DockSize(Math.Min(DockMax, DemoDock.Count)); var doff = DockOffset(dd); dx = Math.Max(0, -doff.X); dy = Math.Max(0, -doff.Y); }
                int bx = Math.Max(dx, -o.X), by = Math.Max(dy, -o.Y);
                var all = new Bitmap(Math.Max(bx - dx + body.Width, bx + o.X + d.Width), Math.Max(by - dy + body.Height, by + o.Y + d.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(all)) { g.DrawImageUnscaled(body, bx - dx, by - dy); g.DrawImageUnscaled(d, bx + o.X, by + o.Y); }
                return all;
            }
        }
    }
}
