namespace Pos.Api.Models;

public static class MoneyRules
{
    public const string Currency = "AED";
    public const decimal VatRate = 0.05m;

    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
