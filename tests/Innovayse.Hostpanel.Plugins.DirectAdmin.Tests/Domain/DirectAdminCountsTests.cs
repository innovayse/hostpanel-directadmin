using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The conversion of DirectAdmin counts of mailboxes, databases and domains.</summary>
public sealed class DirectAdminCountsTests
{
    /// <summary>A whole number, with or without surrounding white space, is a count.</summary>
    /// <param name="text">The count.</param>
    /// <param name="expected">The number.</param>
    [Theory]
    [InlineData("0", 0)]
    [InlineData("25", 25)]
    [InlineData(" 7 ", 7)]
    [InlineData("2147483647", int.MaxValue)]
    public void ToCount_Number_ConvertsToTheNumber(string text, int expected)
    {
        Assert.Equal(expected, DirectAdminCounts.ToCount(text));
    }

    /// <summary>Unlimited, empty, missing, signed, fractional, unreadable and too large counts are no count.</summary>
    /// <param name="text">The count.</param>
    [Theory]
    [InlineData("unlimited")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("+5")]
    [InlineData("2.5")]
    [InlineData("many")]
    [InlineData("2147483648")]
    public void ToCount_NoCount_ReturnsNull(string? text)
    {
        Assert.Null(DirectAdminCounts.ToCount(text));
    }
}
