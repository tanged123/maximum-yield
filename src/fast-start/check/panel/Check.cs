using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace FastStart
{
    /// <summary>
    /// Checks the loading panel on Windows. A window of the game's kind stops answering, as the game's does while
    /// mods load, and the screen must still show the panel. The rules for the log lines are checked first.
    ///   dotnet run [--project src/fast-start/check/panel] [-- picture.bmp [startup-times.log]]
    /// With a startup-times.log it also prints what the panel would have shown during that start.
    /// </summary>
    internal static class Check
    {
        private const int Width = 1280, Height = 720;
        private static int failures;

        private static void Expect(bool right, string what)
        {
            Console.WriteLine((right ? "OK    " : "WRONG ") + what);
            if (!right) failures++;
        }

        private static int Main(string[] args)
        {
            Rules();
            if (args.Length > 1) Replay(args[1]);
            if (OperatingSystem.IsWindows()) 
            {
                Screen(args.Length > 0 ? args[0] : null);
                Fonts();
                if (args.Length > 0) SaveStrip(Path.ChangeExtension(args[0], null) + "-strip.bmp");
            }
            else Console.WriteLine("Not on Windows: the panel itself is not checked.");
            Console.WriteLine(failures == 0 ? "All right." : $"{failures} wrong.");
            return failures == 0 ? 0 : 1;
        }

        private static void Rules()
        {
            var progress = new LoadingProgress(50);
            progress.Read("BepInEx", "Loading [Sukhoi Su-57 Felon 1.2.0]");
            progress.Read("BepInEx", "Loading [Poeing Pack 0.4]");
            Expect(progress.At(10) is PanelContent a && a.Visible && a.Left == "Poeing Pack" && a.Right == "10 of about 50 s", "plugins loading");
            progress.Read("Unity Log", "0.000: [StartupTimer] FirstFrame time=20.055 delta=2.548");
            Expect(progress.At(21) is PanelContent b && !b.Visible, "hidden during the logo");
            progress.Read("Unity Log", "5.967: [StartupTimer] MainMenu.Awake time=23.352 delta=0.022");
            progress.Read("Unity Log", "[Su-57] Fitted gear");
            Expect(progress.At(25) is PanelContent c && c.Visible && c.Left == "Sukhoi Su-57 Felon" && c.Progress == 0.5f, "a mod named by its short name");
            progress.Read("Unity Log", "[Nobody] text");
            progress.Read("Poeing Pack", "Registered P-5");
            Expect(progress.At(60) is PanelContent d && d.Left == "Poeing Pack" && d.Right == "60 s" && d.Progress < 1, "slower than last time");
            Expect(progress.Read("Unity Log", "33.642: [StartupTimer] MainMenu loaded time=51.123 delta=27.772"), "the end is seen");
            Expect(progress.At(52) == null && !progress.Read("Unity Log", "[StartupTimer] MainMenu loaded"), "gone afterwards, and only once");
            Expect(new LoadingProgress(0).At(5) is PanelContent e && e.Progress < 0 && e.Right == "5 s", "first start");
            Expect(new LoadingProgress(0).At(1000) == null, "gives up");
        }

        private static void Replay(string path)
        {
            var progress = new LoadingProgress(50);
            string before = null;
            foreach (string line in File.ReadLines(path))
            {
                string[] part = line.Split('\t');
                if (part.Length < 7) continue;
                progress.Read(part[5], part[6]);
                double at = double.Parse(part[0], CultureInfo.InvariantCulture);
                string now = progress.At(at) is PanelContent c ? (c.Visible ? c.Left : "(hidden)") : "(over)";
                if (now != before) Console.WriteLine($"{at,8:F2}  {now}");
                before = now;
                if (now == "(over)") return;
            }
        }

        private static void Screen(string picture)
        {
            LoadingPanel.KeepWindowNormal();
            IntPtr game = StandInGame();
            var progress = new LoadingProgress(12);
            progress.Read("BepInEx", "Loading [Sukhoi Su-57 Felon 1.2.0]");
            var clock = Stopwatch.StartNew();
            Exception failed = null;
            bool over = false;
            LoadingPanel.Start(() => over ? null : progress.At(clock.Elapsed.TotalSeconds), e => failed = e);

            // From here on this thread, which owns the window, answers nothing, like the game's.
            Thread.Sleep(3000);
            int early = Count(LoadingPanel.Gold, picture);
            Thread.Sleep(4000);
            SetCursorPos(100, 100);
            mouse_event(2, 0, 0, 0, IntPtr.Zero);
            mouse_event(4, 0, 0, 0, IntPtr.Zero);
            Thread.Sleep(1500);
            int late = Count(LoadingPanel.Gold, null);
            Console.WriteLine($"Bar: {early} points after 3 s, {late} after 8.5 s. Windows calls the game hung: {IsHungAppWindow(game)}.");
            Expect(failed == null, "no error in the panel" + (failed == null ? "" : ": " + failed));
            Expect(early > 100, "the bar shows");
            Expect(late > early * 3 / 2, "the bar grows while the game answers nothing");
            Expect(FindWindowW("Ghost", null) == IntPtr.Zero, "Windows didn't grey the window out after a click");
            over = true;
            Thread.Sleep(500);
            Expect(FindWindowW("FastStartLoadingPanel", null) == IntPtr.Zero, "the panel is gone at the end");
        }

        private static IntPtr StandInGame()
        {
            var kind = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(),
                Procedure = GetProcAddress(GetModuleHandleW("user32.dll"), "DefWindowProcW"),
                Instance = GetModuleHandleW(null),
                Background = CreateSolidBrush(0xC8D0D0),
                Name = "UnityWndClass",
            };
            RegisterClassExW(ref kind);
            IntPtr window = CreateWindowExW(0, kind.Name, "Stand-in for the game", 0x90000000, 0, 0, Width, Height, IntPtr.Zero, IntPtr.Zero, kind.Instance, IntPtr.Zero);
            SetForegroundWindow(window);
            for (int i = 0; i < 20; i++)
            {
                while (PeekMessageW(out Message message, IntPtr.Zero, 0, 0, 1)) DispatchMessageW(ref message);
                Thread.Sleep(20);
            }
            return window;
        }

        /// <summary>Windows picks another font without a word when it doesn't have the one asked for.</summary>
        private static void Fonts()
        {
            IntPtr screen = GetDC(IntPtr.Zero), canvas = CreateCompatibleDC(screen);
            foreach (string face in new[] { LoadingPanel.TitleFont, LoadingPanel.TextFont })
            {
                IntPtr font = CreateFontW(-24, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 4, 0, face), before = SelectObject(canvas, font);
                var used = new System.Text.StringBuilder(64);
                GetTextFaceW(canvas, used.Capacity, used);
                Expect(used.ToString() == face, $"font {face}: Windows uses {used}");
                SelectObject(canvas, before);
                DeleteObject(font);
            }
            DeleteDC(canvas);
            ReleaseDC(IntPtr.Zero, screen);
        }

        /// <summary>The strip alone, as large as on a screen of 3440 x 1440.</summary>
        private static void SaveStrip(string picture)
        {
            int width = 3440, height = LoadingPanel.HeightFor(1440);
            IntPtr screen = GetDC(IntPtr.Zero), canvas = CreateCompatibleDC(screen), copy = CreateCompatibleBitmap(screen, width, height);
            IntPtr before = SelectObject(canvas, copy);
            LoadingPanel.Paint(canvas, width, height, new PanelContent { Progress = 57 / 94f, Title = "LOADING MODS", Left = "Poeing Pack", Right = "57 of about 94 s" });
            SelectObject(canvas, before);
            Save(picture, canvas, copy, width, height);
            DeleteObject(copy);
            DeleteDC(canvas);
            ReleaseDC(IntPtr.Zero, screen);
        }

        /// <summary>Reads a bitmap's points, blue, green, red and one unused, and saves them as a picture if asked.</summary>
        private static byte[] Save(string picture, IntPtr canvas, IntPtr bitmap, int width, int height)
        {
            var header = new int[] { 40, width, -height, 1 | 32 << 16, 0, width * height * 4, 0, 0, 0, 0 };
            var points = new byte[width * height * 4];
            GetDIBits(canvas, bitmap, 0, (uint)height, points, header, 0);
            if (picture == null) return points;
            using var file = new BinaryWriter(File.Create(picture));
            file.Write((ushort)0x4D42);
            file.Write(54 + points.Length);
            file.Write(0);
            file.Write(54);
            foreach (int number in header) file.Write(number);
            file.Write(points);
            return points;
        }

        /// <summary>How many points of the screen have this colour. Also saves the screen as a picture if asked.</summary>
        private static int Count(uint color, string picture)
        {
            IntPtr screen = GetDC(IntPtr.Zero), canvas = CreateCompatibleDC(screen), copy = CreateCompatibleBitmap(screen, Width, Height);
            IntPtr before = SelectObject(canvas, copy);
            BitBlt(canvas, 0, 0, Width, Height, screen, 0, 0, 0x40CC0020);
            SelectObject(canvas, before);
            byte[] points = Save(picture, canvas, copy, Width, Height);
            DeleteObject(copy);
            DeleteDC(canvas);
            ReleaseDC(IntPtr.Zero, screen);
            // Allow for a small difference.
            int count = 0;
            for (int i = 0; i < points.Length; i += 4)
                if (Near(points[i], color >> 16) && Near(points[i + 1], color >> 8) && Near(points[i + 2], color)) count++;
            return count;

            static bool Near(byte a, uint b) => Math.Abs(a - (int)(b & 255)) < 12;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public IntPtr WParam, LParam;
            public uint Time;
            public int X, Y;
            public uint Private;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            public int Size;
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string Menu, Name;
            public IntPtr SmallIcon;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WindowClass kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowExW(uint extended, string kind, string title, uint style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref Message message);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string kind, string title);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint what, int x, int y, uint data, IntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr canvas);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr canvas);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr canvas, int width, int height);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr canvas, IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr canvas);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint color);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern int GetTextFaceW(IntPtr canvas, int size, System.Text.StringBuilder face);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
            uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitch, string face);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int fromX, int fromY, uint how);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr canvas, IntPtr picture, uint first, uint lines, byte[] points, int[] header, uint use);
    }
}
