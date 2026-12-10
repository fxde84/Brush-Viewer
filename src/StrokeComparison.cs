using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Polyline = System.Windows.Shapes.Polyline;

namespace BrushViewer
{
    internal sealed class StrokeComparison
    {
        private sealed class Pane
        {
            internal BrushTip Original, Scaled;
            internal Image Stroke;
            internal Polyline Guide;
            internal Button Target;
        }

        private readonly Window window;
        private readonly Pane[] panes;
        private readonly Slider size, spacing, opacity;
        private readonly TextBlock status;
        private readonly SemaphoreSlim worker = new SemaphoreSlim(1);
        private Point[] path = StrokePreview.SamplePath();
        private FrameworkElement drawingSurface;
        private PointCollection guide;
        private CancellationTokenSource pending;
        private int cachedSize;
        private bool closed;

        internal static void Show(Window owner, BrushEntry first, BrushEntry second)
        {
            new StrokeComparison(owner, first, second).window.ShowDialog();
        }

        private StrokeComparison(Window owner, BrushEntry first, BrushEntry second)
        {
            using (var stream = typeof(StrokeComparison).Assembly.GetManifestResourceStream("BrushViewer.StrokeComparison.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.Owner = owner;
            window.Icon = owner.Icon;
            window.Language = owner.Language;
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
            window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };
            size = (Slider)window.FindName("SizeSlider");
            spacing = (Slider)window.FindName("SpacingSlider");
            opacity = (Slider)window.FindName("OpacitySlider");
            status = (TextBlock)window.FindName("Status");
            panes = new[] { MakePane(first, 0), MakePane(second, 2) };
            size.ValueChanged += delegate { Refresh(); };
            spacing.ValueChanged += delegate { Refresh(); };
            opacity.ValueChanged += delegate { Refresh(); };
            ((Button)window.FindName("Sample")).Click += delegate { path = StrokePreview.SamplePath(); Refresh(); };
            window.Loaded += delegate { Refresh(); };
            window.Closed += delegate { closed = true; if (pending != null) pending.Cancel(); };
        }

        private Pane MakePane(BrushEntry entry, int column)
        {
            var root = (FrameworkElement)((DataTemplate)window.FindResource("Pane")).LoadContent();
            var host = (Grid)window.FindName("Panes");
            Grid.SetColumn(root, column);
            host.Children.Add(root);
            var name = (TextBlock)root.FindName("TipName");
            name.Text = entry.Name;
            name.ToolTip = entry.Name;
            var origin = (TextBlock)root.FindName("Origin");
            origin.Text = Path.GetFileName(entry.SourcePath) + " · " + entry.Size;
            origin.ToolTip = entry.SourcePath;
            var pane = new Pane
            {
                Original = entry.Tip, Stroke = (Image)root.FindName("Stroke"),
                Guide = (Polyline)root.FindName("Guide"), Target = (Button)root.FindName("Target")
            };
            var surface = (FrameworkElement)root.FindName("Surface");
            surface.Width = StrokePreview.CanvasWidth;
            surface.Height = StrokePreview.CanvasHeight;
            surface.MouseLeftButtonDown += StartPath;
            surface.MouseMove += ExtendPath;
            surface.MouseLeftButtonUp += FinishPath;
            surface.LostMouseCapture += delegate { if (drawingSurface == surface) ClearGuide(); };
            ((Button)root.FindName("Original")).Click += delegate { DetailWindow.Show(window, pane.Original); };
            pane.Target.Click += delegate { if (pane.Scaled != null) DetailWindow.Show(window, pane.Scaled); };
            return pane;
        }

        private async void Refresh()
        {
            if (closed) return;
            if (pending != null) pending.Cancel();
            var request = pending = new CancellationTokenSource();
            var token = request.Token;
            int edge = (int)size.Value, step = (int)spacing.Value, alpha = (int)opacity.Value;
            Point[] strokePath = path;
            foreach (var pane in panes) pane.Target.IsEnabled = cachedSize == edge;
            status.Text = AppText.Get("CompareRendering");
            try
            {
                // Debounce sliders and serialize source resampling for large imported tips.
                await Task.Delay(60, token);
                await worker.WaitAsync(token);
                try
                {
                    bool resize = cachedSize != edge;
                    var scaled = new BrushTip[2];
                    var strokes = new BitmapSource[2];
                    await Task.Run(() =>
                    {
                        for (int i = 0; i < panes.Length; i++)
                        {
                            scaled[i] = resize ? BrushScaling.Resize(panes[i].Original, edge, token) : panes[i].Scaled;
                            strokes[i] = StrokePreview.RenderComparison(scaled[i], strokePath, step, alpha, token);
                        }
                    }, token);
                    token.ThrowIfCancellationRequested();
                    for (int i = 0; i < panes.Length; i++)
                    {
                        panes[i].Scaled = scaled[i];
                        panes[i].Stroke.Source = strokes[i];
                        panes[i].Target.IsEnabled = true;
                    }
                    cachedSize = edge;
                    status.Text = "";
                }
                finally { worker.Release(); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!token.IsCancellationRequested) status.Text = AppText.Get("PreviewError", ex.Message); }
            finally
            {
                if (pending == request) pending = null;
                request.Dispose();
            }
        }

        private void StartPath(object sender, MouseButtonEventArgs e)
        {
            var surface = (FrameworkElement)sender;
            if (!surface.CaptureMouse()) return;
            drawingSurface = surface;
            guide = new PointCollection { Position(e) };
            foreach (var pane in panes)
            {
                pane.Guide.Points = guide;
                pane.Stroke.Opacity = 0.3;
            }
            e.Handled = true;
        }

        private Point Position(MouseEventArgs e)
        {
            Point pos = e.GetPosition(drawingSurface);
            return new Point(Math.Max(0, Math.Min(StrokePreview.CanvasWidth - 1, pos.X)),
                Math.Max(0, Math.Min(StrokePreview.CanvasHeight - 1, pos.Y)));
        }

        private void ExtendPath(object sender, MouseEventArgs e)
        {
            if (drawingSurface != sender) return;
            Point point = Position(e);
            if ((point - guide[guide.Count - 1]).LengthSquared >= 1) guide.Add(point);
        }

        private void FinishPath(object sender, MouseButtonEventArgs e)
        {
            if (drawingSurface != sender) return;
            Point end = Position(e);
            if (end != guide[guide.Count - 1]) guide.Add(end);
            path = guide.ToArray();
            ClearGuide();
            ((FrameworkElement)sender).ReleaseMouseCapture();
            Refresh();
            e.Handled = true;
        }

        private void ClearGuide()
        {
            drawingSurface = null;
            foreach (var pane in panes)
            {
                pane.Guide.Points = null;
                pane.Stroke.Opacity = 1;
            }
            guide = null;
        }
    }
}
