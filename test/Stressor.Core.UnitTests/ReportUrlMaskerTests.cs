namespace Stressor.Core.UnitTests;

public class ReportUrlMaskerTests
{
    [Fact]
    public void Should_ThrowArgumentNullException_When_UrlIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ReportUrlMasker.Mask(null!));
    }

    [Theory]
    [InlineData("host/path?api_key=secret", "host/path?api_key=***")]
    [InlineData("//user:pass@host/path?api_key=secret", "//***@host/path?api_key=***")]
    public void Should_MaskUserinfoAndQuery_When_UrlHasNoSchemeSeparator(string url, string expected)
    {
        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }

    [Theory]
    [InlineData("https://user:pass@host/path", "https://***@host/path")]
    [InlineData("https://user@host/path", "https://***@host/path")]
    public void Should_MaskUserinfoAsThreeStars_When_CredentialsPresent(string url, string expected)
    {
        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }

    [Fact]
    public void Should_MaskEachQueryValue_When_QueryParametersPresent()
    {
        const string url = "https://host/path?api_key=abc&page=2";
        const string expected = "https://host/path?api_key=***&page=***";

        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }

    [Fact]
    public void Should_PreserveFlagAndEmptyQueryValue_When_QueryHasBareNameOrEmptyValue()
    {
        const string url = "https://host/path?flag&a=&b=secret";
        const string expected = "https://host/path?flag&a=&b=***";

        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }

    [Fact]
    public void Should_ReturnSameUrl_When_NoUserinfoAndNoQuery()
    {
        const string url = "https://example.com/api/resource";

        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(url, masked);
    }

    [Fact]
    public void Should_PreserveSchemeHostPortPathAndFragment_When_MaskingSecrets()
    {
        const string url = "http://user:pass@api.example.com:8443/v1/items?token=xyz#section";
        const string expected = "http://***@api.example.com:8443/v1/items?token=***#section";

        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }

    [Fact]
    public void Should_MaskPlaceholdersInUserinfoAndQuery_When_UrlNotParseableBySystemUri()
    {
        const string url = "https://${USER}:${PASS}@${HOST}/x?key=${API_KEY}&flag";
        const string expected = "https://***@${HOST}/x?key=***&flag";

        var masked = ReportUrlMasker.Mask(url);

        Assert.Equal(expected, masked);
    }
}
