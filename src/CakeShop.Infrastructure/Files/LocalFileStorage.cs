using CakeShop.Application.Abstractions;
using SkiaSharp;

namespace CakeShop.Infrastructure.Files;

public sealed class LocalFileStorage(string rootDirectory) : IFileStorage
{
    private static readonly (string Name, int MaxEdge)[] Variants = [("thumb", 320), ("medium", 800), ("large", 1600)];
    private const long MaxUploadBytes = 10 * 1024 * 1024;
    private const long MaxPixels = 40_000_000;

    public string RootDirectory { get; } = Path.GetFullPath(rootDirectory);

    public async Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content,
        string originalFileName, CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || ownerId == Guid.Empty || collection is not ("payment-proofs" or "delivery-proofs" or "expense-receipts"))
            throw new ArgumentException("Tenant, owner, and a supported document collection are required.");
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            throw new InvalidDataException("Document must be a PDF, JPEG, or PNG file.");
        await using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0 || buffer.Length > MaxUploadBytes)
            throw new InvalidDataException("Document must be between 1 byte and 10 MB.");
        var bytes = buffer.ToArray();
        var valid = extension == ".pdf" ? bytes.AsSpan().StartsWith("%PDF-"u8) :
            extension is ".jpg" or ".jpeg" ? bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff :
            bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        if (!valid) throw new InvalidDataException("File contents do not match the document type.");
        var collectionPath = collection == "payment-proofs" ? Path.Combine("payments", collection) : collection;
        var key = Path.Combine("tenants", tenantId.ToString("N"), collectionPath, ownerId.ToString("N"), Guid.NewGuid().ToString("N") + extension);
        var path = ResolveStoragePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            await output.WriteAsync(bytes, cancellationToken);
        var contentType = extension == ".pdf" ? "application/pdf" : extension == ".png" ? "image/png" : "image/jpeg";
        return new StoredFile(key, $"/uploads/{key.Replace('\\', '/')}", Path.GetFileName(path), contentType, bytes.Length);
    }

    public async Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId,
        Stream content, string originalFileName, CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || ownerId == Guid.Empty) throw new ArgumentException("Tenant and owner ids are required.");
        if (collection is not ("categories" or "products" or "delivery-proofs" or "customer-issue-reports" or "cms")) throw new ArgumentException("Invalid image collection.", nameof(collection));
        if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(Path.GetExtension(originalFileName), StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Only JPEG, PNG, and WebP images are supported.");
        if (content.CanSeek && content.Length > MaxUploadBytes) throw new InvalidDataException("Image files may not exceed 10 MB.");

        using var codec = SKCodec.Create(content) ?? throw new InvalidDataException("The uploaded file is not a supported image.");
        var size = codec.Info;
        if (size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > MaxPixels)
            throw new InvalidDataException("Image dimensions exceed the supported limit.");
        using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException("The uploaded image could not be decoded.");

        var storageKey = Path.Combine("tenants", tenantId.ToString("N"), "catalog", collection,
            ownerId.ToString("N"), Guid.NewGuid().ToString("N"));
        var imageRoot = ResolveStoragePath(storageKey);
        Directory.CreateDirectory(imageRoot);

        var urls = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var (name, maxEdge) in Variants)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var resized = ResizeWithin(bitmap, maxEdge);
                using var image = SKImage.FromBitmap(resized);
                using var encoded = image.Encode(SKEncodedImageFormat.Webp, 82)
                    ?? throw new InvalidDataException("WebP encoding is unavailable.");
                var path = Path.Combine(imageRoot, name + ".webp");
                await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await encoded.AsStream().CopyToAsync(output, cancellationToken);
                urls[name] = $"/uploads/{storageKey.Replace('\\', '/')}/{name}.webp";
            }
        }
        catch
        {
            if (Directory.Exists(imageRoot)) Directory.Delete(imageRoot, recursive: true);
            throw;
        }

        return new StoredImageVariants(storageKey, urls["thumb"], urls["medium"], urls["large"]);
    }

    public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedKey = NormalizeStorageKey(storageKey);
        if (!normalizedKey.StartsWith(Path.Combine("tenants", tenantId.ToString("N"), "catalog") + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The image storage key does not belong to the current tenant.");
        var path = ResolveStoragePath(normalizedKey);
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        return Task.CompletedTask;
    }

    public async Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId,
        Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken)
    {
        if (collection is not ("categories" or "products")) throw new ArgumentException("Invalid image collection.", nameof(collection));
        var normalizedKey = NormalizeStorageKey(storageKey);
        var sourcePrefix = Path.Combine("tenants", tenantId.ToString("N"), "catalog", collection, sourceOwnerId.ToString("N")) + Path.DirectorySeparatorChar;
        if (!normalizedKey.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The image storage key does not belong to this tenant and owner.");
        var sourceDirectory = ResolveStoragePath(normalizedKey);
        if (!Directory.Exists(sourceDirectory)) throw new FileNotFoundException("The source image variants were not found.", sourceDirectory);

        var destinationKey = Path.Combine("tenants", tenantId.ToString("N"), "catalog", collection,
            destinationOwnerId.ToString("N"), Guid.NewGuid().ToString("N"));
        var destinationDirectory = ResolveStoragePath(destinationKey);
        Directory.CreateDirectory(destinationDirectory);
        try
        {
            foreach (var (name, _) in Variants)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sourcePath = Path.Combine(sourceDirectory, name + ".webp");
                var destinationPath = Path.Combine(destinationDirectory, name + ".webp");
                await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                await using var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await input.CopyToAsync(output, cancellationToken);
            }
        }
        catch
        {
            if (Directory.Exists(destinationDirectory)) Directory.Delete(destinationDirectory, recursive: true);
            throw;
        }
        var baseUrl = $"/uploads/{destinationKey.Replace('\\', '/')}/";
        return new StoredImageVariants(destinationKey, baseUrl + "thumb.webp", baseUrl + "medium.webp", baseUrl + "large.webp");
    }

    private string ResolveStoragePath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(RootDirectory, relativePath));
        if (!fullPath.StartsWith(RootDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The image path is outside the configured storage directory.");
        return fullPath;
    }

    private static string NormalizeStorageKey(string storageKey)
    {
        var normalized = storageKey.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalized) || normalized.Split(Path.DirectorySeparatorChar).Any(segment => segment is ".." or "."))
            throw new InvalidOperationException("Invalid image storage key.");
        return normalized;
    }

    private static SKBitmap ResizeWithin(SKBitmap source, int maxEdge)
    {
        var longest = Math.Max(source.Width, source.Height);
        if (longest <= maxEdge) return source.Copy();
        var scale = maxEdge / (double)longest;
        var info = new SKImageInfo(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
        return source.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None))
            ?? throw new InvalidDataException("Image resizing failed.");
    }
}
