// Tiny desktop cat. Build with build.ps1 (C# 5 / .NET Framework WPF, both part of Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Tiny Cat")]
[assembly: AssemblyProduct("Tiny Cat")]
[assembly: AssemblyDescription("A tiny cat that roams your desktop")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace TinyCat
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // developer options: draw the icon or the pose sheet, then exit
            if (args.Length == 2 && args[0] == "--icon") { Cat.SaveIcon(args[1]); return; }
            if (args.Length == 2 && args[0] == "--sheet") { Cat.Sheet(args[1]); return; }
            Cat.Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TinyCat"));
        }
    }
    public enum Mood { Walk, Run, Sit, Groom, Sleep, Chase, Crouch, Leap, Ball, Spin, Held, Happy }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    }

    class Overlay : Window
    {
        public Overlay(string title, bool clickThrough)
        {
            Title = title;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = null;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                // tool window (not in Alt+Tab) + never takes keyboard focus
                int ex = Native.GetWindowLong(h, -20) | 0x80 | 0x08000000;
                if (clickThrough) ex |= 0x20;
                Native.SetWindowLong(h, -20, ex);
            };
        }
    }

    public class Coat
    {
        public string Name; public Color Base, Dark, Light, Line;
        public Coat(string n, uint b, uint d, uint l, uint o) { Name = n; Base = C(b); Dark = C(d); Light = C(l); Line = C(o); }
        static Color C(uint v) { return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
        public static readonly Coat[] All =
        {
            new Coat("Ginger", 0xF6A34B, 0xD97B26, 0xFFF1DC, 0x5A3218),
            new Coat("Grey",   0x9AA5B4, 0x6F7B8C, 0xF1F4F8, 0x333B47),
            new Coat("Black",  0x45434F, 0x2E2C37, 0x6B6878, 0x17161C),
            new Coat("Cream",  0xFBEBD3, 0xE3C49A, 0xFFFFFF, 0x6B5238)
        };
    }

    // Draws the cat in a 140 x 130 box; its feet stand at (70, 122).
    public class CatView : FrameworkElement
    {
        public const double W = 140, H = 130, Ground = 122;
        public Mood Mood = Mood.Sit;
        public double T;            // seconds in this mood
        public double Clock;        // seconds since start
        public double Phase;        // leg cycle
        public bool Left;           // facing left
        public Vector Look;         // where the eyes point, -1..1
        public string Say;          // speech bubble
        public double Scale = 0.75;
        public Coat Coat = Coat.All[0];

        DrawingContext dc;
        Brush bBase, bDark, bLight, bLine;
        static readonly Brush Pink = Frozen(Color.FromRgb(0xF2, 0x8C, 0x9A));
        static readonly Brush Eye = Frozen(Color.FromRgb(0x24, 0x1C, 0x1C));

        static Brush Frozen(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        static Point P(double x, double y) { return new Point(x, y); }
        static double Sin(double v) { return Math.Sin(v); }

        static Pen RoundPen(Brush b, double w)
        {
            Pen p = new Pen(b, w);
            p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.LineJoin = PenLineJoin.Round;
            return p;
        }

        static Geometry Curve(Point a, Point b, Point c, Point d)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open()) { s.BeginFigure(a, false, false); s.BezierTo(b, c, d, true, true); }
            return g;
        }

        void Limb(Geometry g, double width, Brush fill)
        {
            dc.DrawGeometry(null, RoundPen(bLine, width + 3.6), g);
            dc.DrawGeometry(null, RoundPen(fill, width), g);
        }

        void Leg(double x1, double y1, double x2, double y2, Brush fill)
        {
            Limb(new LineGeometry(P(x1, y1), P(x2, y2)), 8, fill);
            dc.DrawEllipse(bLight, null, P(x2, y2 + 1), 3.6, 2.6);
        }

        void Blob(double x, double y, double rx, double ry, Brush fill)
        {
            dc.DrawEllipse(fill, new Pen(bLine, 2), P(x, y), rx, ry);
        }

        void Tail(Point a, Point b, Point c, Point d)
        {
            Limb(Curve(a, b, c, d), 7, bBase);
            dc.DrawEllipse(bDark, null, d, 3.5, 3.5);
        }

        protected override void OnRender(DrawingContext context)
        {
            dc = context;
            bBase = Frozen(Coat.Base); bDark = Frozen(Coat.Dark); bLight = Frozen(Coat.Light); bLine = Frozen(Coat.Line);
            dc.PushTransform(new ScaleTransform(Scale, Scale));
            dc.PushTransform(new ScaleTransform(Left ? -1 : 1, 1, W / 2, 0));

            switch (Mood)
            {
                case Mood.Walk: Moving(7, 0); break;
                case Mood.Run: case Mood.Chase: case Mood.Ball: case Mood.Spin: Moving(13, 3); break;
                case Mood.Crouch: Crouching(); break;
                case Mood.Leap: Leaping(); break;
                case Mood.Sleep: Sleeping(); break;
                case Mood.Held: Dangling(); break;
                default: Sitting(); break;
            }
            dc.Pop();
            Extras();
            dc.Pop();
        }

        void Moving(double stride, double bob)
        {
            double up = Math.Abs(Sin(Phase)) * (1.5 + bob);
            double wag = Sin(Clock * 5) * 6;
            Tail(P(40, 88 - up), P(24, 88 - up), P(26, 66 + wag), P(14 + wag * .4, 60));
            double[] x = { 51, 84, 43, 76 };
            double[] off = { Math.PI, 0, 0, Math.PI };
            for (int i = 0; i < 4; i++)
            {
                double a = Phase + off[i];
                double lift = Math.Max(0, Math.Cos(a)) * (4 + bob);
                Leg(x[i], 98 - up, x[i] + Sin(a) * stride, 117 - lift, i < 2 ? bDark : bBase);
            }
            Body(62, 92 - up, 29, 16);
            Head(95, 74 - up * .6, 1, 3, Eyes());
        }

        void Crouching()
        {
            double wiggle = Sin(T * 26) * 2.5;
            Tail(P(38 + wiggle, 100), P(24, 98), P(22, 84), P(14 + wiggle * 2, 86));
            Leg(48, 110, 46, 117, bBase); Leg(82, 112, 92, 118, bBase);
            Body(62 + wiggle, 103, 29, 14);
            Head(96, 97, 1, 3, 0);
        }

        void Leaping()
        {
            Tail(P(38, 92), P(24, 94), P(18, 92), P(8, 84));
            Leg(48, 98, 30, 110, bDark); Leg(82, 94, 106, 102, bDark);
            Leg(44, 98, 24, 105, bBase); Leg(78, 96, 100, 107, bBase);
            Body(62, 91, 31, 14);
            Head(96, 76, 1, 3, 0);
        }

        void Sitting()
        {
            double sway = Sin(Clock * 2.2) * 6;
            double breathe = Sin(Clock * 2.5) * .6;
            Tail(P(82, 114), P(100, 122), P(112, 110), P(104 + sway, 94));
            Blob(70, 100, 20 + breathe, 21, bBase);
            dc.DrawEllipse(bLight, null, P(70, 98), 10, 13);
            Leg(63, 106, 62, 117, bBase);
            bool groom = Mood == Mood.Groom;
            if (!groom) Leg(77, 106, 78, 117, bBase);
            double tilt = groom ? 8 + Sin(T * 9) * 5 : (Mood == Mood.Happy ? Sin(T * 6) * 5 : 0);
            dc.PushTransform(new RotateTransform(tilt, 70, 82));
            Head(70, 68, 1.05, 0, groom ? 1 : (Mood == Mood.Happy ? 2 : Eyes()));
            dc.Pop();
            if (groom) Leg(84, 102, 84 + Sin(T * 9) * 2, 81 + Sin(T * 9) * 5, bBase);
        }

        void Sleeping()
        {
            double b = Sin(Clock * 1.8) * 1.2;
            Blob(66, 106 - b, 32, 15 + b, bBase);
            Stripes(56, 93 - b * 2);
            Head(91, 103 - b * .4, .88, 0, 1);
            Tail(P(37, 110), P(44, 124), P(62, 120), P(76, 117));
        }

        void Dangling()
        {
            double s = Sin(Clock * 6) * 4;
            Tail(P(70, 104), P(74, 116), P(80 + s, 114), P(88 + s, 122));
            Leg(62, 104, 60 - s * .6, 117, bBase); Leg(78, 104, 80 - s * .6, 117, bBase);
            Blob(70, 92, 16, 20, bBase);
            dc.DrawEllipse(bLight, null, P(70, 92), 9, 13);
            Leg(58, 82, 50 + s * .4, 92, bBase); Leg(82, 82, 90 + s * .4, 92, bBase);
            Head(70, 62, 1.05, 0, 0);
        }

        void Body(double x, double y, double rx, double ry)
        {
            Blob(x, y, rx, ry, bBase);
            dc.DrawEllipse(bLight, null, P(x + 3, y + ry * .55), rx * .6, ry * .3);
            Stripes(x - 10, y - ry + 1);
        }

        void Stripes(double x, double y)
        {
            Pen p = RoundPen(bDark, 3);
            for (int i = 0; i < 3; i++) dc.DrawLine(p, P(x + i * 9, y + 2), P(x + i * 9 - 1, y + 8));
        }

        int Eyes() { return Clock % 3.7 < 0.14 ? 1 : 0; }

        // eyes: 0 open, 1 closed, 2 happy. side shifts the face towards the nose.
        void Head(double x, double y, double size, double side, int eyes)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(size, size));
            for (int s = -1; s <= 1; s += 2)
            {
                StreamGeometry ear = new StreamGeometry(), inner = new StreamGeometry();
                using (StreamGeometryContext g = ear.Open())
                { g.BeginFigure(P(s * 21, -4), true, true); g.LineTo(P(s * 18, -27), true, true); g.LineTo(P(s * 4, -15), true, true); }
                using (StreamGeometryContext g = inner.Open())
                { g.BeginFigure(P(s * 17, -10), true, true); g.LineTo(P(s * 16, -21), true, true); g.LineTo(P(s * 9, -14), true, true); }
                dc.DrawGeometry(bBase, RoundPen(bLine, 2), ear);
                dc.DrawGeometry(Pink, null, inner);
            }
            Blob(0, 0, 23, 18, bBase);
            Pen stripe = RoundPen(bDark, 2.6);
            for (int i = -1; i <= 1; i++) dc.DrawLine(stripe, P(side + i * 5, -15), P(side + i * 4, i == 0 ? -8 : -10));
            dc.DrawEllipse(bLight, null, P(side, 8), 10, 7);

            Vector look = Left ? new Vector(-Look.X, Look.Y) : Look;
            Pen lid = RoundPen(Coat.Name == "Black" ? bLight : Eye, 2);
            for (int s = -1; s <= 1; s += 2)
            {
                double ex = side + s * 9.5;
                if (eyes == 0)
                {
                    if (Coat.Name == "Black") dc.DrawEllipse(Brushes.Gold, null, P(ex, 0), 5.2, 6);
                    dc.DrawEllipse(Eye, null, P(ex + look.X * 1.2, look.Y), 4, 5);
                    dc.DrawEllipse(Brushes.White, null, P(ex + 1.3 + look.X * 1.6, -2 + look.Y), 1.6, 1.8);
                }
                else
                {
                    double k = eyes == 1 ? 4 : -4;
                    dc.DrawGeometry(null, lid, Curve(P(ex - 4, 1), P(ex - 2, 1 + k), P(ex + 2, 1 + k), P(ex + 4, 1)));
                }
                dc.DrawEllipse(Pink, null, P(side + s * 15, 6), 2.8, 1.7);
                Pen w = RoundPen(bLine, .8);
                dc.DrawLine(w, P(side + s * 13, 8), P(side + s * 27, 5));
                dc.DrawLine(w, P(side + s * 13, 10), P(side + s * 26, 11));
                dc.DrawGeometry(null, RoundPen(Eye, 1.3), Curve(P(side, 7), P(side + s, 11), P(side + s * 4, 11), P(side + s * 5, 8)));
            }
            dc.DrawEllipse(Pink, null, P(side, 5.5), 2.4, 1.7);
            dc.Pop(); dc.Pop();
        }

        void Text(string s, double x, double y, double size, Brush b)
        {
            FormattedText f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, b, 1.0);
            dc.DrawText(f, P(x - f.Width / 2, y - f.Height / 2));
        }

        void Extras()
        {
            if (Mood == Mood.Sleep)
                for (int i = 0; i < 3; i++)
                {
                    double k = (Clock * .4 + i / 3.0) % 1;
                    double x = 92 + k * 22; if (Left) x = W - x;
                    dc.PushOpacity(Sin(k * Math.PI));
                    Text("z", x + 1, 76 - k * 50 + 1, 10 + k * 10, Brushes.White);
                    Text("z", x, 76 - k * 50, 10 + k * 10, Brushes.SlateBlue);
                    dc.Pop();
                }
            if (Mood == Mood.Happy)
                for (int i = 0; i < 4; i++)
                {
                    double k = (T * .7 + i / 4.0) % 1;
                    dc.PushOpacity(Sin(k * Math.PI));
                    Heart(20 + i * 33 + Sin(k * 6 + i) * 4, 62 - k * 45, 5.5);
                    dc.Pop();
                }
            if (Say != null)
            {
                dc.DrawRoundedRectangle(Brushes.White, new Pen(bLine, 1.6), new Rect(40, 4, 60, 22), 10, 10);
                Text(Say, 70, 14, 13, Eye);
            }
        }

        void Heart(double x, double y, double r)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(P(x, y + r), true, true);
                s.BezierTo(P(x - r * 2, y - r * .2), P(x - r, y - r * 1.5), P(x, y - r * .4), true, true);
                s.BezierTo(P(x + r, y - r * 1.5), P(x + r * 2, y - r * .2), P(x, y + r), true, true);
            }
            dc.DrawGeometry(Brushes.HotPink, new Pen(Brushes.White, 1), g);
        }
    }

    class BallView : FrameworkElement
    {
        public double Angle;
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new RotateTransform(Angle, 14, 14));
            dc.DrawEllipse(Brushes.MediumTurquoise, new Pen(Brushes.Teal, 1.6), new Point(14, 14), 11, 11);
            Pen p = new Pen(Brushes.Teal, 1.1);
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new RotateTransform(i * 60, 14, 14));
                dc.DrawEllipse(null, p, new Point(14, 14), 4.5, 10.5);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    public class Cat
    {
        static readonly double[] Sizes = { 0.55, 0.75, 1.1 };
        static readonly string[] SizeNames = { "Tiny", "Small", "Big" };

        readonly Random rnd = new Random();
        readonly Stopwatch watch = Stopwatch.StartNew();
        readonly string settingsFile;
        readonly CatView view = new CatView();
        readonly BallView ballView = new BallView();
        readonly Overlay win = new Overlay("TinyCat", false);
        readonly Overlay ballWin = new Overlay("TinyCatBall", true);
        readonly WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
        WF.NotifyIcon tray;
        DispatcherTimer timer;
        Matrix fromDevice = Matrix.Identity;

        Point pos, target, leapFrom, cursor, pressAt;
        double lift, last, moodFor, sayUntil, nextScreenCheck, petting;
        int coat, size = 1, kicks;
        bool follow = true, pressed, hiddenForFullscreen, leapAtBall;
        bool ballOut; Point ball; Vector ballV;

        double S { get { return view.Scale; } }
        double Rand(double a, double b) { return a + rnd.NextDouble() * (b - a); }

        public Cat(string folder) { settingsFile = Path.Combine(folder, "settings.txt"); }

        public static void Run(string folder)
        {
            bool first;
            using (System.Threading.Mutex m = new System.Threading.Mutex(true, "TinyDesktopCat", out first))
            {
                if (!first) return;
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                new Cat(folder).Start();
                app.Run();
            }
        }

        void Start()
        {
            LoadSettings();
            win.Content = view;
            ballWin.Content = ballView; ballWin.Width = ballWin.Height = 28;
            ApplyLook();
            win.Left = win.Top = 0;
            win.Show();
            PresentationSource src = PresentationSource.FromVisual(win);
            if (src != null) fromDevice = src.CompositionTarget.TransformFromDevice;

            BuildMenu();
            win.MouseLeftButtonDown += delegate { pressed = true; pressAt = cursor = ReadCursor(); win.CaptureMouse(); };
            win.MouseLeftButtonUp += delegate { Release(); };
            win.LostMouseCapture += delegate { if (pressed) Release(); };
            win.MouseRightButtonUp += delegate { menu.Show(WF.Cursor.Position); };
            win.MouseMove += delegate
            {
                // stroking the cat back and forth pets it
                if (!pressed && view.Mood != Mood.Happy && ++petting > 25) Pet();
            };

            Rect a = AreaOf(ReadCursor());
            pos = new Point(a.Left + a.Width / 2, a.Bottom - 10);
            Set(Mood.Happy, 2.5); Speak("hello!");
            timer = new DispatcherTimer(DispatcherPriority.Render);
            timer.Interval = TimeSpan.FromMilliseconds(30);
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        // ---------- menu, settings ----------
        void BuildMenu()
        {
            Item(menu.Items, "Play with the ball", delegate { StartBall(); });
            Item(menu.Items, "Chase my mouse", delegate { Set(Mood.Chase, 12); });
            Item(menu.Items, "Take a nap", delegate { Set(Mood.Sleep, 60); });
            Item(menu.Items, "Come here", delegate { target = Clamp(ReadCursor()); Set(Mood.Run, 30); });
            menu.Items.Add(new WF.ToolStripSeparator());
            WF.ToolStripMenuItem colours = new WF.ToolStripMenuItem("Colour"), sizes = new WF.ToolStripMenuItem("Size");
            for (int i = 0; i < Coat.All.Length; i++)
            { int n = i; Item(colours.DropDownItems, Coat.All[i].Name, delegate { coat = n; ApplyLook(); SaveSettings(); }); }
            for (int i = 0; i < Sizes.Length; i++)
            { int n = i; Item(sizes.DropDownItems, SizeNames[i], delegate { size = n; ApplyLook(); SaveSettings(); }); }
            menu.Items.Add(colours); menu.Items.Add(sizes);
            WF.ToolStripMenuItem f = Item(menu.Items, "Chases the mouse by itself", null);
            f.CheckOnClick = true; f.Checked = follow;
            f.CheckedChanged += delegate { follow = f.Checked; SaveSettings(); };
            menu.Items.Add(new WF.ToolStripSeparator());
            Item(menu.Items, "Goodbye (quit)", delegate { Quit(); });

            tray = new WF.NotifyIcon();
            tray.Text = "Tiny Cat";
            tray.Icon = MakeIcon();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
        }

        static WF.ToolStripMenuItem Item(WF.ToolStripItemCollection c, string text, EventHandler h)
        {
            WF.ToolStripMenuItem i = new WF.ToolStripMenuItem(text);
            if (h != null) i.Click += h;
            c.Add(i);
            return i;
        }

        System.Drawing.Icon MakeIcon()
        {
            using (MemoryStream ms = new MemoryStream(IconPng(32, Coat.All[coat])))
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(ms)) return System.Drawing.Icon.FromHandle(b.GetHicon());
        }

        // The sitting cat, cropped to a square.
        static byte[] IconPng(int px, Coat c)
        {
            double s = px / 88.0;
            CatView v = new CatView(); v.Scale = s; v.Clock = 1; v.Coat = c;
            BitmapSource full = Render(v, (int)Math.Ceiling(CatView.W * s) + 1, (int)Math.Ceiling(CatView.H * s) + 1);
            PngBitmapEncoder e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(new CroppedBitmap(full, new Int32Rect((int)(36 * s), (int)(37 * s), px, px))));
            using (MemoryStream ms = new MemoryStream()) { e.Save(ms); return ms.ToArray(); }
        }

        public static void SaveIcon(string file)
        {
            int[] px = { 16, 24, 32, 48, 64, 256 };
            using (BinaryWriter w = new BinaryWriter(File.Create(file)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)px.Length);
                List<byte[]> png = new List<byte[]>();
                int at = 6 + 16 * px.Length;
                foreach (int p in px)
                {
                    byte[] d = IconPng(p, Coat.All[0]); png.Add(d);
                    w.Write((byte)p); w.Write((byte)p); w.Write((short)0); // 256 wraps to 0, as the format wants
                    w.Write((short)1); w.Write((short)32); w.Write(d.Length); w.Write(at);
                    at += d.Length;
                }
                foreach (byte[] d in png) w.Write(d);
            }
        }

        void Quit() { timer.Stop(); tray.Visible = false; tray.Dispose(); Application.Current.Shutdown(); }

        void ApplyLook()
        {
            view.Coat = Coat.All[coat]; view.Scale = Sizes[size];
            win.Width = CatView.W * S; win.Height = CatView.H * S;
        }

        void LoadSettings()
        {
            try
            {
                string[] p = File.ReadAllText(settingsFile).Trim().Split(' ');
                coat = Math.Max(0, Math.Min(Coat.All.Length - 1, int.Parse(p[0])));
                size = Math.Max(0, Math.Min(Sizes.Length - 1, int.Parse(p[1])));
                follow = p[2] == "1";
            }
            catch (Exception) { /* first run, or unreadable: keep defaults */ }
        }

        void SaveSettings()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(settingsFile)); File.WriteAllText(settingsFile, coat + " " + size + " " + (follow ? "1" : "0")); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ---------- screen helpers ----------
        Point ReadCursor()
        {
            Native.POINT p;
            return Native.GetCursorPos(out p) ? fromDevice.Transform(new Point(p.X, p.Y)) : cursor;
        }

        Rect ToDip(System.Drawing.Rectangle r)
        {
            return new Rect(fromDevice.Transform(new Point(r.Left, r.Top)), fromDevice.Transform(new Point(r.Right, r.Bottom)));
        }

        // Nearest screen's usable area to a point.
        Rect AreaOf(Point p)
        {
            Rect best = Rect.Empty; double bd = double.MaxValue;
            foreach (WF.Screen s in WF.Screen.AllScreens)
            {
                Rect r = ToDip(s.WorkingArea);
                double dx = Math.Max(0, Math.Max(r.Left - p.X, p.X - r.Right)), dy = Math.Max(0, Math.Max(r.Top - p.Y, p.Y - r.Bottom));
                if (dx + dy < bd) { bd = dx + dy; best = r; }
            }
            return best;
        }

        Point Clamp(Point p)
        {
            Rect r = AreaOf(p);
            double m = 55 * S;
            return new Point(Math.Max(r.Left + m, Math.Min(r.Right - m, p.X)), Math.Max(r.Top + 100 * S, Math.Min(r.Bottom - 2, p.Y)));
        }

        Point RandomSpot()
        {
            WF.Screen[] all = WF.Screen.AllScreens;
            Rect r = ToDip(all[rnd.Next(all.Length)].WorkingArea);
            return Clamp(new Point(Rand(r.Left, r.Right), Rand(r.Top, r.Bottom)));
        }

        // True when a video, game or slideshow covers a whole screen.
        static bool FullscreenApp()
        {
            IntPtr h = Native.GetForegroundWindow();
            Native.RECT r;
            if (h == IntPtr.Zero || !Native.GetWindowRect(h, out r)) return false;
            StringBuilder c = new StringBuilder(64);
            Native.GetClassName(h, c, 64);
            string n = c.ToString();
            if (n == "Progman" || n == "WorkerW" || n.StartsWith("Windows.UI.Core") || n.StartsWith("XamlExplorerHost")) return false;
            System.Drawing.Rectangle b = WF.Screen.FromHandle(h).Bounds;
            return r.L == b.Left && r.T == b.Top && r.R == b.Right && r.B == b.Bottom;
        }

        // ---------- behaviour ----------
        void Set(Mood m, double seconds)
        {
            view.Mood = m; view.T = 0; moodFor = seconds; lift = 0; petting = 0;
            if (m != Mood.Ball && m != Mood.Crouch && m != Mood.Leap) HideBall();
        }

        void Speak(string s) { view.Say = s; sayUntil = view.Clock + 1.6; }
        void Pet() { Set(Mood.Happy, 3); Speak(rnd.Next(2) == 0 ? "purrr" : "meow!"); }

        void Release()
        {
            pressed = false; win.ReleaseMouseCapture();
            if (view.Mood == Mood.Held) { pos = Clamp(pos); Set(Mood.Sit, 1.5); }
            else Pet();
        }

        void StartBall()
        {
            Set(Mood.Ball, 25);
            kicks = 0; ballOut = true;
            ball = Clamp(new Point(pos.X + (rnd.Next(2) * 2 - 1) * 90, pos.Y));
            Kick();
            PlaceBall();
            if (!hiddenForFullscreen) ballWin.Show();
        }

        void HideBall() { if (ballOut) { ballOut = false; ballWin.Hide(); } }
        void PlaceBall() { ballWin.Left = ball.X - 14; ballWin.Top = ball.Y - 26; }
        void Kick() { double a = Rand(0, Math.PI * 2), v = Rand(380, 680); ballV = new Vector(Math.Cos(a) * v, Math.Sin(a) * v * .7); }

        void Decide()
        {
            double r = rnd.NextDouble();
            if (r < .32) { target = RandomSpot(); Set(Mood.Walk, 40); }
            else if (r < .50) { target = RandomSpot(); Set(Mood.Run, 20); }
            else if (r < .62) StartBall();
            else if (r < .72) { if (follow) Set(Mood.Chase, 10); else { target = RandomSpot(); Set(Mood.Run, 20); } }
            else if (r < .79) { Set(Mood.Spin, 2.2); target = pos; }
            else if (r < .87) Set(Mood.Groom, Rand(2.5, 5));
            else if (r < .96) Set(Mood.Sit, Rand(1.5, 4));
            else Set(Mood.Sleep, Rand(8, 16));
        }

        bool MoveTo(Point t, double speed, double dt)
        {
            Vector d = t - pos;
            double step = speed * Math.Sqrt(S) * dt;
            if (Math.Abs(d.X) > 3) view.Left = d.X < 0;
            view.Phase += speed * dt / 11;
            if (d.Length <= step) { pos = t; return true; }
            d.Normalize(); pos += d * step;
            return false;
        }

        void Pounce(Point at, bool isBall)
        {
            leapAtBall = isBall; target = at; view.Left = at.X < pos.X;
            Set(Mood.Crouch, isBall ? .35 : .8);
        }

        void Tick()
        {
            double now = watch.Elapsed.TotalSeconds, dt = Math.Min(.1, now - last);
            last = now;
            if (now > nextScreenCheck)
            {
                nextScreenCheck = now + 1;
                bool full = FullscreenApp();
                if (full != hiddenForFullscreen)
                {
                    hiddenForFullscreen = full;
                    if (full) { win.Hide(); ballWin.Hide(); }
                    else { win.Show(); if (ballOut) ballWin.Show(); }
                }
            }
            if (hiddenForFullscreen) return;

            view.Clock = now; view.T += dt;
            petting = Math.Max(0, petting - dt * 8);
            cursor = ReadCursor();
            if (view.Say != null && now > sayUntil) view.Say = null;
            if (pressed && view.Mood != Mood.Held && (cursor - pressAt).Length > 5) { Set(Mood.Held, 9999); Speak("mew?"); }

            Vector look = cursor - new Point(pos.X, pos.Y - 50 * S);
            view.Look = look.Length > 1 ? look / Math.Max(60, look.Length) : new Vector();

            if (ballOut) MoveBall(dt);
            bool over = view.T > moodFor;
            switch (view.Mood)
            {
                case Mood.Held:
                    pos = new Point(cursor.X, cursor.Y + 74 * S); break;
                case Mood.Walk:
                    if (MoveTo(target, 85, dt) || over) Rest(); break;
                case Mood.Run:
                    if (MoveTo(target, 270, dt) || over) Rest(); break;
                case Mood.Chase:
                    // land beside the pointer, not on it, so it never blocks a click
                    Point beside = Clamp(new Point(cursor.X + (pos.X < cursor.X ? -70 : 70) * S, cursor.Y + 30 * S));
                    MoveTo(beside, 250, dt);
                    if (over) Set(Mood.Sit, 2);
                    else if ((beside - pos).Length < 110 * S) Pounce(beside, false);
                    break;
                case Mood.Ball:
                    if (kicks >= 7 || over) { Set(Mood.Sit, 2); break; }
                    MoveTo(Clamp(ball), 330, dt);
                    if ((ball - pos).Length < 80 * S) Pounce(Clamp(ball), true);
                    break;
                case Mood.Crouch:
                    if (over) { leapFrom = pos; Set(Mood.Leap, .42); } break;
                case Mood.Leap:
                    double k = Math.Min(1, view.T / moodFor);
                    pos = leapFrom + (target - leapFrom) * k;
                    lift = Math.Sin(k * Math.PI) * 34 * S;
                    if (k >= 1)
                    {
                        lift = 0;
                        if (leapAtBall && ballOut) { kicks++; Kick(); view.Mood = Mood.Ball; view.T = 0; moodFor = 12; }
                        else Set(Mood.Sit, Rand(1, 2.5));
                    }
                    break;
                case Mood.Spin:
                    // chasing its own tail
                    double a = view.T * 9;
                    pos = Clamp(new Point(target.X + Math.Sin(a) * 20 * S, target.Y + (Math.Cos(a) - 1) * 8 * S));
                    view.Left = Math.Cos(a) < 0; view.Phase += dt * 22;
                    if (over) Set(Mood.Sit, 1.5);
                    break;
                default:
                    if (over && !pressed) Decide(); break;
            }

            win.Left = pos.X - CatView.W / 2 * S;
            win.Top = pos.Y - CatView.Ground * S - lift;
            view.InvalidateVisual();
            // a resting cat needs fewer frames, which saves battery
            int ms = pressed ? 30 : view.Mood == Mood.Sleep ? 90 : view.Mood == Mood.Sit || view.Mood == Mood.Groom ? 60 : 30;
            timer.Interval = TimeSpan.FromMilliseconds(ms);
        }

        void Rest() { if (rnd.Next(3) == 0) Decide(); else Set(Mood.Sit, Rand(.8, 2.5)); }

        void MoveBall(double dt)
        {
            ball += ballV * dt;
            ballV *= Math.Pow(.35, dt);
            Rect r = AreaOf(ball);
            if (ball.X < r.Left + 14) { ball.X = r.Left + 14; ballV.X = Math.Abs(ballV.X); }
            if (ball.X > r.Right - 14) { ball.X = r.Right - 14; ballV.X = -Math.Abs(ballV.X); }
            if (ball.Y < r.Top + 28) { ball.Y = r.Top + 28; ballV.Y = Math.Abs(ballV.Y); }
            if (ball.Y > r.Bottom - 2) { ball.Y = r.Bottom - 2; ballV.Y = -Math.Abs(ballV.Y); }
            ballView.Angle += ballV.X * dt * 5;
            ballView.InvalidateVisual();
            PlaceBall();
        }

        // ---------- pose sheet, for checking the drawing ----------
        static RenderTargetBitmap Render(FrameworkElement v, int w, int h)
        {
            v.Measure(new Size(w, h)); v.Arrange(new Rect(0, 0, w, h));
            RenderTargetBitmap b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            return b;
        }

        public static void Sheet(string file)
        {
            Mood[] moods = { Mood.Walk, Mood.Run, Mood.Sit, Mood.Groom, Mood.Sleep, Mood.Crouch, Mood.Leap, Mood.Held, Mood.Happy, Mood.Walk, Mood.Sit, Mood.Sit };
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.LightSteelBlue, null, new Rect(0, 0, 1120, 780));
                for (int i = 0; i < moods.Length; i++)
                {
                    CatView v = new CatView();
                    v.Mood = moods[i]; v.Scale = 2; v.Clock = 1.2; v.T = .5; v.Phase = .9; v.Left = i == 9;
                    v.Coat = Coat.All[i < 9 ? 0 : i - 8];
                    if (i == 8) v.Say = "meow!";
                    dc.DrawImage(Render(v, 280, 260), new Rect(i % 4 * 280, i / 4 * 260, 280, 260));
                }
            }
            RenderTargetBitmap b = new RenderTargetBitmap(1120, 780, 96, 96, PixelFormats.Pbgra32);
            b.Render(dv);
            PngBitmapEncoder e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(file)) e.Save(f);
        }
    }
}
