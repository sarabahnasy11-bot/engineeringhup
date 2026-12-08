using Microsoft.AspNetCore.StaticFiles;

namespace EngineeringHub.Services;

// Saves uploaded files OUTSIDE wwwroot (App_Data/uploads), so nobody can open them
// by guessing a URL. Files are only served through controllers that check permissions.
public class FileStorage
{
    private static readonly string[] Allowed =
        { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".zip", ".txt", ".png", ".jpg", ".jpeg" };
    private const long MaxBytes = 10 * 1024 * 1024;   // 10 MB

    private readonly string _root;

    public FileStorage(IWebHostEnvironment env)
    {
        _root = Path.Combine(env.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(_root);
    }

    // Returns the stored file name, or an error message.
    public async Task<(string? StoredName, string? Error)> SaveAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return (null, "Please choose a file.");
        if (file.Length > MaxBytes) return (null, "The file is larger than 10 MB.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Allowed.Contains(extension)) return (null, "This file type is not allowed. Allowed: " + string.Join(", ", Allowed));

        // random name: the user's file name is never used on disk
        var storedName = Guid.NewGuid().ToString("N") + extension;
        await using var stream = File.Create(Path.Combine(_root, storedName));
        await file.CopyToAsync(stream);
        return (storedName, null);
    }

    public (string Path, string ContentType)? Find(string? storedName)
    {
        if (string.IsNullOrEmpty(storedName) || storedName != Path.GetFileName(storedName)) return null;
        var fullPath = Path.Combine(_root, storedName);
        if (!File.Exists(fullPath)) return null;
        new FileExtensionContentTypeProvider().TryGetContentType(fullPath, out var contentType);
        return (fullPath, contentType ?? "application/octet-stream");
    }
}
