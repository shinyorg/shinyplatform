namespace Sample.UITests.DevFlow;

/// <summary>
/// A raw <c>screencap</c> (RGBA_8888): a 12 byte header - width, height, format - plus a 4 byte
/// colour space on Android 12+, then the pixels.
/// </summary>
public sealed class RawScreen
{
    readonly byte[] data;
    readonly int offset;

    RawScreen(byte[] data, int width, int height, int offset)
    {
        this.data = data;
        this.Width = width;
        this.Height = height;
        this.offset = offset;
    }

    public int Width { get; }
    public int Height { get; }

    public static RawScreen Parse(byte[] data)
    {
        var width = BitConverter.ToInt32(data, 0);
        var height = BitConverter.ToInt32(data, 4);
        var pixels = width * height * 4;
        var offset = data.Length - pixels;
        if (offset is not (12 or 16))
            throw new InvalidOperationException($"Not a raw RGBA screencap: {data.Length} bytes for {width}x{height}.");

        return new RawScreen(data, width, height, offset);
    }

    /// <summary>
    /// The number of different colours in a grid of samples over a region, given in fractions of the
    /// screen. A blank card is one or two colours; a page with text, a toolbar and controls is dozens.
    /// </summary>
    public int DistinctColours(double left, double top, double right, double bottom, int step = 6)
    {
        var colours = new HashSet<int>();
        for (var y = (int)(this.Height * top); y < (int)(this.Height * bottom); y += step)
        {
            for (var x = (int)(this.Width * left); x < (int)(this.Width * right); x += step)
            {
                var i = this.offset + (y * this.Width + x) * 4;
                colours.Add(this.data[i] << 16 | this.data[i + 1] << 8 | this.data[i + 2]);
            }
        }
        return colours.Count;
    }
}
