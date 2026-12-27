using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

[assembly: AssemblyTitle("Wave Studio")]
[assembly: AssemblyDescription("Управление JBL Wave Buds для Windows")]
[assembly: AssemblyProduct("Wave Studio")]
[assembly: AssemblyCompany("Wave Studio")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace WaveStudio
{
    internal static class Program
    {
        internal const string Title = "Wave Studio  •  JBL Wave Buds";

        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);

        internal static Application Initialize()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            using (var s = UI.Resource("Theme.xaml"))
                app.Resources = (ResourceDictionary)XamlReader.Load(s);
            return app;
        }

        [STAThread]
        public static int Main()
        {
            using (var one = new Mutex(true, @"Local\WaveStudio.WaveBuds.2090.Win", out bool primary))
            {
                if (!primary)
                {
                    var w = FindWindow(null, Title);
                    if (w != IntPtr.Zero)
                    {
                        if (IsIconic(w)) ShowWindowAsync(w, 9);
                        SetForegroundWindow(w);
                    }
                    return 0;
                }
                try
                {
                    var app = Initialize();
                    var main = new Studio();
                    return app.Run(main);
                }
                catch (Exception failure)
                {
                    MessageBox.Show("Не удалось запустить Wave Studio.\n\n" + failure.GetBaseException().Message,
                        "Wave Studio",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
                finally { one.ReleaseMutex(); }
            }
        }
    }
}

