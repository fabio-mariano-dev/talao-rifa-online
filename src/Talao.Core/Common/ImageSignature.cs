namespace Talao.Core.Common;

/// <summary>Checks the first bytes of a file, so the declared content type can't be spoofed.</summary>
public static class ImageSignature
{
    public static bool Matches(ReadOnlySpan<byte> content, string contentType) => contentType switch
    {
        "image/jpeg" => content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
        "image/png" => content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        "image/webp" => content.Length > 12
            && content[..4].SequenceEqual("RIFF"u8)
            && content[8..12].SequenceEqual("WEBP"u8),
        _ => false,
    };
}
