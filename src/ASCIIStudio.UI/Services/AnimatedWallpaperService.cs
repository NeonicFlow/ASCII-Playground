using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Models;
using ASCIIStudio.UI.Views;

namespace ASCIIStudio.UI.Services;

/// <summary>
/// Plays animated GIF or video (MP4/WMV/AVI/MOV) files as live ASCII desktop wallpaper up to 60 FPS, with audio toggle.
/// </summary>
public sealed class AnimatedWallpaperService : IDisposable
{
    private readonly ImageToAsciiConverter _converter;

    private WallpaperHostWindow? _hostWindow;
    private DispatcherTimer? _gifTimer;
    private DispatcherTimer? _videoTimer;

    private AsciiDocument[] _gifFrames = [];
    private int[] _gifDelaysMs = [];
    private int _gifIndex;
    private bool _videoBusy;

    public bool IsRunning { get; private set; }

    public event Action<bool>? StateChanged;
    public event Action? MediaFailedReset;

    public AnimatedWallpaperService(ImageToAsciiConverter converter)
    {
        _converter = converter;
    }

    public AsciiDocument LoadFirstFramePreview(string filePath, ImageAsciiOptions options)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var decoder = new GifBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0)
            throw new InvalidDataException("GIF contains no frames.");
        return _converter.Convert(decoder.Frames[0], options);
    }

    public void StartGifWallpaper(string gifPath, WallpaperOptions wpOptions, int fpsOverride = 0)
    {
        Stop();

        using var fs = new FileStream(gifPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var decoder = new GifBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0)
            throw new InvalidDataException("GIF has no frames.");

        uint fgArgb = ToArgb(wpOptions.ForegroundColor, 0xFFFFFFFFu);
        int widthChars = Math.Clamp(wpOptions.DetailWidthChars, 20, 320);

        var imgOpts = new ImageAsciiOptions(
            WidthChars: widthChars,
            Ramp: wpOptions.Ramp,
            Colored: wpOptions.ColoredImage,
            Gamma: wpOptions.Gamma,
            Brightness: wpOptions.Brightness,
            Contrast: wpOptions.Contrast,
            Saturation: wpOptions.Saturation,
            ColorFilter: wpOptions.ColorFilter,
            DefaultForegroundArgb: fgArgb);

        _gifFrames = new AsciiDocument[decoder.Frames.Count];
        _gifDelaysMs = new int[decoder.Frames.Count];

        for (int i = 0; i < decoder.Frames.Count; i++)
        {
            var frame = decoder.Frames[i];
            _gifFrames[i] = _converter.Convert(frame, imgOpts);
            _gifDelaysMs[i] = fpsOverride > 0 ? Math.Max(16, 1000 / Math.Clamp(fpsOverride, 1, 60)) : ReadGifDelayMs(frame);
        }

        _gifIndex = 0;
        OpenHostWindow(wpOptions.BackgroundColor, wpOptions.StretchToFill);
        _hostWindow!.UpdateFrame(_gifFrames[0]);

        _gifTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(_gifDelaysMs[0])
        };
        _gifTimer.Tick += (_, _) =>
        {
            if (_gifFrames.Length == 0 || _hostWindow == null) return;
            _gifIndex = (_gifIndex + 1) % _gifFrames.Length;
            _hostWindow.UpdateFrame(_gifFrames[_gifIndex]);
            _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifDelaysMs[_gifIndex]);
        };
        _gifTimer.Start();

        IsRunning = true;
        StateChanged?.Invoke(true);
    }

    public void StartVideoWallpaper(string videoPath, WallpaperOptions wpOptions, int fps = 30)
    {
        Stop();

        int targetCols = Math.Clamp(wpOptions.DetailWidthChars, 20, 320);
        uint fgArgb = ToArgb(wpOptions.ForegroundColor, 0xFFFFFFFFu);

        var imgOpts = new ImageAsciiOptions(
            WidthChars: targetCols,
            Ramp: wpOptions.Ramp,
            Colored: wpOptions.ColoredImage,
            Gamma: wpOptions.Gamma,
            Brightness: wpOptions.Brightness,
            Contrast: wpOptions.Contrast,
            Saturation: wpOptions.Saturation,
            ColorFilter: wpOptions.ColorFilter,
            DefaultForegroundArgb: fgArgb);

        OpenHostWindow(wpOptions.BackgroundColor, wpOptions.StretchToFill);
        var host = _hostWindow!;
        var media = host.VideoElement;

        int capW = Math.Clamp(targetCols * 2, 160, 480);
        int capH = Math.Max(90, (int)Math.Round(capW * 9.0 / 16.0));
        media.Width = capW;
        media.Height = capH;
        media.IsMuted = !wpOptions.EnableVideoAudio;
        media.Volume = wpOptions.EnableVideoAudio ? 0.7 : 0.0;

        media.MediaOpened += (_, _) =>
        {
            if (media.NaturalVideoWidth > 0 && media.NaturalVideoHeight > 0)
            {
                int w = Math.Clamp(targetCols * 2, 160, 480);
                int h = Math.Max(90, (int)Math.Round(w * ((double)media.NaturalVideoHeight / media.NaturalVideoWidth)));
                media.Width = w;
                media.Height = h;
            }
            media.Play();
        };

        media.MediaEnded += (_, _) =>
        {
            media.Position = TimeSpan.Zero;
            media.Play();
        };

        media.MediaFailed += (_, _) =>
        {
            // Silently reset unsupported/corrupt video codec streams instead of showing raw errors
            Stop();
            MediaFailedReset?.Invoke();
        };

        media.Source = new Uri(Path.GetFullPath(videoPath), UriKind.Absolute);
        media.Play();

        int intervalMs = Math.Clamp(1000 / Math.Clamp(fps, 1, 60), 16, 1000);
        _videoTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(intervalMs)
        };
        _videoTimer.Tick += (_, _) => CaptureLiveMediaElementFrame(host, media, imgOpts);
        _videoTimer.Start();

        IsRunning = true;
        StateChanged?.Invoke(true);
    }

    public void Stop()
    {
        _gifTimer?.Stop();
        _gifTimer = null;

        _videoTimer?.Stop();
        _videoTimer = null;

        if (_hostWindow != null)
        {
            try
            {
                _hostWindow.VideoElement.Stop();
                _hostWindow.VideoElement.Close();
                _hostWindow.VideoElement.Source = null;
            }
            catch
            {
            }
            _hostWindow.Close();
            _hostWindow = null;
        }

        _gifFrames = [];
        _gifDelaysMs = [];

        if (IsRunning)
        {
            IsRunning = false;
            StateChanged?.Invoke(false);
        }
    }

    private void OpenHostWindow(Color backgroundColor, bool stretchToFill)
    {
        Color bg = backgroundColor.A == 0 ? Color.FromRgb(0, 0, 0) : backgroundColor;
        _hostWindow = new WallpaperHostWindow(bg, stretchToFill);
        _hostWindow.Show();
    }

    private void CaptureLiveMediaElementFrame(WallpaperHostWindow host, MediaElement media, ImageAsciiOptions opts)
    {
        if (_videoBusy || _hostWindow == null || !media.HasVideo)
            return;

        _videoBusy = true;
        try
        {
            int w = Math.Max(32, (int)media.Width);
            int h = Math.Max(32, (int)media.Height);

            // Render via VisualBrush at full opacity so the hidden live MediaElement stays invisible on desktop
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var vb = new VisualBrush(media) { Stretch = Stretch.Fill };
                dc.DrawRectangle(vb, null, new Rect(0, 0, w, h));
            }

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();

            var doc = _converter.Convert(rtb, opts);
            host.UpdateFrame(doc);
        }
        catch
        {
        }
        finally
        {
            _videoBusy = false;
        }
    }

    private static int ReadGifDelayMs(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata meta && meta.ContainsQuery("/grctlext/Delay"))
            {
                object? raw = meta.GetQuery("/grctlext/Delay");
                if (raw is ushort centiseconds && centiseconds > 0)
                    return Math.Clamp(centiseconds * 10, 16, 1000);
            }
        }
        catch
        {
        }
        return 60;
    }

    private static uint ToArgb(Color c, uint fallback) =>
        c.A == 0 ? fallback : ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;

    public void Dispose() => Stop();
}
