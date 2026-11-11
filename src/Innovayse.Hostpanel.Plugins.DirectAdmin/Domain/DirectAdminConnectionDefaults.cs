namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The numbers a DirectAdmin server address is built from when the host saved nothing more specific.</summary>
public static class DirectAdminConnectionDefaults
{
    /// <summary>The port DirectAdmin answers on unless the administrator moved it; the host never guesses a port for a plugin.</summary>
    public const int Port = 2222;

    /// <summary>The lowest TCP port a server address may carry.</summary>
    public const int MinPort = 1;

    /// <summary>The highest TCP port a server address may carry.</summary>
    public const int MaxPort = 65535;
}
