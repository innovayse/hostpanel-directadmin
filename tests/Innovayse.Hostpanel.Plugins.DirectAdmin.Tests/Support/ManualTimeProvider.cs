namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>A clock that stands still at a moment the test chooses.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>The moment the clock shows.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>Initializes the clock.</summary>
    /// <param name="now">The moment the clock shows.</param>
    public ManualTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
