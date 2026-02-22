using System.Buffers.Binary;

static int ReadInt32BigEndian(ReadOnlySpan<byte> bytes)
{
    return BinaryPrimitives.ReadInt32BigEndian(bytes);
}

static (int width, int height) ReadPngDimensions(ReadOnlySpan<byte> pngBytes)
{
    // PNG signature
    ReadOnlySpan<byte> signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    if (pngBytes.Length < 8 || !pngBytes[..8].SequenceEqual(signature))
    {
        throw new InvalidOperationException("Input is not a PNG file (bad signature).");
    }

    // First chunk should be IHDR.
    // Layout: length(4, BE), type(4), data(length), crc(4)
    if (pngBytes.Length < 8 + 4 + 4 + 13 + 4)
    {
        throw new InvalidOperationException("PNG file too small to contain IHDR chunk.");
    }

    var offset = 8;
    var ihdrLength = ReadInt32BigEndian(pngBytes.Slice(offset, 4));
    offset += 4;

    if (ihdrLength != 13)
    {
        throw new InvalidOperationException($"Unexpected IHDR length: {ihdrLength} (expected 13).");
    }

    var chunkType = pngBytes.Slice(offset, 4);
    offset += 4;

    if (!(chunkType[0] == (byte)'I' && chunkType[1] == (byte)'H' && chunkType[2] == (byte)'D' && chunkType[3] == (byte)'R'))
    {
        throw new InvalidOperationException("PNG does not start with IHDR chunk.");
    }

    var ihdrData = pngBytes.Slice(offset, 13);
    var width = ReadInt32BigEndian(ihdrData.Slice(0, 4));
    var height = ReadInt32BigEndian(ihdrData.Slice(4, 4));

    if (width <= 0 || height <= 0)
    {
        throw new InvalidOperationException($"Invalid PNG dimensions: {width}x{height}.");
    }

    return (width, height);
}

static byte ToIcoDimByte(int dim)
{
    // In ICO directory entries, 0 means 256.
    if (dim == 256)
    {
        return 0;
    }

    if (dim < 1 || dim > 255)
    {
        // We can still embed the PNG, but the directory entry cannot represent this.
        // Use 0 (256) as a fallback to keep the ICO structurally valid.
        return 0;
    }

    return (byte)dim;
}

static void WriteSinglePngIco(string inputPngPath, string outputIcoPath)
{
    var pngBytes = File.ReadAllBytes(inputPngPath);
    var (width, height) = ReadPngDimensions(pngBytes);

    var outDir = Path.GetDirectoryName(outputIcoPath);
    if (!string.IsNullOrWhiteSpace(outDir))
    {
        Directory.CreateDirectory(outDir);
    }

    using var fs = File.Open(outputIcoPath, FileMode.Create, FileAccess.Write, FileShare.Read);
    using var bw = new BinaryWriter(fs);

    // ICONDIR
    bw.Write((ushort)0); // reserved
    bw.Write((ushort)1); // type = 1 (icon)
    bw.Write((ushort)1); // count

    // ICONDIRENTRY (one image)
    bw.Write(ToIcoDimByte(width));  // width
    bw.Write(ToIcoDimByte(height)); // height
    bw.Write((byte)0);              // color count
    bw.Write((byte)0);              // reserved
    bw.Write((ushort)1);            // planes (best-effort)
    bw.Write((ushort)32);           // bit count (best-effort)
    bw.Write(pngBytes.Length);      // bytes in resource
    bw.Write(6 + 16);               // image offset

    // Image data (PNG bytes)
    bw.Write(pngBytes);
}

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PngToIco <input.png> <output.ico>");
    return 2;
}

var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);

if (!File.Exists(input))
{
    Console.Error.WriteLine($"Input PNG not found: {input}");
    return 2;
}

try
{
    WriteSinglePngIco(input, output);
    Console.WriteLine($"Wrote ICO: {output}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    return 1;
}
