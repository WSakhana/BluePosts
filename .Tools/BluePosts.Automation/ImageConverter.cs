using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace BluePosts.Automation;

internal static class ImageConverter
{
    // ImageSharp 3.1 has unpatched advisories in its TIFF and ICC code, and patched versions need a paid license.
    // Images come from the web, so only decode the formats posts use and never read embedded metadata.
    private static readonly DecoderOptions DecoderOptions = new()
    {
        Configuration = new Configuration(
            new PngConfigurationModule(),
            new JpegConfigurationModule(),
            new GifConfigurationModule(),
            new WebpConfigurationModule(),
            new BmpConfigurationModule()),
        SkipMetadata = true,
        MaxFrames = 1
    };

    public static GeneratedImageEntry ConvertToJpeg(Stream source, string destinationFile)
    {
        using var image = Image.Load<Rgb24>(DecoderOptions, source);

        const double maxWidth = 720.0;
        const double maxHeight = 420.0;
        var scale = Math.Min(1.0, Math.Min(maxWidth / image.Width, maxHeight / image.Height));
        var drawWidth = Math.Max(1, (int)Math.Round(image.Width * scale, MidpointRounding.AwayFromZero));
        var drawHeight = Math.Max(1, (int)Math.Round(image.Height * scale, MidpointRounding.AwayFromZero));
        var texWidth = GetNextPowerOfTwo(drawWidth);
        var texHeight = GetNextPowerOfTwo(drawHeight);

        using var resized = image.Clone(context => context.Resize(new ResizeOptions
        {
            Mode = ResizeMode.Stretch,
            Size = new Size(drawWidth, drawHeight)
        }));

        using var bitmap = new Image<Rgb24>(texWidth, texHeight, Color.Black);
        bitmap.Mutate(context => context.DrawImage(resized, new Point(0, 0), 1f));
        ExpandEdgePadding(bitmap, drawWidth, drawHeight);

        Directory.CreateDirectory(Path.GetDirectoryName(destinationFile) ?? throw new InvalidOperationException("Destination file must include a directory."));
        using var stream = new MemoryStream();
        bitmap.SaveAsJpeg(stream, new JpegEncoder());
        WriteBytesIfChanged(destinationFile, stream.ToArray());

        return new GeneratedImageEntry(
            File: destinationFile,
            Width: drawWidth,
            Height: drawHeight,
            U: Math.Round((double)drawWidth / texWidth, 6),
            V: Math.Round((double)drawHeight / texHeight, 6));
    }

    private static void ExpandEdgePadding(Image<Rgb24> bitmap, int contentWidth, int contentHeight)
    {
        if (contentWidth <= 0 || contentHeight <= 0)
        {
            return;
        }

        if (contentWidth < bitmap.Width)
        {
            for (var y = 0; y < contentHeight; y++)
            {
                var color = bitmap[contentWidth - 1, y];
                for (var x = contentWidth; x < bitmap.Width; x++)
                {
                    bitmap[x, y] = color;
                }
            }
        }

        if (contentHeight < bitmap.Height)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var color = bitmap[x, contentHeight - 1];
                for (var y = contentHeight; y < bitmap.Height; y++)
                {
                    bitmap[x, y] = color;
                }
            }
        }
    }

    private static int GetNextPowerOfTwo(int value)
    {
        var power = 1;
        while (power < value)
        {
            power *= 2;
        }

        return Math.Max(16, power);
    }

    public static void WriteBytesIfChanged(string path, byte[] content)
    {
        if (File.Exists(path))
        {
            var existing = File.ReadAllBytes(path);
            if (existing.AsSpan().SequenceEqual(content))
            {
                return;
            }
        }

        File.WriteAllBytes(path, content);
    }
}
