namespace Exercise.Service;



public record ValidationFailure(string Code, string Message);

public static class ImageUploadValidator
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private static readonly Dictionary<string, (string[] MimeTypes, byte[][] Signatures)> AllowedFormats =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = (
                new[] { "image/jpeg" },
                new[] { new byte[] { 0xFF, 0xD8, 0xFF } }
            ),
            [".jpeg"] = (
                new[] { "image/jpeg" },
                new[] { new byte[] { 0xFF, 0xD8, 0xFF } }
            ),
            [".png"] = (
                new[] { "image/png" },
                new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } }
            ),
            [".webp"] = (
                new[] { "image/webp" },
                // RIFF....WEBP (checking RIFF header + WEBP at offset 8)
                new[] { new byte[] { 0x52, 0x49, 0x46, 0x46 } }
            )
        };

    public static async Task<ValidationFailure?> ValidateAsync(IFormFile? file, Stream stream)
    {
        // 1. Size check
        if (file is null || file.Length == 0)
            return new ValidationFailure("FILE_EMPTY", "Uploaded file is empty.");

        if (file.Length > MaxFileSizeBytes)
            return new ValidationFailure("FILE_TOO_LARGE", "File exceeds the 5 MB limit.");

        // 2. Extension allow-list check
        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedFormats.TryGetValue(extension, out var rule))
            return new ValidationFailure("FILE_EXTENSION_NOT_ALLOWED", $"Extension '{extension}' is not allowed.");

        // 3. Declared Content-Type check
        if (!rule.MimeTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            return new ValidationFailure("FILE_CONTENT_TYPE_MISMATCH", $"Content-Type '{file.ContentType}' does not match '{extension}'.");

        // 4. Magic bytes / signature check
        var headerBytes = new byte[12];
        var bytesRead = await stream.ReadAsync(headerBytes.AsMemory(0, headerBytes.Length));

        // EXERCISE 5 NOTE:
        // If you omit `stream.Position = 0;`, CopyToAsync later will start reading at byte 12,
        // stripping the JPEG/PNG file header and producing a corrupted image that won't open!
        stream.Position = 0;

        bool signatureMatches = rule.Signatures.Any(sig =>
            bytesRead >= sig.Length && headerBytes.Take(sig.Length).SequenceEqual(sig));

        if (extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            signatureMatches = signatureMatches && bytesRead >= 12 &&
                headerBytes[8] == 0x57 && headerBytes[9] == 0x45 &&
                headerBytes[10] == 0x42 && headerBytes[11] == 0x50;
        }

        if (!signatureMatches)
            return new ValidationFailure("FILE_SIGNATURE_INVALID", "File contents do not match the declared image format.");

        return null;
    }
}