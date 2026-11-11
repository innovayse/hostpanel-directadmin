using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The rule for a DirectAdmin user name.</summary>
public sealed class DirectAdminUsernamesTests
{
    /// <summary>Lower case letters and digits, starting with a letter, up to the longest length, are accepted.</summary>
    /// <param name="username">The name.</param>
    [Theory]
    [InlineData("a")]
    [InlineData("acme01")]
    [InlineData("abcdefghijklmnop")]
    public void IsValid_PatternFollowed_ReturnsTrue(string username)
    {
        Assert.True(DirectAdminUsernames.IsValid(username));
    }

    /// <summary>An empty name, a name that starts with a digit, upper case, punctuation or a name that is too long is refused.</summary>
    /// <param name="username">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1acme")]
    [InlineData("Acme")]
    [InlineData("ac-me")]
    [InlineData("ac me")]
    [InlineData("abcdefghijklmnopq")]
    public void IsValid_PatternBroken_ReturnsFalse(string? username)
    {
        Assert.False(DirectAdminUsernames.IsValid(username));
    }
}
