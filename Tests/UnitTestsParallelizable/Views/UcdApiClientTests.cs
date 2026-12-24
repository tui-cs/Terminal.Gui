namespace TerminalGuiTests.Views;

public class UcdApiClientTests
{
    // Codex - GPT-6.1
    [Theory]
    [InlineData (0x327, "327")]
    [InlineData (0x1F600, "1F600")]
    public void GetCodepointUrl_UsesHexadecimalCodepoint (int codepoint, string hex)
    {
        Assert.Equal ($"https://unicode-api.aaronluna.dev/v1/codepoints/{hex}?show_props=all", UcdApiClient.GetCodepointUrl (codepoint));
    }

    // The API returns 400 Bad Request for a single hexadecimal digit, so U+0000 - U+000F need a leading zero.
    // Claude Code - Claude Opus 5.6
    [Theory]
    [InlineData (0x0, "00")]
    [InlineData (0xA, "0A")]
    [InlineData (0xF, "0F")]
    [InlineData (0x10, "10")]
    [InlineData (0x41, "41")]
    [InlineData (0x10FFFF, "10FFFF")]
    public void GetCodepointUrl_Pads_Codepoint_To_Two_Digits (int codepoint, string hex)
    {
        Assert.Equal ($"https://unicode-api.aaronluna.dev/v1/codepoints/{hex}?show_props=all", UcdApiClient.GetCodepointUrl (codepoint));
    }
}
