using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The rule for the primary domain of an account.</summary>
public sealed class DirectAdminDomainsTests
{
    /// <summary>Dot separated labels of letters, digits and inner hyphens are accepted.</summary>
    /// <param name="domain">The name.</param>
    [Theory]
    [InlineData("example.test")]
    [InlineData("Shop-1.Example.TEST")]
    [InlineData("a.b")]
    public void IsValid_WellFormed_ReturnsTrue(string domain)
    {
        Assert.True(DirectAdminDomains.IsValid(domain));
    }

    /// <summary>A name without a dot, with an empty, hyphen edged or oversized label, with forbidden characters or that is empty is refused.</summary>
    /// <param name="domain">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("example..test")]
    [InlineData(".example.test")]
    [InlineData("example.test.")]
    [InlineData("-example.test")]
    [InlineData("example-.test")]
    [InlineData("exa mple.test")]
    [InlineData("exam_ple.test")]
    [InlineData("example.test/path")]
    public void IsValid_Malformed_ReturnsFalse(string? domain)
    {
        Assert.False(DirectAdminDomains.IsValid(domain));
    }

    /// <summary>A label of 64 characters, and a name of 254 characters, are too long.</summary>
    [Fact]
    public void IsValid_TooLong_ReturnsFalse()
    {
        Assert.True(DirectAdminDomains.IsValid(new string('a', DirectAdminDomains.MaxLabelLength) + ".test"));
        Assert.False(DirectAdminDomains.IsValid(new string('a', DirectAdminDomains.MaxLabelLength + 1) + ".test"));
        Assert.False(DirectAdminDomains.IsValid(string.Join('.', Enumerable.Repeat(new string('a', 50), 5)) + ".test"));
    }
}
