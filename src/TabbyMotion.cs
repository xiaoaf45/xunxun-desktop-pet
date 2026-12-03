using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

// Every cell uses the same portrait camera and floor. Paw targets were projected by that camera.
sealed class TabbyMotion
{
    private sealed record Manifest(Dictionary<string, int[]> Clips, double[][] Paw, double Stride,
        double[][] RunNeck);
    private readonly Manifest manifest;
    private readonly BitmapSource[] frames;
    internal static readonly Lazy<TabbyMotion> Assets = new(() => new TabbyMotion());
    internal double Stride => manifest.Stride;

    private TabbyMotion()
    {
        using var metadata = Application.GetResourceStream(Resource("json")).Stream;
        manifest = JsonSerializer.Deserialize<Manifest>(metadata, new JsonSerializerOptions
            { PropertyNameCaseInsensitive = true })!;
        var sheet = new BitmapImage(Resource("png"));
        sheet.Freeze();
        frames = new BitmapSource[manifest.Clips.Values.Sum(v => v[1])];
        int columns = sheet.PixelWidth / 272;
        for (int i = 0; i < frames.Length; i++)
        {
            var cell = new CroppedBitmap(sheet, new Int32Rect(i % columns * 272, i / columns * 244, 272, 244));
            cell.Freeze();
            frames[i] = cell;
        }
        RestoreLoungePortraits();
    }

    private void RestoreLoungePortraits()
    {
        var resting = Frame("Settle", 1);
        int width = resting.PixelWidth, height = resting.PixelHeight, stride = width * 4;
        var body = new int[width * height];
        var pixels = new int[body.Length];
        void Read(BitmapSource image, int[] dest) =>
            new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0).CopyPixels(dest, stride, 0);
        Read(resting, body);
        foreach (string clip in new[] { "LoungeLook", "LoungeGroom" })
        {
            var range = manifest.Clips[clip];
            for (int index = range[0]; index < range[0] + range[1]; index++)
            {
                Read(frames[index], pixels);
                for (int p = 0; p < pixels.Length; p++)
                    if ((pixels[p] >>> 24) == 0) pixels[p] = body[p];
                var portrait = BitmapSource.Create(width, height, resting.DpiX, resting.DpiY,
                    PixelFormats.Pbgra32, null, pixels, stride);
                portrait.Freeze();
                frames[index] = portrait;
            }
        }
    }

    private static Uri Resource(string extension) => new($"pack://application:,,,/Assets/tabby-motion.{extension}");
    private static int Index(int count, double phase, bool loop) => loop
        ? (int)Math.Floor((phase - Math.Floor(phase)) * count)
        : (int)Math.Round(Math.Clamp(phase, 0, 1) * (count - 1));

    internal BitmapSource Frame(string clip, double phase, bool loop = false)
    {
        var range = manifest.Clips[clip];
        return frames[range[0] + Index(range[1], phase, loop)];
    }

    internal Point RunNeck(double phase)
    {
        var v = manifest.RunNeck[Index(manifest.RunNeck.Length, phase, true)];
        return new(v[0], v[1]);
    }

    internal Point Paw(double phase)
    {
        var target = manifest.Paw[Index(manifest.Paw.Length, phase, false)];
        return new Point(target[0], target[1]);
    }
}
