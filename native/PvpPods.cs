// PvpPods.cs - PvP mode: the EWAR pods beside the body (Figma "The Norn", section 10, "PvP / EWAR pods · on the hull").
// A pod = one group of enemy modules on my ship (PvpFight.Pods): scram and point ×N pilots, neut and nos ×N modules. A mini
// pod beside it, away from the body (owner, 28.11.2026): a person icon and the pilots, only when 2 pilots or more put
// that module group on me. Its place is always kept: the pods do not move. Only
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
        float MiniW { get { return U(27); } }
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
        static bool ShowMini(Tuple<string, int, int> p) { return p.Item3 >= 2; }   // owner, 28.11.2026: only from 2 pilots, every pod
        // where the pods lie from the body's top left corner; past the client squares on their side
        Point PodsOffset(Size d)
        {
            int m = (int)U(2), away = (int)U(5), midX = (Width - d.Width) / 2, midY = (Height - d.Height) / 2;
            bool squares = DockSide == PvpPodSide && (DemoDock != null ? DemoDock.Count > 0 : dock != null && dock.Visible);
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

        static string PodLabel(string kind) { return kind == "scram" ? L.T("Scram") : kind == "point" ? L.T("Point") : kind == "neut" ? L.T("Neut") : L.T("Nos"); }
        static string PodIcon(string kind) { return kind == "scram" || kind == "point" ? MaterialIcon.PushPin : kind == "neut" ? MaterialIcon.Bolt : MaterialIcon.Refresh; }

        // a pod: the body's steel round a dark screen; the icon, the group and ×N; tackle in red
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
                    if (ShowMini(pods[i]))
                    {
                        // the mini pod: a person and the pilots
                        var ms = PodShell(g, MiniCell(i));
                        float mic = U(7), mcy = ms.Top + ms.Height / 2;
                        using (var b = new SolidBrush(col)) MaterialIcon.Draw(g, MaterialIcon.Person, new RectangleF(ms.Left + U(3.5f), mcy - mic / 2, mic, mic), b);
                        var mn = pods[i].Item3.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        var mnf = NornsFonts.Screen(U(5.6f));
                        float mnw = g.MeasureString(mn, mnf, 1000, StringFormat.GenericTypographic).Width;
                        using (var b = new SolidBrush(col)) g.DrawString(mn, mnf, b, ms.Right - U(3.5f) - mnw, mcy - mnf.GetHeight(g) / 2, StringFormat.GenericTypographic);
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
                    using (var b = new SolidBrush(col)) MaterialIcon.Draw(g, PodIcon(pods[i].Item1), new RectangleF(screen.Left + U(4), cy - ic / 2, ic, ic), b);
                    var t = PodLabel(pods[i].Item1).ToUpperInvariant();
                    var f = TitleFont(t, U(5.4f));
                    using (var b = new SolidBrush(col)) g.DrawString(t, f, b, screen.Left + U(4) + ic + U(3), cy - f.GetHeight(g) / 2, StringFormat.GenericTypographic);
                    var n = "×" + pods[i].Item2;
                    var nf = NornsFonts.Screen(U(5.6f));
                    float nw = g.MeasureString(n, nf, 1000, StringFormat.GenericTypographic).Width;
                    using (var b = new SolidBrush(col)) g.DrawString(n, nf, b, screen.Right - U(4) - nw, cy - nf.GetHeight(g) / 2, StringFormat.GenericTypographic);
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
