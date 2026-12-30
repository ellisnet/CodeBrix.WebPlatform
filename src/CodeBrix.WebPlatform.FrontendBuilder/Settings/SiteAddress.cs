using System;

namespace CodeBrix.WebPlatform.FrontendBuilder.Settings;

/// <summary>
/// The public address of a site (<see cref="PlatformFrontendOptions.BaseUrl"/>), checked and
/// normalised. THE RULE: <c>http</c> or <c>https</c>, a host, and optionally a port - nothing else.
/// <list type="bullet">
/// <item>One slash after the host is accepted and changes nothing.</item>
/// <item>A path is refused, because crawlers read <c>robots.txt</c> at the root of a host only,
/// and the platform serves an application at the root. So are a query and a fragment, which no
/// site address has, and a user name or password, which would be published.</item>
/// <item><c>http</c> is accepted, because a site on an internal network may have no certificate
/// and the sitemap must name the address the site really answers at; <c>localhost</c> and numeric
/// addresses are accepted for the same reason.</item>
/// </list>
/// Normalised: the scheme and the host in lowercase, a host in another script in its ASCII form
/// (what sitemaps must hold), and no port when it is the scheme's own.
/// </summary>
internal sealed class SiteAddress
{
    /// <summary>The address messages show as an example.</summary>
    internal const string Example = "https://www.example.com/";

    private SiteAddress(string origin)
    {
        Origin = origin;
    }

    /// <summary>
    /// The address WITHOUT a slash at the end (<c>https://www.example.com</c>): put an address of
    /// the site, which starts with a slash, straight behind it.
    /// </summary>
    internal string Origin { get; }

    /// <summary>The address with the slash at the end: the site's root page.</summary>
    /// <returns>The address.</returns>
    public override string ToString() => Origin + "/";

    /// <summary>Checks an address.</summary>
    /// <param name="text">The address as the developer wrote it; blanks around it are ignored.</param>
    /// <param name="problem">What is wrong with it and what to write, to follow the name of the
    /// setting in a message; <c>null</c> when nothing is.</param>
    /// <returns>The address, or <c>null</c> when it breaks the rule.</returns>
    internal static SiteAddress Parse(string text, out string problem)
    {
        text = text.Trim();
        var scheme = text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "https://"
            : text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "http://"
            : null;
        if (scheme == null)
        {
            // A value with an '@' may hold a password and is not repeated, here or below.
            problem = $"{(text.Contains('@') ? "is" : $"is '{text}', which is")} not a complete web address. Write the site's address with https:// (or http://) in front, for example {Example}";
            return null;
        }

        // Taken apart by hand and not by Uri alone, which quietly mends what a developer should
        // be told about (backslashes, "/portal/..", an empty query).
        var rest = text.Substring(scheme.Length);
        var end = rest.IndexOfAny(new[] { '/', '\\', '?', '#' });
        var host = end < 0 ? rest : rest.Substring(0, end);
        var tail = end < 0 ? string.Empty : rest.Substring(end);
        if (host.Contains('@'))
        {
            problem = $"holds a user name or a password (the part before the '@'), which would be published. Write the site's address without it, for example {Example}";
            return null;
        }

        var origin = Normalise(scheme, host);
        if (origin == null)
        {
            problem = $"is '{text}', in which '{host}' is not a host name with an optional port. Write the site's address, for example {Example}";
            return null;
        }

        if (tail.Length > 0 && tail != "/")
        {
            problem = $"is '{text}', and must be the address of the site alone, without '{tail}': crawlers look for robots.txt at the root of a host only. Write {origin}/";
            return null;
        }

        problem = null;
        return new SiteAddress(origin);
    }

    private static string Normalise(string scheme, string host)
    {
        // '%' would be an escaped character or the zone of a link-local address; neither is a public address.
        if (host.EndsWith(':') || host.Contains('%') || !Uri.TryCreate(scheme + host + "/", UriKind.Absolute, out var uri)
            || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6) || uri.Port == 0)
        {
            return null;
        }

        try
        {
            // IdnHost leaves out the brackets of an IPv6 address.
            var name = uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost;
            return scheme + name + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }
}
