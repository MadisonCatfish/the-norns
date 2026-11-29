// Formula.cs - the formula window: a click on a title's function badge opens a small OLED display in a thin rim of the
// hull. It slides in from below with its perspective easing from tilted back to flat, then floats over the body's
// bottom right corner, covering 85 % of it, with a soft shadow under it; the text says in plain words how the number
// and the graph are computed. Its Close key is the body's; Esc closes it too (owner, 27.10.2026).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace TheNorns
{
    class FormulaText
    {
        public string Title, Body;   // Body: English, paragraphs split by "\n" (translated through L.T)
        public float Height = 0.85f;   // the card's height against the main window's
        // a long text scrolls with the wheel at full size instead of shrinking to fit; "# " starts a section heading
        public bool Scroll;
        public string Icon;            // a Material Icons path in place of the function symbol
        public ICardContent Content;   // drawn below the title line in place of the text (the calendar)
        // the mouse moves the card by its title band and its frame (owner, 29.11.2026: the fights' calendar); the place,
        // against the main window, is kept for the next opening while the app runs
        public bool Movable;
        public Point? MovedBy;
        public Action<Point> Moved;   // the owner of the card keeps MovedBy for the next one
    }

    // what a card can show instead of its text: painted into the card's area (card px), with the mouse over it; a click
    // returns true when it changed something
    // a card content that takes the keyboard (the fights' calendar's time fields): true = the key was its
    interface ICardKeys
    {
        bool KeyDown(Keys k);
        bool KeyChar(char c);
    }

    interface ICardContent
    {
        void Paint(Graphics g, RectangleF area, PointF? hover);
        IEnumerable<RectangleF> Keys { get; }   // its keys, card px: the glass dirt stays off them
        bool Click(PointF p);
    }

    class FormulaWindow : Form
    {
        public static readonly FormulaText Vorton = new FormulaText
        {
            Title = "Eff. DPS · Vorton Projector",
            Body = "How much damage your Vorton Projectors actually put on the rats, per second.\n" +
                   "The big number adds up every Vorton hit on NPCs in all your pilots' combat logs over the last 10 seconds and divides it by 10.\n" +
                   "Each line is one pilot: their Vorton damage over the last minute, smoothed a little so a single volley does not spike the curve.\n" +
                   "Effective means what really landed after resists and misses, not the paper DPS of the fit.\n" +
                   "Arcs that jump onto your own fleet, the anchor included, do not count."
        };
        public static readonly FormulaText Smartbombs = new FormulaText
        {
            Title = "Eff. DPS · Smartbombs",
            Body = "How hard each of your smartbombs hits in this site.\n" +
                   "All smartbombs go off together, the log fills with hits, then it goes quiet until the next cycle. A pause longer than 6 seconds ends a cycle.\n" +
                   "The number of modules comes from the log itself: every rat in range takes one hit from each smartbomb, so the hits on one rat show how many fired. After a fleet warp two full cycles have to agree before the columns appear.\n" +
                   "Each column is one module: this cycle's damage against that module's best cycle in this site. A full column is as good as it gets here; a short one means fewer rats in range or rats that died mid-cycle.\n" +
                   "The number on the right is the damage of the last cycle divided by the cycle time, usually about 9 seconds.\n" +
                   "The columns glide from one cycle to the next instead of jumping."
        };

        static FormulaWindow current;
        public static Action<FormulaText> DemoOpen;   // --demo-anim: the card goes to the recording, no window
        public static void Open(Form main, FormulaText text)
        {
            if (DemoOpen != null) { DemoOpen(text); return; }
            if (current != null && !current.IsDisposed) { current.closing = false; current.Close(); }
            current = new FormulaWindow(main, text);
            current.Show(main);
        }

        // ---- geometry: the card is 85 % of the main window and floats out past its bottom right corner ----
        static float U(float v) { return v * Theme.K * DpsForm.UiScale; }
        static float Margin { get { return U(26); } }   // room for the shadow and the perspective
        static SizeF CardSize(Size main, FormulaText t) { return new SizeF(main.Width * 0.85f, main.Height * t.Height); }
        // a card taller than the main window (the fights' calendar on a short PvP window) hangs from its top, not above it
        static PointF CardOffset(Size main, FormulaText t) { var c = CardSize(main, t); return new PointF(main.Width - c.Width + U(12), c.Height > main.Height ? U(12) : main.Height - c.Height + U(12)); }
        static RectangleF CloseIn(SizeF card) { return new RectangleF(card.Width - U(3.5f) - U(9) - U(14.2f), U(3.5f) + U(9), U(14.2f), U(28)); }

        readonly FormulaText text;
        readonly Size cardPx;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer { Interval = 15 };
        Bitmap card;
        bool hoverClose, downClose, closing = true;   // closing: a Close() call runs the closing animation first
        float scroll, maxScroll;   // a scrolling text: how far down it is, and how far it can go
        double closeStart = -1;
        const double OpenSecs = 0.42, CloseSecs = 0.22;

        FormulaWindow(Form main, FormulaText text)
        {
            this.text = text;
            var cs = CardSize(main.Size, text); cardPx = new Size((int)cs.Width, (int)cs.Height);
            var off = CardOffset(main.Size, text);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
            AutoScaleMode = AutoScaleMode.None; KeyPreview = true; Text = L.T(text.Title);
            Size = new Size(cardPx.Width + 2 * (int)Margin, cardPx.Height + 2 * (int)Margin);
            Location = new Point(main.Left + (int)(off.X - Margin), main.Top + (int)(off.Y - Margin));
            this.main = main;
            if (text.Movable && text.MovedBy != null) Location = OnScreen(new Point(main.Left + text.MovedBy.Value.X, main.Top + text.MovedBy.Value.Y));
            timer.Tick += (s, e) => Render();
            timer.Start();
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 /* WS_EX_LAYERED */ | 0x80 /* TOOLWINDOW */; return cp; } }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Render(); }
        protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); if (card != null) card.Dispose(); } base.Dispose(disposing); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (closing && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (closeStart < 0) { closeStart = clock.Elapsed.TotalSeconds; timer.Start(); }
                return;
            }
            if (current == this) current = null;
            base.OnFormClosing(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var k = text.Content as ICardKeys;
            if (k != null && k.KeyDown(e.KeyCode)) { e.Handled = e.SuppressKeyPress = true; Redraw(); return; }
            if (e.KeyCode == Keys.Escape) Close();
        }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            var k = text.Content as ICardKeys;
            if (k != null && k.KeyChar(e.KeyChar)) { e.Handled = true; Redraw(); }
        }

        RectangleF CardRect { get { return new RectangleF(Margin, Margin, cardPx.Width, cardPx.Height); } }
        // the drag: the title band (above its line) and the frame round the glass, not the Close key
        readonly Form main;
        Point? dragFrom; Point dragAt;
        bool DragZone(Point e)
        {
            if (!text.Movable || !CardRect.Contains(e) || CloseRect.Contains(e)) return false;
            var p = new PointF(e.X - Margin, e.Y - Margin);
            return p.Y < CloseIn(cardPx).Bottom + U(8) || !GlassIn(cardPx).Contains(p);
        }
        // at least a third of the card stays on a screen
        Point OnScreen(Point at)
        {
            var r = new Rectangle(at.X + (int)Margin, at.Y + (int)Margin, cardPx.Width, cardPx.Height);
            var wa = Screen.FromRectangle(r).WorkingArea;
            int keepX = cardPx.Width / 3, keepY = (int)U(40);
            int x = Math.Max(wa.Left - cardPx.Width + keepX, Math.Min(wa.Right - keepX, r.X));
            int y = Math.Max(wa.Top, Math.Min(wa.Bottom - keepY, r.Y));
            return new Point(x - (int)Margin, y - (int)Margin);
        }
        RectangleF CloseRect { get { var c = CloseIn(cardPx); c.Offset(Margin, Margin); return c; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84 /* WM_NCHITTEST */)
            {
                var p = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
                m.Result = (IntPtr)(CardRect.Contains(p) ? 1 /* HTCLIENT */ : -1 /* HTTRANSPARENT */);
                return;
            }
            if (m.Msg == 0x20 /* WM_SETCURSOR */ && (short)(m.LParam.ToInt64() & 0xFFFF) == 1)
            {
                Cursor.Current = DpsForm.Pointer; m.Result = (IntPtr)1; return;
            }
            base.WndProc(ref m);
        }
        // the mouse on the card's glass, card px: it lights the dirt there as on the body's screen (owner, 31.10.2026)
        PointF? lightAt;
        PointF? hoverAt;   // a card with content: the mouse over it, card px
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragFrom != null)
            {
                var c = new Point(Left + e.X, Top + e.Y);   // the mouse on the screen (a borderless card: client = window)
                Location = OnScreen(new Point(dragAt.X + c.X - dragFrom.Value.X, dragAt.Y + c.Y - dragFrom.Value.Y));
                if (main != null && !main.IsDisposed) { text.MovedBy = new Point(Left - main.Left, Top - main.Top); if (text.Moved != null) text.Moved(text.MovedBy.Value); }
                Render();
                return;
            }
            if (grip != null) { PullBar(e.Y - Margin); return; }
            var p = new PointF(e.X - Margin, e.Y - Margin);
            lightAt = !DpsForm.Potato && GlassIn(cardPx).Contains(p) ? (PointF?)p : null;
            bool h = CloseRect.Contains(e.Location);
            if (text.Content != null) { hoverAt = p; hoverClose = h; Redraw(); }
            else if (h != hoverClose) { hoverClose = h; Redraw(); } else Render();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); lightAt = null; hoverAt = null; if (hoverClose || downClose || text.Content != null) { hoverClose = downClose = false; Redraw(); } else Render(); }
        // a scrolling card's bar: where the text is (card px), the bar's length, and the mouse's hold on it
        static RectangleF TextArea(Size card)
        {
            var glass = GlassIn(card); float pad = U(12);
            return RectangleF.FromLTRB(glass.Left + pad, CloseIn(card).Bottom + U(8) + U(9), glass.Right - pad, glass.Bottom - pad);
        }
        float BarH { get { var a = TextArea(cardPx); return Math.Max(U(12), a.Height * a.Height / (a.Height + maxScroll)); } }
        float? grip;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseRect.Contains(e.Location)) { downClose = true; Redraw(); return; }
            if (DragZone(e.Location)) { dragFrom = new Point(Left + e.X, Top + e.Y); dragAt = Location; return; }
            var a = TextArea(cardPx); float px = e.X - Margin, py = e.Y - Margin;
            if (text.Scroll && maxScroll > 0 && px >= a.Right - U(8) && px <= a.Right + U(4) && py >= a.Top && py <= a.Bottom)
            {
                float barY = a.Top + (a.Height - BarH) * scroll / maxScroll;
                grip = py >= barY && py <= barY + BarH ? py - barY : BarH / 2;
                PullBar(py);
            }
        }
        void PullBar(float py)
        {
            var a = TextArea(cardPx);
            float s = Math.Max(0, Math.Min(maxScroll, (py - grip.Value - a.Top) / Math.Max(1, a.Height - BarH) * maxScroll));
            if (s != scroll) { scroll = s; Redraw(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragFrom != null) { dragFrom = null; return; }
            if (grip != null) { grip = null; return; }
            bool was = downClose; downClose = false;
            if (!was && e.Button == MouseButtons.Left && text.Content != null) text.Content.Click(new PointF(e.X - Margin, e.Y - Margin));
            Redraw();
            if (was && e.Button == MouseButtons.Left && CloseRect.Contains(e.Location)) Close();
        }
        void Redraw() { if (card != null) { card.Dispose(); card = null; } Render(); }
        // selftest: a drag by the title band, then a drag that starts on the glass (no move); the place kept for the next card
        internal static string TestDrag(Form main, Func<FormulaText> make)
        {
            var r = new System.Text.StringBuilder();
            var w = new FormulaWindow(main, make());
            try
            {
                var at0 = w.Location;
                var title = new Point((int)(w.Margin2 + w.cardPx.Width / 2), (int)(w.Margin2 + U(14)));
                w.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, title.X, title.Y, 0));
                w.OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, title.X - 40, title.Y + 30, 0));
                w.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, title.X - 40, title.Y + 30, 0));
                var at1 = w.Location;
                r.AppendLine("drag by the title, 40 px left, 30 px down: " + (at1.X == at0.X - 40 && at1.Y == at0.Y + 30 ? "PASS" : "FAIL " + at0 + " -> " + at1));
                var glass = new Point((int)(w.Margin2 + w.cardPx.Width / 2), (int)(w.Margin2 + w.cardPx.Height / 2));
                w.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, glass.X, glass.Y, 0));
                w.OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, glass.X + 50, glass.Y + 50, 0));
                r.AppendLine("a press on the calendar's glass does not move it: " + (w.Location == at1 ? "PASS" : "FAIL"));
                w.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, glass.X + 50, glass.Y + 50, 0));
                var w2 = new FormulaWindow(main, make());
                r.AppendLine("the next opening is where it was moved: " + (w2.Location == at1 ? "PASS" : "FAIL " + w2.Location + " vs " + at1));
                w2.Dispose();
                var fixedCard = new FormulaWindow(main, FormulaWindow.Vorton);
                var f0 = fixedCard.Location;
                fixedCard.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, title.X, title.Y, 0));
                fixedCard.OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, title.X - 40, title.Y + 30, 0));
                fixedCard.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, title.X - 40, title.Y + 30, 0));
                r.AppendLine("the formula cards stay where they are: " + (fixedCard.Location == f0 ? "PASS" : "FAIL"));
                fixedCard.Dispose();
            }
            finally { w.Dispose(); }
            return r.ToString();
        }
        float Margin2 { get { return Margin; } }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!text.Scroll) return;
            float s = Math.Max(0, Math.Min(maxScroll, scroll - Math.Sign(e.Delta) * U(24)));
            if (s != scroll) { scroll = s; Redraw(); }
        }

        void Render()
        {
            double t = clock.Elapsed.TotalSeconds, p;
            if (DpsForm.Potato) t += 10;   // Potato mode: no slide in or out, the card just shows and goes
            if (closeStart >= 0)
            {
                p = 1 - Math.Min(1, (t - closeStart) / CloseSecs);
                if (p <= 0) { timer.Stop(); closing = false; Close(); return; }
            }
            else
            {
                p = Math.Min(1, t / OpenSecs);
                if (p >= 1) timer.Stop();
            }
            if (card == null) card = DrawCard(cardPx, text, hoverClose, downClose, scroll, out maxScroll, hoverAt);
            using (var lit = Lit(card, lightAt, text))
            using (var bmp = Frame(lit ?? card, Size, Ease(p))) AppChrome.PresentLayered(this, bmp);
        }

        // the card's glass, in card px
        static RectangleF GlassIn(Size card) { return RectangleF.Inflate(new RectangleF(0, 0, card.Width, card.Height), -U(3.5f), -U(3.5f)); }

        // a copy of the card with the cursor's light on the dirt of its glass; null when there is no light
        static Bitmap Lit(Bitmap card, PointF? light, FormulaText text)
        {
            if (light == null) return null;
            var lit = new Bitmap(card);
            using (var g = Graphics.FromImage(lit))
            {
                var glass = GlassIn(card.Size);
                using (var gp = Theme.Round(glass, U(17 * 0.6f), 0.6f)) g.SetClip(gp);
                // the keys stay clear (owner, 31.10.2026): the close key, and a content's own keys
                g.SetClip(RectangleF.Inflate(CloseIn(card.Size), U(2), U(2)), CombineMode.Exclude);
                if (text.Content != null) foreach (var k in text.Content.Keys) g.SetClip(k, CombineMode.Exclude);
                GlassDirt.Paint(g, glass, light.Value, U(1));
            }
            return lit;
        }

        static double Ease(double p) { p = Math.Max(0, Math.Min(1, p)); return 1 - Math.Pow(1 - p, 3); }

        // the shadow under the card at full strength (alpha only), drawn once per window size: a frame moves and fades it
        static Size shadowSize; static byte[] shadowA;
        static byte[] Shadow(Size window, Size card)
        {
            if (shadowA != null && shadowSize == window) return shadowA;
            int W = window.Width, H = window.Height;
            var a = new byte[W * H];
            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float m = Margin;
                    var sr = new RectangleF(m + U(4), m + U(10), card.Width - U(8), card.Height - U(4));
                    for (int i = 0; i < 6; i++)
                    {
                        var r = RectangleF.Inflate(sr, U(2.5f) * i, U(2.5f) * i);
                        using (var path = Theme.Round(r, U(12) + U(2.5f) * i, 0.6f))
                        using (var b = new SolidBrush(Color.FromArgb(34 - i * 5, 0, 0, 0))) g.FillPath(b, path);
                    }
                }
                var d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                unsafe
                {
                    for (int y = 0; y < H; y++)
                    {
                        byte* row = (byte*)d.Scan0 + y * d.Stride;
                        for (int x = 0; x < W; x++) a[y * W + x] = row[x * 4 + 3];
                    }
                }
                bmp.UnlockBits(d);
            }
            shadowSize = window; shadowA = a;
            return a;
        }

        // premultiplied ARGB pixel helpers: p scaled by k/256, and a + (b - a) * f/256
        static uint Mul(uint p, int k) { return (((p & 0xFF00FF) * (uint)k >> 8) & 0xFF00FF) | ((((p >> 8) & 0xFF00FF) * (uint)k) & 0xFF00FF00); }
        static uint Lerp(uint a, uint b, int f) { return f == 0 ? a : Mul(a, 256 - f) + Mul(b, f); }

        // the whole layered window at animation state e (0 = below and tilted back, 1 = in place): the shadow under the card,
        // then the card copied row by row, each row a little narrower towards the top (a perspective GDI+ can't do in one
        // call; one DrawImage per row cost ~32 ms a frame, the direct copy a few)
        static unsafe Bitmap Frame(Bitmap card, Size window, double e)
        {
            int W = window.Width, H = window.Height, cw = card.Width, ch = card.Height;
            float m = Margin, alpha = (float)Math.Min(1, e * 1.6);
            float dy = (float)((1 - e) * U(70));
            int a256 = (int)(alpha * 256 + 0.5f);
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            var d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var s = card.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                // the shadow: lies under the floating card, lower the higher the card floats
                byte[] sh = Shadow(window, card.Size);
                int sdy = (int)Math.Round(dy * 0.4f);
                for (int y = 0; y < H; y++)
                {
                    uint* row = (uint*)((byte*)d.Scan0 + y * d.Stride);
                    int sy0 = y - sdy;
                    if (sy0 < 0 || sy0 >= H) { for (int x = 0; x < W; x++) row[x] = 0; continue; }
                    for (int x = 0, i = sy0 * W; x < W; x++, i++) row[x] = (uint)(sh[i] * a256 >> 8) << 24;
                }
                bool flat = e >= 0.999;
                float top = flat ? 1 : (float)(0.72 + 0.28 * e), sy = flat ? 1 : (float)(0.88 + 0.12 * e);
                float h = ch * sy, cx = m + cw / 2f, y0 = m + ch - h + dy;
                for (int r = 0; r < (int)Math.Ceiling(h); r++)
                {
                    int ty = (int)(y0 + r);
                    if (ty < 0 || ty >= H) continue;
                    float f = top + (1 - top) * (r / h), w = cw * f;
                    int wi = (int)Math.Round(w), x0 = (int)(cx - w / 2);
                    if (wi <= 0) continue;
                    uint* src = (uint*)((byte*)s.Scan0 + Math.Min(ch - 1, (int)(r / sy)) * s.Stride);
                    uint* dst = (uint*)((byte*)d.Scan0 + ty * d.Stride);
                    float step = (float)cw / wi;
                    for (int i = 0; i < wi; i++)
                    {
                        int tx = x0 + i;
                        if (tx < 0 || tx >= W) continue;
                        float fx = Math.Max(0, Math.Min(cw - 1, (i + 0.5f) * step - 0.5f));
                        int ix = (int)fx, fr = (int)((fx - ix) * 256);
                        uint p = Lerp(src[ix], src[Math.Min(cw - 1, ix + 1)], fr);
                        if (a256 < 256) p = Mul(p, a256);
                        int pa = (int)(p >> 24);
                        dst[tx] = pa == 255 ? p : p + Mul(dst[tx], 256 - pa);
                    }
                }
            }
            finally { card.UnlockBits(s); bmp.UnlockBits(d); }
            return bmp;
        }

        // the card: a thin rim of the hull around a black OLED glass; the title in Orbitron caps, the text in Noto Sans
        // (a Windows font in Ukrainian and Chinese - the embedded fonts have no Cyrillic or CJK), made smaller until it fits
        static Bitmap DrawCard(Size size, FormulaText text, bool hoverClose, bool downClose, float scroll, out float maxScroll, PointF? hover = null)
        {
            maxScroll = 0;
            var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                var all = new RectangleF(0, 0, size.Width, size.Height);
                using (var body = Theme.Round(all, U(20 * 0.6f), 0.6f))
                {
                    using (var b = new SolidBrush(BodyTheme.Hull)) g.FillPath(b, body);
                    using (var lg = new LinearGradientBrush(all, Color.White, Color.Black, 80f))
                    {
                        lg.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(40, 255, 255, 255), Color.FromArgb(5, 255, 255, 255), Color.FromArgb(70, 0, 0, 0) }, Positions = new[] { 0f, 0.45f, 1f } };
                        g.FillPath(lg, body);
                    }
                    var edge = all; edge.Inflate(-0.5f, -0.5f);
                    using (var ep = Theme.Round(edge, U(20 * 0.6f), 0.6f))
                    using (var lg = new LinearGradientBrush(all, Color.FromArgb(80, 255, 255, 255), Color.FromArgb(120, 0, 0, 0), 90f))
                    using (var pen = new Pen(lg, 1f)) g.DrawPath(pen, ep);
                }
                var glass = GlassIn(size);
                using (var gp = Theme.Round(glass, U(17 * 0.6f), 0.6f))
                {
                    using (var b = new SolidBrush(Color.Black)) g.FillPath(b, gp);
                    using (var pen = new Pen(Color.FromArgb(60, 0, 0, 0), U(1))) g.DrawPath(pen, gp);
                }

                var close = CloseIn(size);
                DpsForm.CloseKey(g, close, hoverClose, downClose, U(1));

                // title: the function symbol in the accent, then the section's name
                float pad = U(12), x = glass.Left + pad, ty = close.Top + close.Height / 2;
                var title = L.T(text.Title);
                var tf = DpsForm.TitleFont(title, U(8.8f));   // Orbitron; a Windows or the embedded SC face where it has no glyphs
                var ir = new RectangleF(x, ty - U(5.5f), U(11), U(11));
                using (var ab = new SolidBrush(BodyTheme.Accent)) { if (text.Icon != null) MaterialIcon.Draw(g, text.Icon, ir, ab); else MaterialIcon.DrawSymbol(g, MaterialIcon.Function, ir, ab); }
                using (var tb = new SolidBrush(BodyTheme.Ink))
                    g.DrawString(title.ToUpperInvariant(), tf, tb, new RectangleF(ir.Right + U(6), ty - tf.GetHeight(g) / 2, close.Left - ir.Right - U(12), tf.GetHeight(g) + U(2)),
                        new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                float lineY = close.Bottom + U(8);
                using (var pen = new Pen(Color.FromArgb(34, BodyTheme.Ink), 1f)) g.DrawLine(pen, x, lineY, glass.Right - pad, lineY);
                if (text.Content != null) { text.Content.Paint(g, RectangleF.FromLTRB(x, lineY + U(9), glass.Right - pad, glass.Bottom - pad), hover); return bmp; }

                // the text: the first paragraph brighter and larger (what it is), the rest as plain paragraphs. Translated as
                // a whole, or paragraph by paragraph when only those are in the language file
                var whole = L.T(text.Body);
                var paras = whole != text.Body || L.Code == "en" ? whole.Split('\n') : text.Body.Split('\n').Select(p => p.StartsWith("# ") ? "# " + L.T(p.Substring(2)) : L.T(p)).ToArray();
                var area = RectangleF.FromLTRB(x, lineY + U(9), glass.Right - pad, glass.Bottom - pad);
                bool latin = L.Latin;
                if (text.Scroll) { maxScroll = DrawScrolling(g, paras, area, latin, scroll); return bmp; }
                for (float scale = 1f; scale > 0.6f; scale -= 0.04f)
                {
                    float m = L.TextCovered ? 1 : NornsFonts.MatchSc(FontStyle.Regular, false);   // the same size in every language
                    Font lead = L.TextCovered ? NornsFonts.Body(U(9.6f) * scale) : NornsFonts.Sc(U(9.6f) * scale * m);
                    Font body = L.TextCovered ? NornsFonts.Body(U(8.5f) * scale) : NornsFonts.Sc(U(8.5f) * scale * m);
                    float y = area.Top, gap = U(5.5f) * scale;
                    var heights = new List<float>();
                    for (int i = 0; i < paras.Length; i++) { float hh = g.MeasureString(paras[i], i == 0 ? lead : body, (int)area.Width).Height; heights.Add(hh); y += hh + gap; }
                    if (y - gap <= area.Bottom || scale <= 0.64f)
                    {
                        y = area.Top;
                        using (var lb = new SolidBrush(BodyTheme.Ink)) using (var bb = new SolidBrush(Color.FromArgb(186, 189, 196)))
                            for (int i = 0; i < paras.Length; i++)
                            {
                                g.DrawString(paras[i], i == 0 ? lead : body, i == 0 ? lb : bb, new RectangleF(area.Left, y, area.Width, heights[i] + U(2)));
                                y += heights[i] + gap;
                            }
                        break;
                    }
                }
            }
            return bmp;
        }

        // a scrolling text at full size: section headings ("# ") in Orbitron caps, a thin bar on the right shows where it is;
        // returns how far it can scroll
        static float DrawScrolling(Graphics g, string[] paras, RectangleF area, bool latin, float scroll)
        {
            float m = L.TextCovered ? 1 : NornsFonts.MatchSc(FontStyle.Regular, false);
            Font lead = L.TextCovered ? NornsFonts.Body(U(9.6f)) : NornsFonts.Sc(U(9.6f) * m);
            Font body = L.TextCovered ? NornsFonts.Body(U(8.5f)) : NornsFonts.Sc(U(8.5f) * m);
            Font head = latin ? NornsFonts.Screen(U(7)) : L.TextCovered ? new Font(L.SysFamily, U(7) * NornsFonts.Match(L.SysFamily, FontStyle.Bold, true), FontStyle.Bold, GraphicsUnit.Pixel)
                : NornsFonts.Sc(U(7) * NornsFonts.MatchSc(FontStyle.Bold, true), FontStyle.Bold);
            float gap = U(5.5f), textW = area.Width - U(8);
            var heights = new float[paras.Length]; float total = 0;
            for (int i = 0; i < paras.Length; i++)
            {
                bool h = paras[i].StartsWith("# ");
                heights[i] = h ? head.GetHeight(g) + U(6) : g.MeasureString(paras[i], i == 0 ? lead : body, (int)textW).Height;
                total += heights[i] + gap + (h && i > 0 ? U(6) : 0);
            }
            float max = Math.Max(0, total - gap - area.Height);
            scroll = Math.Min(scroll, max);
            var st = g.Save();
            g.SetClip(area);
            float y = area.Top - scroll;
            using (var lb = new SolidBrush(BodyTheme.Ink)) using (var bb = new SolidBrush(Color.FromArgb(186, 189, 196))) using (var hb = new SolidBrush(BodyTheme.Accent))
            using (var lp = new Pen(Color.FromArgb(34, BodyTheme.Ink), 1f))
                for (int i = 0; i < paras.Length; i++)
                {
                    if (paras[i].StartsWith("# "))
                    {
                        if (i > 0) y += U(6);
                        g.DrawString(paras[i].Substring(2).ToUpperInvariant(), head, hb, area.Left, y, StringFormat.GenericTypographic);
                        g.DrawLine(lp, area.Left, y + head.GetHeight(g) + U(3), area.Left + textW, y + head.GetHeight(g) + U(3));
                    }
                    else g.DrawString(paras[i], i == 0 ? lead : body, i == 0 ? lb : bb, new RectangleF(area.Left, y, textW, heights[i] + U(2)));
                    y += heights[i] + gap;
                }
            g.Restore(st);
            if (max > 0)
            {
                DpsForm.PaintScrollBar(g, area, area.Right, scroll, max, U(1));
            }
            if (!latin && L.TextCovered) head.Dispose();   // the embedded fonts are shared
            return max;
        }

        // selftest: the main window's image with the formula window over it at animation state p, on a dark backdrop
        public static void SaveDemo(Bitmap main, FormulaText text, double p, string path, float scroll = 0, PointF? light = null)
        {
            Point at;
            using (var bmp = Demo(main, text, p, scroll, light == null ? (PointF?)null : new PointF(-light.Value.X, -light.Value.Y), null, Color.FromArgb(38, 40, 46), out at)) bmp.Save(path, ImageFormat.Png);
        }

        // the main window's image with the card over it at animation state p, on `back` (transparent for the site's
        // animations); light and hover in card px (light negative: a share of the card's size); `at`: the card's top-left
        public static Bitmap Demo(Bitmap main, FormulaText text, double p, float scroll, PointF? light, PointF? hover, Color back, out Point at)
        {
            float maxScroll;
            var cs = CardSize(main.Size, text); var size = new Size((int)cs.Width, (int)cs.Height);
            var off = CardOffset(main.Size, text);
            float m = Margin, o = U(30);
            var win = new Size(size.Width + 2 * (int)m, size.Height + 2 * (int)m);
            int W = (int)(o + Math.Max(main.Width, off.X - m + win.Width) + o / 2), H = (int)(o + Math.Max(main.Height, off.Y - m + win.Height) + o / 2);
            at = new Point((int)(o + off.X), (int)(o + off.Y));
            if (light != null && light.Value.X < 0) light = new PointF(size.Width * -light.Value.X, size.Height * -light.Value.Y);
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            using (var card = DrawCard(size, text, false, false, scroll, out maxScroll, hover))
            using (var lit = Lit(card, light, text))
            using (var frame = Frame(lit ?? card, win, Ease(p)))
            {
                g.Clear(back);
                g.DrawImageUnscaled(main, (int)o, (int)o);
                if (p > 0) g.DrawImageUnscaled(frame, (int)(o + off.X - m), (int)(o + off.Y - m));
            }
            return bmp;
        }
        // --demo-anim: the card's size and its close key (card px)
        public static Size DemoCardSize(Size main, FormulaText t) { var c = CardSize(main, t); return new Size((int)c.Width, (int)c.Height); }
        public static RectangleF DemoCloseRect(Size main, FormulaText t) { return CloseIn(DemoCardSize(main, t)); }
        // where the main window lies in Demo's picture
        public static int DemoInset { get { return (int)U(30); } }

        // selftest: the average time of one animation frame (the frame and its HBITMAP for the layered window)
        public static string Bench(Size main, FormulaText text)
        {
            float maxScroll;
            var cs = CardSize(main, text); var size = new Size((int)cs.Width, (int)cs.Height);
            var win = new Size(size.Width + 2 * (int)Margin, size.Height + 2 * (int)Margin);
            using (var card = DrawCard(size, text, false, false, 0, out maxScroll))
            {
                const int n = 28;
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < n; i++)
                    using (var f = Frame(card, win, Ease(i / (double)n)))
                    {
                        IntPtr h = f.GetHbitmap(Color.FromArgb(0)); DeleteObject(h);
                    }
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "formula frame {0}x{1} ({2}): {3:0.0} ms",
                    win.Width, win.Height, text.Title, sw.Elapsed.TotalMilliseconds / n);
            }
        }
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    }
}
