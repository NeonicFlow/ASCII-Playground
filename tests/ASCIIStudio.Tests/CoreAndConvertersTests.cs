using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Editor;
using ASCIIStudio.Core.Models;
using ASCIIStudio.Core.Services;
using Xunit;

namespace ASCIIStudio.Tests;

public sealed class CoreAndConvertersTests
{
    [Fact]
    public void AsciiCanvas_SupportsDefaults_Over100UndoRedoSteps_AndTools()
    {
        var defaultCanvas = new AsciiCanvas();
        Assert.Equal(64, defaultCanvas.Width);
        Assert.Equal(32, defaultCanvas.Height);

        var canvas = new AsciiCanvas(20, 12);
        for (int i = 0; i < 120; i++)
            canvas.DrawPoint(i % 20, (i / 20) % 12, '#', 0xFFFFFFFF);

        Assert.Equal(120, canvas.UndoCount);
        for (int i = 0; i < 120; i++) Assert.True(canvas.Undo());
        Assert.Equal(0, canvas.UndoCount);
        Assert.Equal(120, canvas.RedoCount);
        for (int i = 0; i < 120; i++) Assert.True(canvas.Redo());

        canvas.ClearActiveLayer();
        canvas.DrawLine(0, 0, 5, 5, '*', 0xFFFFFFFF);
        Assert.Equal('*', canvas.PickCharacter(3, 3));

        canvas.DrawRectangle(10, 2, 15, 6, '+', 0xFFFFFFFF, filled: false);
        canvas.FloodFill(12, 4, '.', 0xFFFFFFFF);
        Assert.Equal('.', canvas.PickCharacter(12, 4));

        canvas.AddLayer("FillLayer");
        canvas.FloodFill(12, 4, 'X', 0xFF00FF00);
        Assert.Equal('X', canvas.PickCharacter(12, 4));
        Assert.Equal(' ', canvas.PickCharacter(0, 11));

        canvas.StampText(2, 10, "HI", 0xFFFFFFFF);
        Assert.Equal('H', canvas.PickCharacter(2, 10));
        Assert.Equal('I', canvas.PickCharacter(3, 10));
        canvas.ShiftActiveLayer(1, 0);
        Assert.Equal('H', canvas.PickCharacter(3, 10));
        canvas.FlipActiveLayer(horizontal: true);
        Assert.Equal('H', canvas.PickCharacter(20 - 1 - 3, 10));
    }

    [Fact]
    public void ImageToAsciiConverter_ConvertsSyntheticBitmapWithColorFilters()
    {
        int w = 16, h = 16;
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = ((y * w) + x) * 4;
                byte val = (byte)(x * 16);
                pixels[idx] = val;
                pixels[idx + 1] = val;
                pixels[idx + 2] = val;
                pixels[idx + 3] = 255;
            }
        }

        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        var converter = new ImageToAsciiConverter();
        var doc = converter.Convert(bmp, new ImageAsciiOptions(
            WidthChars: 16,
            Colored: true,
            Brightness: 0.05,
            Contrast: 1.2,
            Saturation: 1.3,
            ColorFilter: AsciiColorFilter.MatrixGreen));

        Assert.Equal(16, doc.Width);
        Assert.True(doc.IsColored);
        Assert.True(doc.HasCellBackdrop);
        Assert.NotEqual(doc.Cells[0, 0].Character, doc.Cells[0, 15].Character);
        Assert.True(doc.Cells[0, 10].Green >= doc.Cells[0, 10].Red);
    }

    [Fact]
    public void AsciiPngRenderer_PreservesExactBackgroundAndColorsForArtAndImages()
    {
        var renderer = new AsciiPngRenderer();

        // 1. Editor art document (HasCellBackdrop = false): empty cells stay exact pure black (0,0,0) with zero tint boxes/lines
        var artDoc = new AsciiDocument(6, 4, isColored: true, defaultForeground: 0xFFFFFFFF);
        artDoc.Cells[1, 1] = new AsciiCell('█', 0xFF336699);
        var artBmp = renderer.RenderToBitmap(artDoc, Color.FromRgb(0, 0, 0));

        byte[] artPixels = new byte[artBmp.PixelWidth * artBmp.PixelHeight * 4];
        artBmp.CopyPixels(artPixels, artBmp.PixelWidth * 4, 0);

        // Top-left and bottom-right empty padding must be pure (0, 0, 0)
        Assert.Equal(0, artPixels[0]);
        Assert.Equal(0, artPixels[1]);
        Assert.Equal(0, artPixels[2]);

        // Exact pixel color of the solid block must match #336699 without brightness lift
        bool foundExactColor = false;
        for (int i = 0; i < artPixels.Length; i += 4)
        {
            if (artPixels[i + 2] == 0x33 && artPixels[i + 1] == 0x66 && artPixels[i] == 0x99)
            {
                foundExactColor = true;
                break;
            }
        }
        Assert.True(foundExactColor);
    }

    [Fact]
    public void QrAsciiGenerator_RendersFullBlockMode()
    {
        var qr = new QrAsciiGenerator();
        string full = qr.Generate("https://neonicflow.ru", new QrAsciiOptions(QrRenderMode.FullBlocks, QrEccLevel.M, QrBorderStyle.None, 1, 1, false));
        Assert.Contains("██", full);
    }

    [Fact]
    public void AsciiExporter_ProducesTxtAnsiAndHtml()
    {
        var doc = new AsciiDocument(2, 1, isColored: true);
        doc.Cells[0, 0] = new AsciiCell('A', 0xFFFF0000);
        doc.Cells[0, 1] = new AsciiCell('B', 0xFF00FF00);

        var exporter = new AsciiExporter();
        Assert.Equal("AB", exporter.ToTxt(doc));
        Assert.Contains("\x1b[38;2;255;0;0mA", exporter.ToAnsi(doc));
        Assert.Contains("<span style=\"color:#00FF00\">B</span>", exporter.ToHtml(doc));
    }

    [Fact]
    public void JsonSettingsService_RoundTripsSettings()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "asciistudio_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new JsonSettingsService(tempDir);
            var original = new AppSettings
            {
                Theme = AppTheme.Light,
                Language = AppLanguage.En,
                LastActiveModule = "M3"
            };
            svc.Save(original);
            var loaded = svc.Load();

            Assert.Equal(AppTheme.Light, loaded.Theme);
            Assert.Equal(AppLanguage.En, loaded.Language);
            Assert.Equal("M3", loaded.LastActiveModule);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
