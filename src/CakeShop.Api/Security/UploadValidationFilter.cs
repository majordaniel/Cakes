using Microsoft.AspNetCore.Mvc.Filters;

namespace CakeShop.Api.Security;

public sealed class UploadValidationFilter : IAsyncActionFilter
{
    private const long MaxBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedTypes = ["image/jpeg", "image/png", "image/webp", "application/pdf"];

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var file in context.ActionArguments.Values.SelectMany(GetFiles))
        {
            if (file.Length == 0 || file.Length > MaxBytes || !AllowedTypes.Contains(file.ContentType.ToLowerInvariant()))
            {
                context.Result = new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new { code = "INVALID_UPLOAD", message = "The upload type or size is not allowed." });
                return;
            }
            if (!await HasExpectedSignatureAsync(file, context.HttpContext.RequestAborted))
            {
                context.Result = new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new { code = "INVALID_UPLOAD", message = "The upload content does not match its declared type." });
                return;
            }
        }
        await next();
    }

    private static IEnumerable<IFormFile> GetFiles(object? value) => value switch
    {
        IFormFile file => [file],
        IEnumerable<IFormFile> files => files,
        _ => []
    };

    private static async Task<bool> HasExpectedSignatureAsync(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var header = new byte[8]; var read = await stream.ReadAsync(header, ct);
        if (file.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)) return read >= 4 && header[..4].SequenceEqual(new byte[] { 0x25, 0x50, 0x44, 0x46 });
        if (file.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)) return read >= 8 && header.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        if (file.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)) return read >= 3 && header[..3].SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF });
        if (file.ContentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase)) return read >= 8 && header[..4].SequenceEqual("RIFF"u8.ToArray()) && header[4..8].SequenceEqual("WEBP"u8.ToArray());
        return false;
    }
}
