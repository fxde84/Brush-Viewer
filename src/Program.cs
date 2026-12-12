using System;
using System.Reflection;
using System.Runtime.Versioning;
using System.Windows;

[assembly: AssemblyTitle(BrushViewer.Program.AppName)]
[assembly: AssemblyProduct(BrushViewer.Program.AppName)]
[assembly: AssemblyDescription("View, resize and assemble brush tips into custom packs")]
[assembly: AssemblyVersion("0.6.0.0")]
[assembly: AssemblyFileVersion("0.6.0.0")]
[assembly: AssemblyInformationalVersion("0.6.0+dev")]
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
                        await workbench.OpenFilesAsync(args);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(workbench.Window, ex.GetBaseException().Message, AppText.Get("LibraryOpenFailed"),
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                };
                workbench.Window.Loaded += start;
                return application.Run(workbench.Window);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.GetBaseException().Message, AppText.Get("AppStartFailed", AppName),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
