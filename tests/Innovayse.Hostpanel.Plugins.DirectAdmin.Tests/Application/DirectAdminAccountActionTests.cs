using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Suspend, unsuspend, terminate, change package and change password: the states they leave and the commands they spare the panel.</summary>
public sealed class DirectAdminAccountActionTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>Builds a suspend of one account.</summary>
    /// <param name="username">The account's user name.</param>
    /// <returns>The context.</returns>
    private static PanelSuspendContext Suspend(string username)
    {
        return new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service(username), "overdue");
    }

    /// <summary>Builds a terminate of one account.</summary>
    /// <param name="username">The account's user name, or <see langword="null"/> when the host has no reference.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(string? username)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(username), "cancelled");
    }

    /// <summary>An active account is suspended with the select command naming it.</summary>
    [Fact]
    public async Task SuspendAccountAsync_ActiveAccount_SuspendsIt()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.SuspendAccountAsync(Suspend("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var request = Harness.Panel.Requests.Single(item => item.Command == "CMD_API_SELECT_USERS");
        Assert.Equal("acme01", request.Form["select0"]);
        Assert.Equal("Suspend", request.Form["suspend"]);
    }

    /// <summary>An account that is already suspended is left alone, because the panel's command would unsuspend it.</summary>
    [Fact]
    public async Task SuspendAccountAsync_AlreadySuspended_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01", suspended: true);

        var result = await Harness.Provider.SuspendAccountAsync(Suspend("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_SELECT_USERS"));
        Assert.True(Harness.Panel.Find("acme01")!.Suspended);
    }

    /// <summary>A suspended account is unsuspended.</summary>
    [Fact]
    public async Task UnsuspendAccountAsync_SuspendedAccount_UnsuspendsIt()
    {
        Harness.Panel.AddAccount("acme01", suspended: true);

        var result = await Harness.Provider.UnsuspendAccountAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("Unsuspend", Harness.Panel.Requests.Single(item => item.Command == "CMD_API_SELECT_USERS").Form["suspend"]);
    }

    /// <summary>An account that is already active is left alone.</summary>
    [Fact]
    public async Task UnsuspendAccountAsync_ActiveAccount_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.UnsuspendAccountAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>A suspend for an account the panel does not hold is a missing account, and so is one with no reference.</summary>
    [Fact]
    public async Task SuspendAccountAsync_UnknownAccountOrNoReference_IsNotFound()
    {
        var unknown = await Harness.Provider.SuspendAccountAsync(Suspend("ghost99"), CancellationToken.None);
        var withoutReference = await Harness.Provider.SuspendAccountAsync(
            new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service(null), "overdue"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, withoutReference.Outcome);
    }

    /// <summary>When the panel rejects the credentials the account cannot even be looked up, and the answer is a refusal.</summary>
    [Fact]
    public async Task SuspendAccountAsync_WrongCredentials_IsRefusedAsAccessDenied()
    {
        Harness.Panel.AddAccount("acme01");
        var context = new PanelSuspendContext(ProviderHarness.Server(secret: "wrong-key"), ProviderHarness.Service("acme01"), "overdue");

        var result = await Harness.Provider.SuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>A terminate removes the account with the confirmed delete.</summary>
    [Fact]
    public async Task TerminateAccountAsync_ExistingAccount_DeletesIt()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.TerminateAccountAsync(Terminate("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var request = Harness.Panel.Requests.Single(item => item.Command == "CMD_API_SELECT_USERS");
        Assert.Equal("Confirm", request.Form["confirmed"]);
        Assert.Equal("yes", request.Form["delete"]);
        Assert.Null(Harness.Panel.Find("acme01"));
    }

    /// <summary>An account that is gone, or that the host never had a reference for, is already terminated.</summary>
    [Fact]
    public async Task TerminateAccountAsync_NoAccount_IsAlreadyApplied()
    {
        var unknown = await Harness.Provider.TerminateAccountAsync(Terminate("ghost99"), CancellationToken.None);
        var withoutReference = await Harness.Provider.TerminateAccountAsync(Terminate(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, unknown.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, withoutReference.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>A refused delete of an account that is still there is a refusal, not a success.</summary>
    [Fact]
    public async Task TerminateAccountAsync_RefusedAndStillThere_IsRefused()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.RefuseDelete = true;

        var result = await Harness.Provider.TerminateAccountAsync(Terminate("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.NotNull(Harness.Panel.Find("acme01"));
    }

    /// <summary>A package the panel does not offer is refused and nothing is changed.</summary>
    [Fact]
    public async Task ChangePackageAsync_UnknownPackage_IsRefused()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.ChangePackageAsync(
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), new PanelPackage("gold")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_MODIFY_USER"));
    }

    /// <summary>An account already on the package is left alone.</summary>
    [Fact]
    public async Task ChangePackageAsync_AlreadyOnThePackage_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01", package: "business");

        var result = await Harness.Provider.ChangePackageAsync(
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), new PanelPackage("business")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_MODIFY_USER"));
    }

    /// <summary>A password the panel's policy rejects is refused with the password reason.</summary>
    [Fact]
    public async Task ChangePasswordAsync_WeakPassword_IsRefusedAsPasswordRejected()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.ChangePasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "weak"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
    }

    /// <summary>The password of an account the panel does not hold is a missing account.</summary>
    [Fact]
    public async Task ChangePasswordAsync_UnknownAccount_IsNotFound()
    {
        var result = await Harness.Provider.ChangePasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service("ghost99"), "Fresh-pass-6071"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A repeat of a package change answers AlreadyApplied even when the package has since left the panel's list.</summary>
    [Fact]
    public async Task ChangePackageAsync_PackageLeftTheList_AlreadyOnItIsStillAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01", package: "legacy");

        var result = await Harness.Provider.ChangePackageAsync(
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), new PanelPackage("legacy")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>A suspend the panel applied but answered with an error is found out by reading the state again.</summary>
    [Fact]
    public async Task SuspendAccountAsync_AppliedButAnsweredAnError_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.SelectAppliesButFails = true;

        var result = await Harness.Provider.SuspendAccountAsync(Suspend("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.True(Harness.Panel.Find("acme01")!.Suspended);
    }

    /// <summary>An unsuspend the panel applied but answered with an error is found out by reading the state again.</summary>
    [Fact]
    public async Task UnsuspendAccountAsync_AppliedButAnsweredAnError_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01", suspended: true);
        Harness.Panel.SelectAppliesButFails = true;

        var result = await Harness.Provider.UnsuspendAccountAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.False(Harness.Panel.Find("acme01")!.Suspended);
    }

    /// <summary>A terminate the panel applied but answered with an error finds the account gone and answers AlreadyApplied.</summary>
    [Fact]
    public async Task TerminateAccountAsync_AppliedButAnsweredAnError_IsAlreadyApplied()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.SelectAppliesButFails = true;

        var result = await Harness.Provider.TerminateAccountAsync(Terminate("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Null(Harness.Panel.Find("acme01"));
    }
}
