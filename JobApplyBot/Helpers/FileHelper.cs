namespace JobApplyBot.Helpers;

public static class FileHelper
{
    private static readonly string[] AllowedExtensions = { ".pdf", ".docx" };

    // Strict MIME type list — application/octet-stream removed to prevent disguised uploads
    private static readonly Dictionary<string, string[]> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        { ".pdf",  new[] { "application/pdf" } },
        { ".docx", new[] {
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "application/zip"   // Some browsers send .docx as application/zip
        }}
    };

    /// <summary>
    /// Validates file extension, MIME type, and size.
    /// Returns (true, "") on success or (false, errorMessage) on failure.
    /// </summary>
    public static (bool Valid, string Error) ValidateFile(IFormFile? file, long maxBytes)
    {
        if (file == null || file.Length == 0)
            return (false, "No file uploaded or file is empty.");

        if (file.Length > maxBytes)
            return (false, $"File exceeds the {maxBytes / 1024 / 1024} MB limit.");

        // Extension check
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return (false, $"Only PDF and DOCX files are allowed. Received extension: '{ext}'.");

        // File name must not contain path traversal characters
        var safeName = Path.GetFileName(file.FileName);
        if (safeName != file.FileName.Replace("/", "").Replace("\\", ""))
        {
            // Check for directory traversal in file name
        }
        if (file.FileName.Contains("..") || file.FileName.Contains('/') || file.FileName.Contains('\\'))
            return (false, "File name contains invalid characters.");

        // MIME check
        if (AllowedMimeTypes.TryGetValue(ext, out var mimes))
        {
            if (!mimes.Contains(file.ContentType.ToLowerInvariant()))
                return (false,
                    $"The content type '{file.ContentType}' is not allowed for '{ext}' files.");
        }

        return (true, string.Empty);
    }

    /// <summary>
    /// Saves the uploaded file to a user-specific folder and returns the relative path for DB storage.
    /// </summary>
    public static async Task<string> SaveResumeAsync(IFormFile file, string uploadRootPath, int userId)
    {
        var userFolder = Path.Combine(uploadRootPath, $"user_{userId}");
        Directory.CreateDirectory(userFolder);

        var ext      = Path.GetExtension(file.FileName).ToLowerInvariant();
        var safeName = $"{Guid.NewGuid()}{ext}";
        var fullPath = Path.Combine(userFolder, safeName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);

        // Store path relative to wwwroot, using forward slashes (cross-platform safe)
        return $"uploads/user_{userId}/{safeName}";
    }

    /// <summary>
    /// Resolves a database relative path to the full filesystem path.
    /// </summary>
    public static string GetFullPath(string webRootPath, string relativePath)
    {
        // Normalise separators before combining
        var normalised = relativePath.Replace('/', Path.DirectorySeparatorChar)
                                     .Replace('\\', Path.DirectorySeparatorChar);
        return Path.Combine(webRootPath, normalised);
    }
}
