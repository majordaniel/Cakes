using CakeShop.Application.Storefront;

namespace CakeShop.UnitTests.Storefront;

public sealed class PaymentValidatorTests
{
    [Fact]
    public void CustomerPayValidatorRejectsMissingMethodWithoutThrowing()
    {
        var result = new CustomerPayRequestValidator().Validate(new CustomerPayRequest(null!));

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("Gateway", "paystack", true)]
    [InlineData("BankTransfer", null, true)]
    [InlineData("Wallet", null, true)]
    [InlineData("Gateway", "unknown", false)]
    [InlineData("Cash", null, false)]
    public void CustomerPayValidatorAllowsOnlySupportedMethodsAndProviders(string method, string? provider, bool valid)
    {
        var result = new CustomerPayRequestValidator().Validate(new CustomerPayRequest(method, provider));

        Assert.Equal(valid, result.IsValid);
    }
}
