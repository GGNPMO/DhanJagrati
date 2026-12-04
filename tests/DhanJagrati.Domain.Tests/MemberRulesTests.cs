using DhanJagrati.Domain.Members;

namespace DhanJagrati.Domain.Tests;

public class MemberRulesTests
{
    [Theory]
    [InlineData("2008-12-04", "2026-12-04", 18)]
    [InlineData("2008-12-05", "2026-12-04", 17)]
    [InlineData("2008-02-29", "2026-02-27", 17)]  // leap-day birthday falls on 28 Feb in other years
    [InlineData("2008-02-29", "2026-02-28", 18)]
    [InlineData("1990-03-01", "2024-02-29", 33)]  // leap year on the "on" date
    public void AgeOn_counts_completed_years(string dob, string on, int expected) =>
        Assert.Equal(expected, MemberRules.AgeOn(DateOnly.Parse(dob), DateOnly.Parse(on)));
}
