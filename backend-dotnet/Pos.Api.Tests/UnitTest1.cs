namespace Pos.Api.Tests;

public class MoneyRulesTests
{
    [Fact]
    public void Round_UsesTwoDecimalPlacesAndRoundsMidpointsAwayFromZero()
    {
        Assert.Equal(12.35m, Pos.Api.Models.MoneyRules.Round(12.345m));
        Assert.Equal(-12.35m, Pos.Api.Models.MoneyRules.Round(-12.345m));
    }
}
