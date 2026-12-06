namespace CakeShop.Application.Abstractions;

public sealed record StoredImageVariants(string StorageKey, string ThumbUrl, string MediumUrl, string LargeUrl);
public sealed record StoredFile(string StorageKey, string Url, string FileName, string ContentType, long Length);

public interface IFileStorage
{
    Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content,
        string originalFileName, CancellationToken cancellationToken);

    Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId,
        Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken);

    Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken);

    Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content,
        string originalFileName, CancellationToken cancellationToken);
}
