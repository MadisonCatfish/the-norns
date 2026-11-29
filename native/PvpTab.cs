// PvpTab.cs - Settings -> Modes -> PvP (owner, 28.11.2026: PvP is the third mode on the Modes page, not a tab of its
// own; Figma "The Norn", section 10, row "Settings · Modes · PvP"). Modes.cs draws this under the lamps when PvP is
// the mode.
// The player's own ship comes from a fit pasted here (EFT text, as the game's Fitting window exports it). Skills and
// implants for the raw damage come from ESI (Esi.cs) when the character logged in under SKILLS; else all skills at V.
// The text is kept in config.json "app": "pvp_fit"; its resists and HP come from PvpFit.cs (pvp_db.json), worked out
// off the UI thread (the database is 1.7 MB of JSON). The two HUD switches below it: the drones bar (off by default)
// and the fight recap card after a fight (on). Input is a paste only: the Paste key, a click on the field, or Ctrl+V
// while the PvP mode's settings are open and no fit is read (a fit read shows no Paste key: Clear first). The PvP HUD itself is not in the app yet.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace TheNorns
{
    partial class DpsForm
    {
        const int PvpFitMax = 20000;   // characters: a fit is far below this; longer text is not a fit
        public static string PvpFitText = Convert.ToString(AppSetting("pvp_fit") ?? "");
        public static bool PvpDronesBar = AppSetting("pvp_drones_bar") is bool && (bool)AppSetting("pvp_drones_bar");
        public static bool PvpFightRecap = !(AppSetting("pvp_fight_recap") is bool) || (bool)AppSetting("pvp_fight_recap");
        // the MY SHIP block (the fit's resists against the types hitting me) on the PvP screen; on by default (owner, 28.11.2026: optional)
        public static bool PvpMyShip = !(AppSetting("pvp_my_ship") is bool) || (bool)AppSetting("pvp_my_ship");
        // the fight's lines under it: DPS in / out, capacitor, reps, spool-up; on by default (owner, 28.11.2026: optional too)
        public static bool PvpFightLines = !(AppSetting("pvp_fight_lines") is bool) || (bool)AppSetting("pvp_fight_lines");

        // the result of the text pvpFor (null: none yet); pvpBusy = the text being worked out now
        string pvpFor, pvpBusy, pvpErr, pvpPasteErr;
        FitResult pvpRes, pvpAct;
        int pvpSeq;
        bool pvpOpen;   // the read fit's text unfolded under its field

        // a click on the PvP settings (Activate); false = not ours
        bool ActivatePvp(string id)
        {
            if (!id.StartsWith("pvp:")) return false;
            if (ActivatePvpHud(id)) return true;   // the screen's log pick, the tank layer (PvpHud.cs)
            if (id == "pvp:paste" || id == "pvp:field") PastePvpFit();
            else if (id == "pvp:unfold") pvpOpen = !pvpOpen;
            else if (id == "pvp:clear") { PvpFitText = ""; pvpPasteErr = null; pvpOpen = false; SaveApp("pvp_fit", ""); PvpTankLayer = -1; SaveApp("pvp_tank_layer", -1); }
            else if (id == "pvp:drones") { PvpDronesBar = !PvpDronesBar; SaveApp("pvp_drones_bar", PvpDronesBar); }
            else if (id == "pvp:myship") { PvpMyShip = !PvpMyShip; SaveApp("pvp_my_ship", PvpMyShip); }
            else if (id == "pvp:lines") { PvpFightLines = !PvpFightLines; SaveApp("pvp_fight_lines", PvpFightLines); }
            else if (id == "pvp:recap") { PvpFightRecap = !PvpFightRecap; SaveApp("pvp_fight_recap", PvpFightRecap); }
            else if (id == "pvp:esi:login") { if (Esi.LoginState == "wait") Esi.CancelLogin(); else Esi.Login(); }
            else if (id == "pvp:esi:refresh") Esi.RefreshAll();
            else if (id.StartsWith("pvp:esi:remove:")) Esi.Remove(long.Parse(id.Substring(15), CultureInfo.InvariantCulture));
            return true;
        }

        // the clipboard's text as the fit. Text that is no fit at all (no "[Ship, Fit name]" line) does not replace the
        // fit kept: the reason shows under the field
        void PastePvpFit()
        {
            string text = null;
            try { if (System.Windows.Forms.Clipboard.ContainsText()) text = System.Windows.Forms.Clipboard.GetText(); }
            catch { }   // another program holds the clipboard
            UsePvpText(text);
        }
        void UsePvpText(string text)
        {
            text = (text ?? "").Replace("\r", "").Trim();
            if (text.Length == 0) { pvpPasteErr = L.T("The clipboard has no text."); return; }
            if (text.Length > PvpFitMax || PvpFit.Parse(text).Ship == null) { pvpPasteErr = L.T("Not a fit: the first line must be [Ship, Fit name]."); return; }
            pvpPasteErr = null; pvpOpen = false;
            PvpTankLayer = -1; SaveApp("pvp_tank_layer", -1);   // a new fit: its layer with the most EHP until the player picks
            PvpFitText = text;
            SaveApp("pvp_fit", text);
        }
        public void DemoPvp(string text, string pasteErr = null, bool open = false) { PvpFitText = text ?? ""; pvpPasteErr = pasteErr; pvpOpen = open; pvpFor = null; }   // selftest
        // Ctrl+V on Modes -> PvP: only while no fit is read, as the Paste key (owner, 28.11.2026: a fit read shows no Paste
        // key; Clear first)
        bool PvpPasteOpen { get { return !(PvpFitText.Length > 0 && pvpFor == PvpFitText && pvpRes != null && pvpErr == null); } }

        // the result for the fit kept: worked out once per text, the last paste wins
        void EnsurePvp()
        {
            var text = PvpFitText;
            if (text == pvpFor || text == pvpBusy) return;
            int seq = ++pvpSeq;
            if (text.Length == 0) { pvpFor = text; pvpBusy = null; pvpRes = pvpAct = null; pvpErr = null; return; }
            pvpBusy = text;
            if (SelfTesting) { var r = CalcPvp(text); ApplyPvp(seq, text, r.Item1, r.Item2, r.Item3); return; }   // the renders wait for it
            new Thread(() =>
            {
                var r = CalcPvp(text);
                try { BeginInvoke((Action)(() => ApplyPvp(seq, text, r.Item1, r.Item2, r.Item3))); } catch { }
            }) { IsBackground = true }.Start();
        }
        static Tuple<FitResult, FitResult, string> CalcPvp(string text)
        {
            try
            {
                if (PvpDb.Get() == null) return Tuple.Create<FitResult, FitResult, string>(null, null, L.T("The ship database is missing from this build."));
                var fit = PvpFit.Parse(text);
                if (fit.Ship == null) return Tuple.Create<FitResult, FitResult, string>(null, null, L.T("Not a fit: the first line must be [Ship, Fit name]."));
                var r = PvpFit.Calc(fit);
                if (!r.ShipFound) return Tuple.Create<FitResult, FitResult, string>(null, null, L.F("Ship not found: “{0}”. The first line must be [Ship, Fit name].", fit.Ship));
                return Tuple.Create(r, r.HasActiveDc ? PvpFit.Calc(fit, true) : null, (string)null);
            }
            catch (Exception ex) { return Tuple.Create<FitResult, FitResult, string>(null, null, ex.Message); }
        }
        void ApplyPvp(int seq, string text, FitResult res, FitResult act, string err)
        {
            if (seq != pvpSeq) return;   // a newer paste is being worked out
            pvpFor = text; pvpBusy = null; pvpRes = res; pvpAct = act; pvpErr = err;
        }

        // 1 128: the client's grouping
        static string Grouped(double v) { return Math.Floor(v + 1e-9).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "); }

        float PaintPvpContent(Graphics g, RectangleF c, float y)
        {
            EnsurePvp();
            var st = L.T("Your ship");
            Glow(g, st, TitleFont(st, U(7.2f)), Muted, c.Left, y);
            y += U(11);
            bool has = PvpFitText.Length > 0, read = has && pvpFor == PvpFitText && pvpRes != null && pvpErr == null;
            // a key as wide as its label needs (the icon, the gaps): Ukrainian "Вставити" / "Очистити" are longer
            float kh = U(19), kw = U(62);
            foreach (var kl in new[] { L.T("Paste"), L.T("Clear") })
                kw = Math.Max(kw, g.MeasureString(kl, TextFont(kl, U(7.5f)), 1000, StringFormat.GenericTypographic).Width + U(32));
            if (!read)
            {
                // the open field: the hint, or the text that did not read (its rim in the accent, the reason below)
                bool bad = has && pvpFor == PvpFitText && pvpErr != null, hot = hotSpot == "pvp:field";
                var field = new RectangleF(c.Left, y, c.Width, U(62));
                using (var p = Round(field, 5))
                {
                    using (var b = new SolidBrush(hot ? Color.FromArgb(24, 25, 29) : Color.FromArgb(16, 17, 20))) g.FillPath(b, p);
                    using (var pen = new Pen(bad ? BodyTheme.Accent : Color.FromArgb(hot ? 70 : 40, BodyTheme.Ink), 1f)) g.DrawPath(pen, p);
                }
                var inner = RectangleF.Inflate(field, -U(6), -U(5));
                var tf = TextFont(PvpFitText, U(7.2f));
                int fitLines = Math.Max(1, (int)(inner.Height / tf.GetHeight(g)));   // whole lines only
                var txt = has ? string.Join("\n", PvpFitText.Split('\n').Take(fitLines)) : L.T("Paste your fit here: EFT text.") + "\n" + L.T("In the game: Fitting → Export → Copy to clipboard.");
                tf = TextFont(txt, U(7.2f));
                var cl = g.Save(); g.IntersectClip(inner);   // within the page's clip: scrolled up, the hint must not show on the hull
                using (var b = new SolidBrush(has ? BodyTheme.Label : Color.FromArgb(110, BodyTheme.Ink))) g.DrawString(txt, tf, b, inner);
                g.Restore(cl);
                spots.Add(Tuple.Create("pvp:field", field));
                y = field.Bottom + U(5);
                if (bad) y = PvpWarning(g, c, y, pvpErr);
                if (has && pvpFor != PvpFitText) y = PvpDim(g, c, y, L.T("Reading the fit…"));
                if (pvpPasteErr != null) y = PvpWarning(g, c, y, pvpPasteErr);
                PaintWideKey(g, new RectangleF(c.Left, y, kw, kh), MaterialIcon.ContentPaste, L.T("Paste"), "pvp:paste", false);
                if (has) PaintWideKey(g, new RectangleF(c.Left + kw + U(4), y, kw, kh), MaterialIcon.Close, L.T("Clear"), "pvp:clear", false);
                else
                {
                    var nt = L.T("Any client language. Read on your PC only.");
                    var nf = TextFont(nt, U(6.6f));
                    using (var b = new SolidBrush(Color.FromArgb(140, BodyTheme.Ink)))
                        g.DrawString(nt, nf, b, new RectangleF(c.Left + kw + U(6), y + (kh - nf.GetHeight(g)) / 2, c.Width - kw - U(6), nf.GetHeight(g) + U(1)),
                            new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                }
                y += kh + U(9);
            }
            else y = PaintPvpRead(g, c, y, kw, kh);

            y = PaintPvpSkills(g, c, y, kh);

            // the HUD's switches
            var ht = L.T("HUD");
            Glow(g, ht, TitleFont(ht, U(7.2f)), Muted, c.Left, y);
            y += U(11);
            LampRow(g, c, y, "pvp:myship", PvpMyShip, L.T("My ship: capacitor"));
            y += RowStep;
            LampRow(g, c, y, "pvp:lines", PvpFightLines, L.T("DPS, capacitor, reps, spool"));
            y += RowStep;
            LampRow(g, c, y, "pvp:drones", PvpDronesBar, L.T("Drones bar"));
            y += RowStep;
            LampRow(g, c, y, "pvp:recap", PvpFightRecap, L.T("Fight recap after the fight"));
            y += RowStep;
            // a past fight's recap from the EVE logs (PvpHistory.cs; owner, 29.11.2026): the last one, or a day on the calendar
            {
                float kh2 = U(15);
                var ck = new RectangleF(c.Right - kh2, y, kh2, kh2);
                var lk = new RectangleF(c.Left, y, ck.Left - U(4) - c.Left, kh2);
                string lt = pvpFightsBusy ? L.T("Reading logs…") : L.T("Show last fight recap");
                WideKey(g, lk, MaterialIcon.Description, lt, false, hotSpot == "pvp:history:last", downSpot == "pvp:history:last");
                AddKey("pvp:history:last", lk);
                SquareKey(g, ck, MaterialIcon.Calendar, false, "pvp:history:cal", false);
                y += kh2 + U(4);
                if (pvpFightsNote != null) y = PvpDim(g, c, y, pvpFightsNote) + U(2);
                y += U(2);
            }
            // the EWAR pods' side of the body (PvpPods.cs)
            {
                float ch = U(14), labelW = U(38), colW = (c.Width - labelW) / 3;
                RowLabel(g, L.T("EWAR pods"), c.Left, y, ch);
                var sides = new[] { L.T("Left"), L.T("Top"), L.T("Right") };
                for (int i = 0; i < 3; i++)
                {
                    string id = "pvp:pods:" + PodSides[i];
                    bool on = PvpPodSide == PodSides[i], shot = hotSpot == id;
                    var row = new RectangleF(c.Left + labelW + i * colW, y, colW - U(3), ch);
                    if (shot) using (var p = Round(row, 6)) using (var b = new SolidBrush(Color.FromArgb(22, BodyTheme.Ink))) g.FillPath(b, p);
                    float d = U(5.5f), lx = row.Left + U(5), ly = row.Top + row.Height / 2;
                    Lamp(g, lx, ly, d, on);
                    var lf = TextFont(sides[i], U(7));
                    using (var b = new SolidBrush(on || shot ? BodyTheme.Ink : BodyTheme.LabelDim)) g.DrawString(sides[i], lf, b, lx + d + U(5), ly - lf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                    spots.Add(Tuple.Create(id, row));
                }
                y += ch + U(2);
            }
            y += U(3);
            return PvpDim(g, c, y, L.T("Log: pick the character when PvP mode starts. One window, one log."));
        }

        // the fit read (owner, 28.11.2026): no Paste key. The field folded to the ship's name with the open_in_full icon at
        // its right (a click shows the whole fit under it, read only), and Clear; to paste another fit, Clear first. Then the
        // ship, its resists and HP as the client's Fitting window shows them (all skills V), EHP, the modules that make
        // the tank
        float PaintPvpRead(Graphics g, RectangleF c, float y, float kw, float kh)
        {
            var r = pvpRes;
            bool hot = hotSpot == "pvp:unfold";
            var field = new RectangleF(c.Left, y, c.Width - kw - U(4), kh);
            using (var p = Round(field, 5))
            {
                using (var b = new SolidBrush(hot ? Color.FromArgb(24, 25, 29) : Color.FromArgb(16, 17, 20))) g.FillPath(b, p);
                using (var pen = new Pen(pvpOpen ? Color.FromArgb(110, BodyTheme.Accent) : Color.FromArgb(hot ? 70 : 40, BodyTheme.Ink), 1f)) g.DrawPath(pen, p);
            }
            float ic = U(10);
            var ir = new RectangleF(field.Right - U(6) - ic, field.Top + (field.Height - ic) / 2, ic, ic);
            using (var b = new SolidBrush(pvpOpen ? BodyTheme.Accent : hot ? BodyTheme.IconHover : BodyTheme.Icon))
                MaterialIcon.Draw(g, MaterialIcon.OpenInFull, ir, b);   // open: the same icon in the accent
            var hf = TextFont(r.Ship, U(7.2f));
            using (var b = new SolidBrush(BodyTheme.Ink))
                g.DrawString(r.Ship, hf, b, new RectangleF(field.Left + U(5), field.Top + (field.Height - hf.GetHeight(g)) / 2, ir.Left - field.Left - U(9), hf.GetHeight(g) + U(1)),
                    new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            spots.Add(Tuple.Create("pvp:unfold", field));
            PaintWideKey(g, new RectangleF(field.Right + U(4), y, kw, kh), MaterialIcon.Close, L.T("Clear"), "pvp:clear", false);
            y += kh + U(5);
            if (pvpOpen)
            {
                // the whole fit as pasted, every line, in a box as the field
                var ft = PvpFitText;
                var ff = TextFont(ft, U(6.8f));
                var th = g.MeasureString(ft, ff, (int)(c.Width - U(12))).Height;
                var box = new RectangleF(c.Left, y, c.Width, th + U(10));
                using (var p = Round(box, 5)) using (var b = new SolidBrush(Color.FromArgb(16, 17, 20))) using (var pen = new Pen(Color.FromArgb(40, BodyTheme.Ink), 1f)) { g.FillPath(b, p); g.DrawPath(pen, p); }
                using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(ft, ff, b, new RectangleF(box.Left + U(6), box.Top + U(5), box.Width - U(12), th + U(1)));
                y = box.Bottom + U(5);
            }
            if (pvpPasteErr != null) y = PvpWarning(g, c, y, pvpPasteErr);
            y += U(3);

            // the ship: its name, then class and race at the right
            var sn = r.Ship.ToUpperInvariant();
            var sf = TitleFont(sn, U(8.6f));
            Glow(g, sn, sf, BodyTheme.Ink, c.Left, y);
            var cr = r.ShipGroup + (string.IsNullOrEmpty(r.ShipRace) || r.ShipRace == "Other" ? "" : " · " + r.ShipRace);
            var cf = TextFont(cr, U(6.8f));
            var cw0 = g.MeasureString(cr, cf, 1000, StringFormat.GenericTypographic).Width;
            using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(cr, cf, b, c.Right - cw0, y + (sf.GetHeight(g) - cf.GetHeight(g)) / 2, StringFormat.GenericTypographic);
            y += U(15);

            // resists: shield, armor, hull x EM, THM, KIN, EXP; a cell is the type's colour, a bar of the resist under the number
            float labelW = U(38), hpW = U(36), gap = U(3), cw = (c.Width - labelW - hpW - 3 * gap) / 4;
            var types = new[] { Dmg.EM, Dmg.Thermal, Dmg.Kinetic, Dmg.Explosive };
            var tl = new[] { "EM", "THM", "KIN", "EXP" };
            var hdf = NornsFonts.Screen(U(5.2f));
            for (int k = 0; k < 4; k++)
            {
                float tw = g.MeasureString(tl[k], hdf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(DamageColor(types[k]))) g.DrawString(tl[k], hdf, b, c.Left + labelW + k * (cw + gap) + (cw - tw) / 2, y, StringFormat.GenericTypographic);
            }
            float hpw = g.MeasureString("HP", hdf, 1000, StringFormat.GenericTypographic).Width;
            using (var b = new SolidBrush(BodyTheme.LabelDim)) g.DrawString("HP", hdf, b, c.Right - hpw, y, StringFormat.GenericTypographic);
            y += U(9);
            var layers = new[] { L.T("Shield"), L.T("Armor"), L.T("Hull") };
            var nf2 = NornsFonts.Screen(U(6.2f));
            for (int l = 0; l < 3; l++)
            {
                float ch = U(13);
                RowLabel(g, layers[l], c.Left, y, ch);
                for (int k = 0; k < 4; k++)
                {
                    var cell = new RectangleF(c.Left + labelW + k * (cw + gap), y, cw, ch);
                    var col = DamageColor(types[k]);
                    using (var p = Round(cell, 3)) using (var b = new SolidBrush(Color.FromArgb(42, col))) g.FillPath(b, p);
                    int v = r.ResistShown[l][k];
                    using (var b = new SolidBrush(Color.FromArgb(230, col))) g.FillRectangle(b, cell.Left, cell.Bottom - U(1.6f), cell.Width * Math.Max(0, Math.Min(100, v)) / 100f, U(1.6f));
                    var vs = v + "%";
                    var vz = g.MeasureString(vs, nf2, 1000, StringFormat.GenericTypographic);
                    using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(vs, nf2, b, cell.Left + (cell.Width - vz.Width) / 2, cell.Top + (ch - U(1.6f) - vz.Height) / 2, StringFormat.GenericTypographic);
                }
                var hs = Grouped(r.Hp[l]);
                var hz = g.MeasureString(hs, nf2, 1000, StringFormat.GenericTypographic);
                using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(hs, nf2, b, c.Right - hz.Width, y + (ch - hz.Height) / 2, StringFormat.GenericTypographic);
                y += U(15);
            }
            // the capacitor (owner, 28.11.2026: MY SHIP on the PvP screen shows it, the layer pick is gone): capacity,
            // recharge time and the peak recharge, all skills V
            if (r.CapMax > 0 && r.CapTauMs > 0)
            {
                float ch = U(14);
                RowLabel(g, L.T("Capacitor"), c.Left, y, ch);
                var cs = L.F("{0} GJ · recharge {1} · peak {2} GJ/s", Grouped(r.CapMax), MinSec(TimeSpan.FromMilliseconds(r.CapTauMs)) + "." + ((int)(r.CapTauMs % 1000 / 100)).ToString(CultureInfo.InvariantCulture),
                    (2.5 * r.CapMax / (r.CapTauMs / 1000)).ToString("0.#", CultureInfo.InvariantCulture));
                var csf = NornsFonts.Screen(U(6.2f));
                using (var bb = new SolidBrush(BodyTheme.Ink)) g.DrawString(cs, csf, bb, c.Left + labelW, y + (ch - csf.GetHeight(g)) / 2, StringFormat.GenericTypographic);
                y += ch + U(2);
            }
            using (var b = new SolidBrush(Color.FromArgb(26, BodyTheme.Ink))) g.FillRectangle(b, c.Left, y, c.Width, Math.Max(1f, U(0.5f)));
            y += U(5);

            // EHP (uniform damage), and with the Assault Damage Control on, in the accent
            var ef = TitleFont("EHP", U(6.8f));
            var vf = NornsFonts.Screen(U(8.6f));
            float vh = vf.GetHeight(g);
            Glow(g, "EHP", ef, Muted, c.Left, y + (vh - ef.GetHeight(g)) / 2);
            var ev = Grouped(r.EhpShown);
            using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(ev, vf, b, c.Left + U(24), y, StringFormat.GenericTypographic);
            if (pvpAct != null)
            {
                var av = Grouped(pvpAct.EhpShown);
                float aw = g.MeasureString(av, vf, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(BodyTheme.Accent)) g.DrawString(av, vf, b, c.Right - aw, y, StringFormat.GenericTypographic);
                var al = L.F("ADC on, {0} s:", Math.Floor(pvpAct.DcActiveMs / 1000).ToString(CultureInfo.InvariantCulture));
                var af = TextFont(al, U(6.8f));
                float alw = g.MeasureString(al, af, 1000, StringFormat.GenericTypographic).Width;
                using (var b = new SolidBrush(BodyTheme.Label)) g.DrawString(al, af, b, c.Right - aw - U(5) - alw, y + (vh - af.GetHeight(g)) / 2, StringFormat.GenericTypographic);
            }
            y += vh + U(6);

            // what makes the tank: the module names as pasted, a repeated one counted
            var used = r.Used.GroupBy(n => n).Select(gr => gr.Count() > 1 ? gr.Key + " ×" + gr.Count() : gr.Key).ToList();
            var tank = used.Count > 0 ? L.F("Tank: {0}.", string.Join(", ", used)) : L.T("No module changes the tank.");
            y = PvpText(g, c, y, tank, BodyTheme.Label);
            var notes = new List<string> { L.T("Skills at V, no implants.") };
            if (r.Offline.Count > 0) notes.Add(L.F("Offline, not counted: {0}.", string.Join(", ", r.Offline)));
            if (r.T3) notes.Add(L.T("T3 subsystems are not counted."));
            y = PvpDim(g, c, y, string.Join(" ", notes));
            return y + U(6);
        }

        // SKILLS (owner, 28.11.2026): the characters logged in with EVE (ESI: skills and implants, read only), one row
        // each: the name, when read (or the error), Remove. The key: Log in with EVE (while the browser is open: Cancel)
        static bool esiHooked;
        public static DateTime? EsiDemoNow;   // selftest: the "read" times
        float PaintPvpSkills(Graphics g, RectangleF c, float y, float kh)
        {
            if (!esiHooked) { esiHooked = true; Esi.Changed += () => { try { BeginInvoke((Action)Invalidate); } catch { } }; }
            var st = L.T("Skills");
            Glow(g, st, TitleFont(st, U(7.2f)), Muted, c.Left, y);
            y += U(11);
            var pilots = Esi.Pilots;
            var now = EsiDemoNow ?? DateTime.UtcNow;
            foreach (var p in pilots)
            {
                float ch = U(14);
                var row = new RectangleF(c.Left, y, c.Width, ch);
                float ic = U(10);
                var rm = new RectangleF(row.Right - ic - U(2), row.Top + (ch - ic) / 2, ic, ic);
                string rid = "pvp:esi:remove:" + p.Id.ToString(CultureInfo.InvariantCulture);
                bool hot = hotSpot == rid;
                using (var b = new SolidBrush(hot ? BodyTheme.IconHover : BodyTheme.Icon)) MaterialIcon.Draw(g, MaterialIcon.Close, rm, b);
                spots.Add(Tuple.Create(rid, RectangleF.Inflate(rm, U(3), U(3))));
                float d = U(5.5f), lx = row.Left + U(2), ly = row.Top + ch / 2;
                Lamp(g, lx, ly, d, p.Skills != null && p.Error == null);
                var nf = TextFont(p.Name, U(7));
                using (var b = new SolidBrush(BodyTheme.Ink)) g.DrawString(p.Name, nf, b, lx + d + U(5), ly - nf.GetHeight(g) / 2, StringFormat.GenericTypographic);
                float nx = lx + d + U(5) + g.MeasureString(p.Name, nf, 1000, StringFormat.GenericTypographic).Width + U(8);
                string info; Color col;
                if (p.Busy) { info = L.T("Reading…"); col = BodyTheme.Label; }
                else if (p.Error != null) { info = p.Error; col = BodyTheme.Accent; }
                else if (p.Skills == null) { info = L.T("Not read yet"); col = BodyTheme.Label; }
                else if (p.Kills == false) { info = L.T("Log in again to read your kills"); col = BodyTheme.Accent; }
                else
                {
                    var age = now - p.Updated;
                    info = L.F("{0} skills · {1} implants · read {2}", p.Skills.Levels.Count, p.Skills.Implants.Count,
                        age.TotalMinutes < 1 ? L.T("now") : age.TotalHours < 1 ? L.F("{0} min ago", (int)age.TotalMinutes) : L.F("{0} h ago", (int)age.TotalHours));
                    col = BodyTheme.Label;
                }
                var inf = TextFont(info, U(6.6f));
                using (var b = new SolidBrush(col))
                    g.DrawString(info, inf, b, new RectangleF(nx, ly - inf.GetHeight(g) / 2, rm.Left - U(6) - nx, inf.GetHeight(g) + U(1)),
                        new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                y += ch + U(2);
            }
            bool waiting = Esi.LoginState == "wait";
            string kl = waiting ? L.T("Cancel") : L.T("Log in with EVE");
            float kw = g.MeasureString(kl, TextFont(kl, U(7.5f)), 1000, StringFormat.GenericTypographic).Width + U(32);
            PaintWideKey(g, new RectangleF(c.Left, y, kw, kh), waiting ? MaterialIcon.Close : MaterialIcon.Person, kl, "pvp:esi:login", waiting);
            if (pilots.Count > 0)
            {
                string rl = L.T("Read now");
                float rw = g.MeasureString(rl, TextFont(rl, U(7.5f)), 1000, StringFormat.GenericTypographic).Width + U(32);
                PaintWideKey(g, new RectangleF(c.Left + kw + U(4), y, rw, kh), MaterialIcon.Refresh, rl, "pvp:esi:refresh", false);
            }
            y += kh + U(5);
            if (waiting) y = PvpDim(g, c, y, L.T("Log in on the EVE page in your browser. The Norns waits for it."));
            else if (Esi.LoginState != null) y = PvpWarning(g, c, y, Esi.LoginState);
            y = PvpDim(g, c, y, pilots.Count == 0
                ? L.T("Read only: your skills and implants for the raw damage, your killmails for the recap's kills. Without a login: all skills at V, no implants, kills unknown.")
                : L.T("The log's character uses its own skills and killmails. A character not logged in: all skills at V, no implants, kills unknown."));
            return y + U(6);
        }

        float PvpText(Graphics g, RectangleF c, float y, string text, Color col)
        {
            var f = TextFont(text, U(6.8f));
            var h = g.MeasureString(text, f, (int)c.Width).Height;
            using (var b = new SolidBrush(col)) g.DrawString(text, f, b, new RectangleF(c.Left, y, c.Width, h + U(1)));
            return y + h + U(3);
        }
        float PvpDim(Graphics g, RectangleF c, float y, string text) { return PvpText(g, c, y, text, Color.FromArgb(120, BodyTheme.Ink)); }
        // a warning line: the triangle and the text in the accent (as Carousel's key warnings)
        float PvpWarning(Graphics g, RectangleF c, float y, string text)
        {
            var f = TextFont(text, U(6.8f));
            float ind = U(12);
            var h = g.MeasureString(text, f, (int)(c.Width - ind)).Height;
            WarnTriangle(g, c.Left + U(4.5f), y + f.GetHeight(g) / 2 + U(0.5f), U(0.95f), BodyTheme.Accent);
            using (var b = new SolidBrush(BodyTheme.Accent)) g.DrawString(text, f, b, new RectangleF(c.Left + ind, y, c.Width - ind, h + U(1)));
            return y + h + U(5);
        }
    }
}
