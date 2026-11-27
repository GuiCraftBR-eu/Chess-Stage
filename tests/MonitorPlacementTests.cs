using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ChessStage
{
    internal static class MonitorPlacementTests
    {
        private static readonly StringBuilder report = new StringBuilder();
        private static int failures;

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Screen[] screens = Screen.AllScreens;
            Screen second = screens.Length > 1 ? screens[1] : screens[0];
            Screen third = screens.Length > 2 ? screens[2] : second;
            string settingsPath = Path.Combine(Environment.GetEnvironmentVariable("CHESSSTAGE_DATA_DIR"), "window.json");

            MoveAndClose(second, false, false);
            CheckSaved(settingsPath, second, "normal close");
            OpenAndCheck(second, "normal reopen");

            MoveAndClose(third, true, false);
            CheckSaved(settingsPath, third, "full-screen close");
            OpenAndCheck(third, "full-screen reopen");
            CheckFullScreenExit(third);

            MoveAndClose(second, false, true);
            CheckSaved(settingsPath, second, "minimized close");
            OpenAndCheck(second, "minimized reopen");

            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            File.WriteAllText(settingsPath, "{\"Monitor\":\"not-a-connected-monitor\"}");
            OpenAndCheck(Screen.PrimaryScreen, "missing-monitor fallback");
            OpenWithMonitorArgument(third, third.DeviceName.Substring(third.DeviceName.LastIndexOf("DISPLAY", StringComparison.OrdinalIgnoreCase) + 7), "requested monitor");
            OpenWithMonitorArgument(third, "9999", "unknown requested monitor", third);

            File.WriteAllText(Environment.GetEnvironmentVariable("CHESSSTAGE_MONITOR_REPORT"), report.ToString());
            Environment.ExitCode = failures == 0 ? 0 : 1;
        }

        private static MainWindow NewWindow()
        {
            MainWindow window = new MainWindow(new string[0]);
            window.ShowInTaskbar = false;
            window.Opacity = 0;
            return window;
        }

        private static void MoveAndClose(Screen target, bool fullscreen, bool minimize)
        {
            MainWindow window = NewWindow();
            window.Shown += delegate
            {
                try
                {
                    window.WindowState = FormWindowState.Normal;
                    Rectangle area = target.WorkingArea;
                    window.Bounds = new Rectangle(area.Left + 20, area.Top + 20, 1100, 700);
                    window.WindowState = FormWindowState.Maximized;
                    Application.DoEvents();
                    Check(Screen.FromControl(window).DeviceName == target.DeviceName, "move to " + target.DeviceName);
                    if (fullscreen)
                    {
                        MethodInfo toggle = typeof(MainWindow).GetMethod("ToggleFullScreen", BindingFlags.NonPublic | BindingFlags.Instance);
                        toggle.Invoke(window, null);
                        Application.DoEvents();
                        Check(Screen.FromControl(window).DeviceName == target.DeviceName, "full screen stays on monitor");
                    }
                    if (minimize) window.WindowState = FormWindowState.Minimized;
                }
                catch (Exception exception) { Check(false, "window setup: " + exception.Message); }
                finally { window.Close(); }
            };
            Application.Run(window);
        }

        private static void OpenAndCheck(Screen expected, string name)
        {
            MainWindow window = NewWindow();
            window.Shown += delegate
            {
                try
                {
                    Application.DoEvents();
                    Check(Screen.FromControl(window).DeviceName == expected.DeviceName, name + " on " + expected.DeviceName);
                    Check(window.WindowState == FormWindowState.Maximized, name + " is maximized");
                }
                catch (Exception exception) { Check(false, name + ": " + exception.Message); }
                finally { window.Close(); }
            };
            Application.Run(window);
        }

        private static void CheckFullScreenExit(Screen target)
        {
            MainWindow window = NewWindow();
            window.Shown += delegate
            {
                try
                {
                    window.WindowState = FormWindowState.Normal;
                    Rectangle area = target.WorkingArea;
                    window.Bounds = new Rectangle(area.Left + 20, area.Top + 20, 1100, 700);
                    window.WindowState = FormWindowState.Maximized;
                    Application.DoEvents();
                    MethodInfo toggle = typeof(MainWindow).GetMethod("ToggleFullScreen", BindingFlags.NonPublic | BindingFlags.Instance);
                    toggle.Invoke(window, null);
                    Application.DoEvents();
                    toggle.Invoke(window, null);
                    Application.DoEvents();
                    Check(Screen.FromControl(window).DeviceName == target.DeviceName, "full-screen exit stays on monitor");
                    Check(window.WindowState == FormWindowState.Maximized, "full-screen exit restores maximized state");
                }
                catch (Exception exception) { Check(false, "full-screen exit: " + exception.Message); }
                finally { window.Close(); }
            };
            Application.Run(window);
        }

        private static void OpenWithMonitorArgument(Screen target, string number, string name, Screen expected = null)
        {
            MainWindow window = new MainWindow(new[] { "--monitor=" + number });
            window.ShowInTaskbar = false;
            window.Opacity = 0;
            window.Shown += delegate
            {
                try
                {
                    Application.DoEvents();
                    Screen wanted = expected ?? target;
                    Check(Screen.FromControl(window).DeviceName == wanted.DeviceName, name + " on " + wanted.DeviceName);
                }
                catch (Exception exception) { Check(false, name + ": " + exception.Message); }
                finally { window.Close(); }
            };
            Application.Run(window);
        }

        private static void CheckSaved(string path, Screen expected, string name)
        {
            try
            {
                MainWindow.WindowSettings settings = new JavaScriptSerializer().Deserialize<MainWindow.WindowSettings>(File.ReadAllText(path));
                Check(settings.Monitor == expected.DeviceName, name + " saved " + expected.DeviceName);
            }
            catch (Exception exception) { Check(false, name + ": " + exception.Message); }
        }

        private static void Check(bool passed, string message)
        {
            report.AppendLine((passed ? "PASS " : "FAIL ") + message);
            if (!passed) failures++;
        }
    }
}
