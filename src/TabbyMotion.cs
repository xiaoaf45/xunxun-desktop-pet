using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;

namespace XunXun;

// Every cell uses the same portrait camera and floor. Paw targets were projected by that camera.
sealed class TabbyMotion
{
    private sealed record Manifest(Dictionary<string, int[]> Clips, double[][] Paw, double Stride,
        double[][] RunNeck, double[][] LedgePads);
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

    internal Point LedgePad(double phase)
    {
        var pads = manifest.LedgePads;
        var v = phase >= 1 ? pads[^1] : pads[Index(pads.Length - 1, phase, false)];
        return new Point(v[0], v[1]);
    }
}
