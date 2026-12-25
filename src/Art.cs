using System;
using System.IO;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Only frozen bitmaps cross the STA boundary. Merge concurrent requests for the same icon.
static class Art
{
    static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, List<WeakReference>> waiting = new Dictionary<string, List<WeakReference>>(StringComparer.OrdinalIgnoreCase);
    static readonly BlockingCollection<string> queue = new BlockingCollection<string>();
    static readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    static readonly DrawingImage fallback;
    static Art()
    {
        var shape = new GeometryDrawing(Brushes.LightSkyBlue, null, Geometry.Parse("M0,0 H13 V13 H0 Z M17,0 H30 V13 H17 Z M0,17 H13 V30 H0 Z M17,17 H30 V30 H17 Z"));
        fallback = new DrawingImage(shape);
        fallback.Freeze();
        var thread = new Thread(Load)
        {
            IsBackground = true,
            Name = "App icons"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    static void Load()
    {
        foreach (var path in queue.GetConsumingEnumerable())
        {
            BitmapSource bitmap = null;
            try
            {
                bitmap = Icons.Get(path);
            }
            catch
            {
            }

            if (ui.HasShutdownStarted)
                return;
            var key = path;
            ui.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (bitmap != null)
                {
                    if (cache.Count > 1024)
                        cache.Clear();
                    cache[key] = bitmap;
                    foreach (var reference in waiting[key])
                    {
                        var image = reference.Target as Image;
                        if (image != null)
                            image.Source = bitmap;
                    }
                }

                waiting.Remove(key);
            }));
        }
    }

    public static Image Picture(string file, double size)
    {
        var image = new Image
        {
            Width = size,
            Height = size,
            Source = fallback,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        if (string.IsNullOrEmpty(file))
            return image;
        BitmapSource bitmap;
        if (cache.TryGetValue(file, out bitmap))
        {
            image.Source = bitmap;
            return image;
        }

        if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var icon = new BitmapImage();
                icon.BeginInit();
                icon.CacheOption = BitmapCacheOption.OnLoad;
                icon.DecodePixelWidth = 64;
                icon.UriSource = new Uri(file);
                icon.EndInit();
                icon.Freeze();
                cache[file] = icon;
                image.Source = icon;
            }
            catch
            {
            }
        }
        else
        {
            if (!waiting.ContainsKey(file))
            {
                waiting[file] = new List<WeakReference>();
                queue.Add(file);
            }

            waiting[file].Add(new WeakReference(image));
        }

        return image;
    }
}
