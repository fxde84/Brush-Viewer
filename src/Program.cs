using System;
using System.Reflection;
using System.Runtime.Versioning;
using System.Windows;

[assembly: AssemblyTitle(BrushViewer.Program.AppName)]
[assembly: AssemblyProduct(BrushViewer.Program.AppName)]
[assembly: AssemblyDescription("Pinselspitzen ansehen, skalieren und zu eigenen Brush Packs zusammenstellen")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace BrushViewer
{
    internal static class Program
    {
        internal const string AppName = "FX Brush Viewer";

        [STAThread]
        private static int Main(string[] args)
        {
            AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false);
            AppContext.SetSwitch("Switch.System.Windows.DoNotUsePresentationDpiCapabilityTier2OrGreater", false);
            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var workbench = new Workbench();
                application.MainWindow = workbench.Window;
                RoutedEventHandler start = null;
                start = async delegate
                {
                    workbench.Window.Loaded -= start;
                    try
                    {
                        await workbench.StartAsync(args.Length > 0 ? args[0] : null);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(workbench.Window, ex.GetBaseException().Message, "Bibliothek konnte nicht geöffnet werden",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                };
                workbench.Window.Loaded += start;
                return application.Run(workbench.Window);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.GetBaseException().Message, AppName + " konnte nicht gestartet werden",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
