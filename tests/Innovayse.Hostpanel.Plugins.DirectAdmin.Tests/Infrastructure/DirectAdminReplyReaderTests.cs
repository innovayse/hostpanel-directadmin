using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Infrastructure;

/// <summary>Reading the JSON shapes DirectAdmin answers in.</summary>
public sealed class DirectAdminReplyReaderTests
{
    /// <summary>An object with no error member, strings and numbers alike, reads as text fields and is not a failure.</summary>
    [Fact]
    public void Read_ObjectWithoutError_ReadsFieldsAsText()
    {
        var reply = DirectAdminReplyReader.Read("CMD", 200, """{"suspended":"no","quota":500,"flag":true,"skip":null}""");

        Assert.False(reply.Failed);
        Assert.Equal("no", reply.Field("suspended"));
        Assert.Equal("500", reply.Field("quota"));
        Assert.Equal("true", reply.Field("flag"));
        Assert.Null(reply.Field("skip"));
    }

    /// <summary>An error member other than zero, as a string or a number, is a failure that keeps the panel's sentences for classifying.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("""{"error":"1","text":"Short","details":"Long"}""")]
    [InlineData("""{"error":1,"text":"Short","details":"Long"}""")]
    public void Read_ErrorMember_IsAFailure(string json)
    {
        var reply = DirectAdminReplyReader.Read("CMD", 200, json);

        Assert.True(reply.Failed);
        Assert.Contains("Short", reply.PanelText);
        Assert.Contains("Long", reply.PanelText);
    }

    /// <summary>An error of zero, as a string or a number, is no failure.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("""{"error":"0"}""")]
    [InlineData("""{"error":0}""")]
    public void Read_ErrorZero_IsNoFailure(string json)
    {
        Assert.False(DirectAdminReplyReader.Read("CMD", 200, json).Failed);
    }

    /// <summary>A list is read from a top level array and from the list member of an object.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("""["a","b"]""")]
    [InlineData("""{"list":["a","b"]}""")]
    public void Read_List_ReadsTheNames(string json)
    {
        Assert.Equal(new[] { "a", "b" }, DirectAdminReplyReader.Read("CMD", 200, json).List);
    }

    /// <summary>A body that is not JSON, or a JSON value that is neither object nor array, is an unknown outcome and never echoes the body.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("<html>secret-page</html>")]
    [InlineData("42")]
    public void Read_NotTheApi_Throws(string body)
    {
        var failure = Assert.Throws<DirectAdminApiException>(() => DirectAdminReplyReader.Read("CMD_API_X", 200, body));

        Assert.DoesNotContain("secret-page", failure.Message);
        Assert.Contains("CMD_API_X", failure.Message);
    }
}
