namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Dtos;

/// <summary>
/// One JSON answer of DirectAdmin, flattened: its scalar members as text and its list of names. DirectAdmin writes
/// numbers as strings in some versions and as numbers in others, so every scalar is read as text.
/// </summary>
/// <param name="Failed"><see langword="true"/> when the answer carries an <c>error</c> member other than zero.</param>
/// <param name="Text">The <c>text</c> member, the panel's short sentence, or <see langword="null"/>.</param>
/// <param name="Details">The <c>details</c> member, the panel's long sentence, or <see langword="null"/>.</param>
/// <param name="Fields">Every scalar member of the answer, by name.</param>
/// <param name="List">The names in the answer: the array itself, or its <c>list</c> member; empty when there is none.</param>
internal sealed record DirectAdminReplyWire(
    bool Failed,
    string? Text,
    string? Details,
    IReadOnlyDictionary<string, string> Fields,
    IReadOnlyList<string> List)
{
    /// <summary>Gets the sentence the panel gave for a refusal, the short and the long one together, for classifying only.</summary>
    public string PanelText => $"{Text} {Details}";

    /// <summary>Reads one scalar member.</summary>
    /// <param name="name">The member name.</param>
    /// <returns>The value as text, or <see langword="null"/> when the answer has no such member.</returns>
    public string? Field(string name)
    {
        return Fields.TryGetValue(name, out var value) ? value : null;
    }
}
