using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The conversion of DirectAdmin's megabyte figures to bytes.</summary>
public sealed class DirectAdminMegabytesTests
{
    /// <summary>A whole and a decimal figure convert with 1024 * 1024 bytes to the megabyte, truncated to whole bytes.</summary>
    /// <param name="text">The figure.</param>
    /// <param name="expected">The bytes.</param>
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("1", 1_048_576L)]
    [InlineData("12.50", 13_107_200L)]
    [InlineData("500", 524_288_000L)]
    public void ToBytes_Figure_ConvertsToBytes(string text, long expected)
    {
        Assert.Equal(expected, DirectAdminMegabytes.ToBytes(text));
    }

    /// <summary>Unlimited, empty, missing, negative, unreadable and absurdly large figures are no figure.</summary>
    /// <param name="text">The figure.</param>
    [Theory]
    [InlineData("unlimited")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("many")]
    [InlineData("99999999999999999999")]
    public void ToBytes_NoFigure_ReturnsNull(string? text)
    {
        Assert.Null(DirectAdminMegabytes.ToBytes(text));
    }
}
