namespace Gms.Services;

public class FileStorageService(IWebHostEnvironment env)
{
    private string PublicRoot => Path.Combine(env.WebRootPath, "uploads");

    public async Task<(string? WebPath, string? Error)> SavePublicImageAsync(long tenantId, string folder, IFormFile? file, long maxBytes)
    {
        if (file == null || file.Length == 0)
            return (null, "Please choose a file.");
        if (file.Length > maxBytes)
            return (null, $"File is too large. Maximum size is {maxBytes / 1024} KB.");

        var header = new byte[12];
        await using (var peek = file.OpenReadStream())
        {
            if (await peek.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false) < header.Length)
                return (null, "The file is not a valid image.");
        }

        var extension = DetectImage(header);
        if (extension == null)
            return (null, "Only PNG, JPEG or WEBP images are allowed.");

        var directory = Path.Combine(PublicRoot, tenantId.ToString(), folder.ToLowerInvariant());
        Directory.CreateDirectory(directory);

        var fileName = Guid.NewGuid().ToString("N") + extension;
        await using (var target = new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew))
            await file.CopyToAsync(target);

        return ($"/uploads/{tenantId}/{folder.ToLowerInvariant()}/{fileName}", null);
    }

    public void DeletePublic(string? webPath)
    {
        if (string.IsNullOrEmpty(webPath) || !webPath.StartsWith("/uploads/", StringComparison.Ordinal))
            return;

        var root = Path.GetFullPath(PublicRoot) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(env.WebRootPath, webPath.TrimStart('/')));
        if (fullPath.StartsWith(root, StringComparison.Ordinal) && File.Exists(fullPath))
            File.Delete(fullPath);
    }

    private static string? DetectImage(byte[] h)
    {
        if (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
        if (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.AsSpan(0, 4).SequenceEqual("RIFF"u8) && h.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }
}
