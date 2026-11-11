using System.Text.Json;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;

/// <summary>Reads the JSON a DirectAdmin command answers, in the one place the shape of those answers is known.</summary>
internal static class DirectAdminReplyReader
{
    /// <summary>Reads one answer.</summary>
    /// <param name="command">The command that was called, for the failure message.</param>
    /// <param name="httpStatus">The HTTP status of the answer, for the failure message.</param>
    /// <param name="body">The answer body.</param>
    /// <returns>The flattened answer.</returns>
    /// <exception cref="DirectAdminApiException">The body is not JSON, or its top level is neither an object nor an array.</exception>
    public static DirectAdminReplyWire Read(string command, int httpStatus, string body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new DirectAdminApiException(command, httpStatus, "the answer is not JSON");
        }

        using (document)
        {
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Object => ReadObject(document.RootElement),
                JsonValueKind.Array => new DirectAdminReplyWire(false, null, null, new Dictionary<string, string>(), ReadNames(document.RootElement)),
                _ => throw new DirectAdminApiException(command, httpStatus, "the answer is neither an object nor a list"),
            };
        }
    }

    /// <summary>Flattens a JSON object.</summary>
    /// <param name="root">The object.</param>
    /// <returns>The answer.</returns>
    private static DirectAdminReplyWire ReadObject(JsonElement root)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<string> names = [];
        foreach (var member in root.EnumerateObject())
        {
            if (member.Name == DirectAdminFields.List && member.Value.ValueKind == JsonValueKind.Array)
            {
                names = ReadNames(member.Value);
                continue;
            }

            var scalar = ScalarText(member.Value);
            if (scalar is not null)
            {
                fields[member.Name] = scalar;
            }
        }

        fields.TryGetValue(DirectAdminFields.Error, out var error);
        var failed = !string.IsNullOrEmpty(error) && error != DirectAdminFields.NoError;
        fields.TryGetValue(DirectAdminFields.Text, out var text);
        fields.TryGetValue(DirectAdminFields.Details, out var details);
        return new DirectAdminReplyWire(failed, text, details, fields, names);
    }

    /// <summary>Reads the scalar entries of an array as names.</summary>
    /// <param name="array">The array.</param>
    /// <returns>The entries as text, in order; entries that are not scalars are left out.</returns>
    private static List<string> ReadNames(JsonElement array)
    {
        var names = new List<string>();
        foreach (var item in array.EnumerateArray())
        {
            var scalar = ScalarText(item);
            if (scalar is not null)
            {
                names.Add(scalar);
            }
        }

        return names;
    }

    /// <summary>Reads a JSON scalar as text.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text of a string, number or boolean, or <see langword="null"/> for anything else.</returns>
    private static string? ScalarText(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => bool.TrueString.ToLowerInvariant(),
            JsonValueKind.False => bool.FalseString.ToLowerInvariant(),
            _ => null,
        };
    }
}
