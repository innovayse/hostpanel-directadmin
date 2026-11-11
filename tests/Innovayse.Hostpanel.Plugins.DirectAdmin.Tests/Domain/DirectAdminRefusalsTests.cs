using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Domain;

/// <summary>The classification of DirectAdmin's refusal sentences.</summary>
public sealed class DirectAdminRefusalsTests
{
    /// <summary>Each family of sentences maps to its reason, whatever the case.</summary>
    /// <param name="text">The panel's sentence.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData("You do not have permission to do that", PanelRefusalReason.AccessDenied)]
    [InlineData("The reseller limit was reached", PanelRefusalReason.LimitReached)]
    [InlineData("The PASSWORD is too weak", PanelRefusalReason.PasswordRejected)]
    [InlineData("Package does not exist", PanelRefusalReason.PackageUnknown)]
    [InlineData("Username is invalid", PanelRefusalReason.UsernameInvalid)]
    [InlineData("Domain already exists", PanelRefusalReason.DomainInvalid)]
    [InlineData("Something odd happened", PanelRefusalReason.Other)]
    public void Classify_Sentence_ReturnsReason(string text, PanelRefusalReason expected)
    {
        Assert.Equal(expected, DirectAdminRefusals.Classify(text, null, []));
    }

    /// <summary>When a sentence fits two reasons the earlier rule wins, so a denied access is never read as a bad password.</summary>
    [Fact]
    public void Classify_TwoReasonsFit_TheEarlierRuleWins()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, DirectAdminRefusals.Classify("Password change is not allowed", null, []));
    }

    /// <summary>The short sentence decides, and the long one is read only when the short one matches nothing.</summary>
    [Fact]
    public void Classify_ShortSentenceMatches_TheLongOneIsNotRead()
    {
        Assert.Equal(PanelRefusalReason.PasswordRejected, DirectAdminRefusals.Classify("The password is bad", "The limit was reached", []));
        Assert.Equal(PanelRefusalReason.LimitReached, DirectAdminRefusals.Classify("Unable to create user", "The limit was reached", []));
    }

    /// <summary>A word inside a value the caller sent is not read as a marker: a domain called limit-hosting.test is not a limit.</summary>
    [Fact]
    public void Classify_MarkerInsideACallerValue_IsIgnored()
    {
        var reason = DirectAdminRefusals.Classify("Unable to create user", "Domain limit-hosting.test is not valid", ["limit-hosting.test"]);

        Assert.Equal(PanelRefusalReason.DomainInvalid, reason);
    }

    /// <summary>Caller values shorter than the minimum are skipped, and a missing sentence is <see cref="PanelRefusalReason.Other"/>.</summary>
    /// <param name="text">The sentence.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Classify_NoSentence_ReturnsOther(string? text)
    {
        Assert.Equal(PanelRefusalReason.Other, DirectAdminRefusals.Classify(text, text, [string.Empty]));
    }

    /// <summary>A one character user name does not cut a marker word apart: password stays password.</summary>
    [Fact]
    public void Classify_OneCharacterCallerValue_LeavesMarkerWordsWhole()
    {
        var reason = DirectAdminRefusals.Classify("Unable to change password", "The password is too weak", ["a", "p"]);

        Assert.Equal(PanelRefusalReason.PasswordRejected, reason);
    }

    /// <summary>A caller value of three characters is left in the sentence and one of four is removed: the boundary is <see cref="DirectAdminRefusals.MinMaskedLength"/>.</summary>
    [Fact]
    public void Classify_CallerValueAtTheMinimumLength_IsMaskedOnlyFromThere()
    {
        Assert.Equal(4, DirectAdminRefusals.MinMaskedLength);

        var threeCharacters = DirectAdminRefusals.Classify("Unable to change password", null, ["ass"]);
        var fourCharacters = DirectAdminRefusals.Classify("Unable to change password", null, ["pass"]);

        Assert.Equal(PanelRefusalReason.PasswordRejected, threeCharacters);
        Assert.Equal(PanelRefusalReason.Other, fourCharacters);
    }
}
