using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Settings;

public class SiteAddressTests
{
    [Theory]
    [InlineData("https://app.mysite.com/", "https://app.mysite.com")]
    [InlineData("https://app.mysite.com", "https://app.mysite.com")]
    [InlineData("  https://app.mysite.com/ ", "https://app.mysite.com")]
    [InlineData("HTTPS://App.MySite.com", "https://app.mysite.com")]
    [InlineData("http://intranet/", "http://intranet")]
    [InlineData("https://app.mysite.com:8443/", "https://app.mysite.com:8443")]
    [InlineData("https://app.mysite.com:443", "https://app.mysite.com")]
    [InlineData("http://app.mysite.com:80/", "http://app.mysite.com")]
    [InlineData("http://app.mysite.com:443/", "http://app.mysite.com:443")]
    [InlineData("http://localhost:5000", "http://localhost:5000")]
    [InlineData("http://192.168.1.20:8080/", "http://192.168.1.20:8080")]
    [InlineData("https://[2001:db8::1]:8443/", "https://[2001:db8::1]:8443")]
    [InlineData("https://b\u00fccher.example/", "https://xn--bcher-kva.example")]
    public void Parse_accepts_the_address_of_a_site_and_normalises_it(string text, string origin)
    {
        //Act
        var address = SiteAddress.Parse(text, out var problem);

        //Assert
        problem.Should().BeNull();
        address.Origin.Should().Be(origin);
        address.ToString().Should().Be(origin + "/");
    }

    [Theory]
    [InlineData("https://mysite.com/portal/", "/portal/")]
    [InlineData("https://mysite.com/portal", "/portal")]
    [InlineData("https://mysite.com//", "//")]
    [InlineData("https://mysite.com/portal/..", "/portal/..")]
    [InlineData("https://mysite.com\\portal", "\\portal")]
    [InlineData("https://mysite.com?page=1", "?page=1")]
    [InlineData("https://mysite.com/?", "/?")]
    [InlineData("https://mysite.com/#top", "/#top")]
    public void Parse_refuses_a_path_a_query_and_a_fragment_and_says_what_to_write(string text, string tail)
    {
        //Act
        var address = SiteAddress.Parse(text, out var problem);

        //Assert
        address.Should().BeNull();
        problem.Should().StartWith($"is '{text}', and must be the address of the site alone, without '{tail}'").And.EndWith("Write https://mysite.com/");
    }

    [Theory]
    [InlineData("app.mysite.com")]
    [InlineData("/")]
    [InlineData("//app.mysite.com/")]
    [InlineData("https:/app.mysite.com/")]
    [InlineData("https:app.mysite.com")]
    [InlineData("ftp://app.mysite.com/")]
    [InlineData("file:///srv/site")]
    [InlineData("true")]
    public void Parse_refuses_what_is_not_a_complete_http_or_https_address(string text)
    {
        //Act
        var address = SiteAddress.Parse(text, out var problem);

        //Assert
        address.Should().BeNull();
        problem.Should().Be($"is '{text}', which is not a complete web address. Write the site's address with https:// (or http://) in front, for example https://www.example.com/");
    }

    [Theory]
    [InlineData("https://")]
    [InlineData("https:///")]
    [InlineData("https://?")]
    [InlineData("https://*.mysite.com/")]
    [InlineData("https://my site.com/")]
    [InlineData("https://mysite.com:/")]
    [InlineData("https://mysite.com:0/")]
    [InlineData("https://mysite.com:99999/")]
    [InlineData("https://mysite.com:https/")]
    [InlineData("https://%6dysite.com/")]
    [InlineData("https://[fe80::1%25eth0]/")]
    [InlineData("https://mysite..com/")]
    public void Parse_refuses_a_host_or_a_port_that_is_none(string text)
    {
        //Act
        var address = SiteAddress.Parse(text, out var problem);

        //Assert
        address.Should().BeNull();
        problem.Should().Contain("is not a host name with an optional port").And.Contain("https://www.example.com/");
    }

    [Theory]
    [InlineData("https://jo:secret@mysite.com/")]
    [InlineData("https://jo@mysite.com/")]
    [InlineData("https://@mysite.com/")]
    [InlineData("jo:secret@mysite.com")]
    public void Parse_refuses_a_user_name_and_never_repeats_it(string text)
    {
        //Act
        var address = SiteAddress.Parse(text, out var problem);

        //Assert
        address.Should().BeNull();
        problem.Should().NotContain("jo").And.NotContain("secret").And.Contain("https://www.example.com/");
    }
}
