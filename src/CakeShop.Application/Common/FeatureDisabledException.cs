namespace CakeShop.Application.Common;

public sealed class FeatureDisabledException(string code, string message) : InvalidOperationException(message)
{
    public string Code { get; } = code;
}
