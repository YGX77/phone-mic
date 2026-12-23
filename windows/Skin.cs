using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PhoneMic
{
    /// <summary>Colours and shapes of the design, in its own units. Look.java is the phone's version.</summary>
    static class Skin
    {
        public static readonly Color Navy = Hex(0x062B66), Blue = Hex(0x1A4DA6), Soft = Hex(0x56699A), Bright = Hex(0x227DFF), Button = Hex(0x1B6FEA),
            Light = Hex(0x48A3FE), Mic = Hex(0x195AB5), Card = Hex(0xE5EEFD), Card2 = Hex(0xBFDAFD), Edge = Hex(0xCADCF8), Green = Hex(0x14C26E),
            Red = Hex(0xB42318), Page = Hex(0xEEF4FE), Pale = Hex(0xCDE2FD);
        static readonly string Family = HasFont("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
        static readonly string SemiFamily = HasFont("Segoe UI Variable Display Semib") ? "Segoe UI Variable Display Semib" : "Segoe UI Semibold";

        static Color Hex(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

        static bool HasFont(string name) { using (var f = new Font(name, 10)) return f.Name == name; }

        /// <summary>All sizes, so the title bar gets the small plain microphone.</summary>
        public static Icon AppIcon() { using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon")) return new Icon(s); }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>Colours the Windows title bar (Windows 11; older versions ignore it).</summary>
        public static void TitleBar(Form f)
        {
            int back = 0xFDEBDE, text = 0x662B06; // blue-green-red order
            DwmSetWindowAttribute(f.Handle, 35, ref back, 4);
            DwmSetWindowAttribute(f.Handle, 36, ref text, 4);
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
        }

        /// <summary>Backdrop for the current transform; w and h are in design units, 633 wide like the design.</summary>
        public static void Background(Graphics g, float w, float h)
        {
            using (var b = new LinearGradientBrush(new RectangleF(0, -1, w, h + 2), Hex(0xC6DFFD), Page, 90f))
            {
                b.InterpolationColors = new ColorBlend { Positions = new[] { 0f, 0.45f, 1f }, Colors = new[] { Hex(0xC6DFFD), Hex(0xE3EEFD), Page } };
                g.FillRectangle(b, 0, 0, w, h);
            }
            Fill(g, "M 0 0 L 35 0 C 75 65 127 120 127 190 C 127 265 60 330 0 343 Z", 0, Hex(0xD6E7FE), 343, Hex(0xBFDBFD));
            Fill(g, "M 0 106 C 55 112 115 155 115 215 C 115 280 55 332 0 343 Z", 106, Hex(0xBDDAFD), 343, Hex(0xADD1FD));
            var s = g.Save();
            g.TranslateTransform(w - 633, 0);
            Fill(g, "M 633 188 C 580 193 540 225 520 270 C 500 315 485 345 463 363 L 633 420 Z", 188, Hex(0xC1DBFD), 420, Color.FromArgb(0, 0xE3, 0xEE, 0xFD));
            g.Restore(s);
        }

        static void Fill(Graphics g, string d, float y0, Color a, float y1, Color c)
        {
            using (var p = Path(d))
            using (var b = new LinearGradientBrush(new RectangleF(0, y0 - 1, 633, y1 - y0 + 2), a, c, 90f)) g.FillPath(b, p);
        }

        /// <summary>"M x y", "L x y", "C x y x y x y" and "Z".</summary>
        public static GraphicsPath Path(string d)
        {
            var p = new GraphicsPath(FillMode.Winding);
            string[] t = d.Split(' ');
            var at = PointF.Empty;
            Func<int, PointF> pt = i => new PointF(float.Parse(t[i], CultureInfo.InvariantCulture), float.Parse(t[i + 1], CultureInfo.InvariantCulture));
            for (int i = 0; i < t.Length; )
            {
                if (t[i] == "M") { p.StartFigure(); at = pt(i + 1); i += 3; }
                else if (t[i] == "L") { p.AddLine(at, pt(i + 1)); at = pt(i + 1); i += 3; }
                else if (t[i] == "C") { p.AddBezier(at, pt(i + 1), pt(i + 3), pt(i + 5)); at = pt(i + 5); i += 7; }
                else { p.CloseFigure(); i++; }
            }
            return p;
        }

        static Pen Round(Color c, float w)
        {
            return new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        }

        public static void Stroke(Graphics g, string d, float w, Color c)
        {
            using (var p = Path(d)) using (var pen = Round(c, w)) g.DrawPath(pen, p);
        }

        public static void Arc(Graphics g, float x, float y, float r, float start, float sweep, float w, Color c)
        {
            using (var pen = Round(c, w)) g.DrawArc(pen, x - r, y - r, 2 * r, 2 * r, start, sweep);
        }

        public static void Circle(Graphics g, float x, float y, float r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        }

        public static void Box(Graphics g, float x, float y, float w, float h, float r, Color c)
        {
            r = Math.Min(r, Math.Min(w, h) / 2);
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(c))
            {
                p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
                p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
                p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
                p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }

        public static void CardBox(Graphics g, float y, float h, Color fill)
        {
            for (int i = 4; i > 0; i--) Box(g, 43 - i, y + i, 555 + 2 * i, h + i, 20 + i, Color.FromArgb(10, 0x2B, 0x62, 0xB8));
            Box(g, 42, y, 557, h, 20, Edge);
            Box(g, 44, y + 2, 553, h - 4, 18, fill);
        }

        /// <param name="weight">0 regular, 1 semibold, 2 bold</param>
        /// <param name="align">0 left, 1 centre</param>
        public static void Text(Graphics g, string s, float x, float baseline, float size, int weight, int align, Color c)
        {
            using (var f = MakeFont(size, weight))
            using (var b = new SolidBrush(c))
            using (var format = Format())
            {
                float ascent = f.FontFamily.GetCellAscent(f.Style) * size / f.FontFamily.GetEmHeight(f.Style);
                if (align == 1) x -= g.MeasureString(s, f, 10000, format).Width / 2;
                g.DrawString(s, f, b, x, baseline - ascent, format);
            }
        }

        public static float Width(Graphics g, string s, float size, int weight)
        {
            using (var f = MakeFont(size, weight)) using (var format = Format()) return g.MeasureString(s, f, 10000, format).Width;
        }

        static StringFormat Format()
        {
            var f = new StringFormat(StringFormat.GenericTypographic);
            f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            return f;
        }

        static Font MakeFont(float size, int weight)
        {
            return new Font(weight == 1 ? SemiFamily : Family, size, weight == 2 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        /// <summary>Microphone with radio waves; y is the top of its head.</summary>
        public static void Logo(Graphics g, float x, float y, float scale)
        {
            var s = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            Arc(g, 0, 17, 57, -147, 114, 9, Light);
            Arc(g, 0, 13, 35, -143, 106, 8.5f, Light);
            Box(g, -20, 0, 40, 62, 20, Mic);
            Arc(g, 0, 44, 34.5f, 0, 180, 8, Mic);
            Stroke(g, "M 0 79 L 0 90", 8, Mic);
            Stroke(g, "M -11 91 L 11 91", 7, Mic);
            g.Restore(s);
        }

        public static void Wifi(Graphics g, float x, float y, float scale)
        {
            var s = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            Circle(g, 0, 0, 5.5f, Bright);
            for (int i = 1; i < 4; i++) Arc(g, 0, 2, 2 + 13 * i, -135, 90, 6.5f, i == 3 ? Hex(0x2E8BFD) : Bright);
            g.Restore(s);
        }

        public static void Speaker(Graphics g, float x, float y)
        {
            var s = g.Save();
            g.TranslateTransform(x, y);
            using (var p = Path("M -22 -8 L -13 -8 L 1 -18 L 1 18 L -13 8 L -22 8 Z"))
            using (var b = new SolidBrush(Hex(0x0F3F85))) g.FillPath(b, p);
            Stroke(g, "M -22 -8 L -13 -8 L 1 -18 L 1 18 L -13 8 L -22 8 Z", 4, Hex(0x0F3F85));
            Arc(g, 3, 0, 10, -45, 90, 4, Hex(0x2063C4));
            Arc(g, 4, 0, 19, -45, 90, 4, Hex(0x2063C4));
            g.Restore(s);
        }

        public static void Gamepad(Graphics g, float x, float y)
        {
            var s = g.Save();
            g.TranslateTransform(x, y);
            using (var p = Path("M -17 -21 C -24 -21 -27 -9 -29 6 C -31 21 -24 25 -17 18 L -10 11 L 10 11 L 17 18 C 24 25 31 21 29 6 C 27 -9 24 -21 17 -21 C 12 -21 11 -17 7 -17 L -7 -17 C -11 -17 -12 -21 -17 -21 Z"))
            using (var b = new SolidBrush(Hex(0x1F62D6))) g.FillPath(b, p);
            Stroke(g, "M -14 -10 L -14 2", 4, Page);
            Stroke(g, "M -20 -4 L -8 -4", 4, Page);
            foreach (var d in new[] { new PointF(14, -10), new PointF(14, 2), new PointF(8, -4), new PointF(20, -4) }) Circle(g, d.X, d.Y, 2.6f, Page);
            g.Restore(s);
        }

        public static void Gear(Graphics g, float x, float y)
        {
            var p = new PointF[32];
            for (int i = 0; i < 32; i++)
            {
                double a = (i - 0.5) * Math.PI / 16, r = i % 4 < 2 ? 15.5 : 11.5;
                p[i] = new PointF((float)(x + r * Math.Cos(a)), (float)(y + r * Math.Sin(a)));
            }
            using (var pen = Round(Mic, 3.6f)) g.DrawPolygon(pen, p);
            Arc(g, x, y, 4, 0, 360, 3.4f, Mic);
        }

        public static void Check(Graphics g, float x, float y)
        {
            Circle(g, x, y, 32, Green);
            Stroke(g, "M " + N(x - 13) + " " + N(y + 1) + " L " + N(x - 4) + " " + N(y + 10) + " L " + N(x + 13) + " " + N(y - 9), 5, Color.White);
        }

        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }
    }
}
