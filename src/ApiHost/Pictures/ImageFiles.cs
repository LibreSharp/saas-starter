using System.Buffers.Binary;

namespace ApiHost.Pictures;

public record ImageInfo(string ContentType, string Extension, int Width, int Height);

// Recognises PNG, JPEG and WebP files by their bytes, and reads their size from the header, without
// decoding them: never trust an upload's Content-Type or file name. The browser crops and resizes
// pictures before uploading them (features/account/pictures.ts), so the server needs no image
// library; this check makes sure what arrives is a small picture and nothing else.
public static class ImageFiles
{
    public static ImageInfo? Read(ReadOnlySpan<byte> data)
        => ReadPng(data) ?? ReadJpeg(data) ?? ReadWebP(data);

    private static ImageInfo? ReadPng(ReadOnlySpan<byte> data)
    {
        // The signature, then the IHDR chunk: width and height as big-endian 32-bit numbers.
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (data.Length < 24 || !data.StartsWith(signature) || !data[12..16].SequenceEqual("IHDR"u8))
        {
            return null;
        }

        return Image("image/png", "png", BinaryPrimitives.ReadUInt32BigEndian(data[16..]), BinaryPrimitives.ReadUInt32BigEndian(data[20..]));
    }

    private static ImageInfo? ReadJpeg(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return null;
        }

        // Walk the segments to the frame header (SOF), which holds the size.
        var i = 2;
        while (i + 9 < data.Length)
        {
            if (data[i] != 0xFF)
            {
                return null;
            }

            var marker = data[i + 1];
            if (marker == 0xFF)
            {
                i++; // padding
                continue;
            }

            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                return Image("image/jpeg", "jpg", BinaryPrimitives.ReadUInt16BigEndian(data[(i + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(data[(i + 5)..]));
            }

            if (marker is 0xD9 or 0xDA)
            {
                return null; // end of image, or image data, before any frame header
            }

            i += 2 + BinaryPrimitives.ReadUInt16BigEndian(data[(i + 2)..]);
        }

        return null;
    }

    private static ImageInfo? ReadWebP(ReadOnlySpan<byte> data)
    {
        if (data.Length < 30 || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("WEBP"u8))
        {
            return null;
        }

        var chunk = data[12..16];
        if (chunk.SequenceEqual("VP8 "u8) && data[23] == 0x9D && data[24] == 0x01 && data[25] == 0x2A)
        {
            // Lossy: 14-bit width and height after the frame's start code.
            return Image("image/webp", "webp", BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 0x3FFFu, BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 0x3FFFu);
        }

        if (chunk.SequenceEqual("VP8L"u8) && data[20] == 0x2F)
        {
            // Lossless: width - 1 and height - 1, 14 bits each.
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
            return Image("image/webp", "webp", (bits & 0x3FFF) + 1, ((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8X"u8))
        {
            // Extended (transparency, animation): canvas width - 1 and height - 1, 24 bits each.
            var width = data[24] | (data[25] << 8) | (data[26] << 16);
            var height = data[27] | (data[28] << 8) | (data[29] << 16);
            return Image("image/webp", "webp", (uint)width + 1, (uint)height + 1);
        }

        return null;
    }

    private static ImageInfo? Image(string contentType, string extension, uint width, uint height)
        => width is 0 or > int.MaxValue || height is 0 or > int.MaxValue ? null : new ImageInfo(contentType, extension, (int)width, (int)height);
}
