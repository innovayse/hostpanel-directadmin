using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The rule for a page of the panel a sign in link may open on.</summary>
public sealed class DirectAdminPathsTests
{
    /// <summary>A plain path of letters, digits, dots, hyphens, underscores and tildes between slashes is accepted.</summary>
    /// <param name="path">The path.</param>
    [Theory]
    [InlineData("/filemanager")]
    [InlineData("/user/email/accounts")]
    [InlineData("/evo/user_1/a-b.c~d")]
    public void IsAccepted_PlainPath_ReturnsTrue(string path)
    {
        Assert.True(DirectAdminPaths.IsAccepted(path));
    }

    /// <summary>A path that is empty, relative, doubled, dotted, with a query or a fragment, or too long is refused.</summary>
    /// <param name="path">The path.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("user")]
    [InlineData("//host")]
    [InlineData("/a//b")]
    [InlineData("/a/")]
    [InlineData("/a/./b")]
    [InlineData("/a/../b")]
    [InlineData("/a?b=1")]
    [InlineData("/a#b")]
    [InlineData("/a b")]
    [InlineData("/a\\b")]
    [InlineData("/a%2fb")]
    public void IsAccepted_UnsafePath_ReturnsFalse(string? path)
    {
        Assert.False(DirectAdminPaths.IsAccepted(path));
    }

    /// <summary>A path over the length limit is refused.</summary>
    [Fact]
    public void IsAccepted_TooLong_ReturnsFalse()
    {
        Assert.False(DirectAdminPaths.IsAccepted("/" + new string('a', DirectAdminPaths.MaxLength)));
    }
}
