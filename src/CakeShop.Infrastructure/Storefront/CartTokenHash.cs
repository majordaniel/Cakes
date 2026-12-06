using System.Security.Cryptography;
using System.Text;

namespace CakeShop.Infrastructure.Storefront;

internal static class CartTokenHash
{
    public static string Compute(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
