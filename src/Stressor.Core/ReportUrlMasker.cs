namespace Stressor.Core;

/// <summary>Masks sensitive parts of URLs for JSON session reports.</summary>
public static class ReportUrlMasker
{
    private const string MaskedValue = "***";

    /// <summary>
    /// Returns a copy of <paramref name="url"/> with userinfo and query parameter values masked.
    /// </summary>
    public static string Mask(string url)
    {
        ArgumentNullException.ThrowIfNull(url);

        string prefix;
        string rest;
        var schemeSeparator = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparator >= 0)
        {
            prefix = url[..(schemeSeparator + 3)];
            rest = url[(schemeSeparator + 3)..];
        }
        else if (url.StartsWith("//", StringComparison.Ordinal))
        {
            prefix = "//";
            rest = url[2..];
        }
        else
        {
            prefix = string.Empty;
            rest = url;
        }

        var authorityEnd = FindAuthorityEnd(rest, 0);
        var maskedAuthority = MaskAuthorityUserinfo(rest[..authorityEnd]);
        var maskedRemainder = MaskQueryInRemainder(rest[authorityEnd..]);

        return string.Concat(prefix, maskedAuthority, maskedRemainder);
    }

    private static string MaskAuthorityUserinfo(string authority)
    {
        var atIndex = authority.LastIndexOf('@');
        if (atIndex < 0)
        {
            return authority;
        }

        return string.Concat(MaskedValue, "@", authority[(atIndex + 1)..]);
    }

    private static string MaskQueryInRemainder(string remainder)
    {
        var queryStart = remainder.IndexOf('?');
        if (queryStart < 0)
        {
            return remainder;
        }

        var fragmentStart = remainder.IndexOf('#', queryStart + 1);
        if (fragmentStart < 0)
        {
            fragmentStart = remainder.Length;
        }

        var pathAndQueryPrefix = remainder[..(queryStart + 1)];
        var query = remainder[(queryStart + 1)..fragmentStart];
        var fragment = remainder[fragmentStart..];

        return string.Concat(pathAndQueryPrefix, MaskQueryString(query), fragment);
    }

    private static string MaskQueryString(string query)
    {
        if (query.Length == 0)
        {
            return query;
        }

        var segments = query.Split('&');
        for (var i = 0; i < segments.Length; i++)
        {
            segments[i] = MaskQuerySegment(segments[i]);
        }

        return string.Join('&', segments);
    }

    private static string MaskQuerySegment(string segment)
    {
        var equalsIndex = segment.IndexOf('=');
        if (equalsIndex < 0)
        {
            return segment;
        }

        if (equalsIndex == segment.Length - 1)
        {
            return segment;
        }

        return string.Concat(segment.AsSpan(0, equalsIndex + 1), MaskedValue);
    }

    private static int FindAuthorityEnd(string url, int start)
    {
        for (var i = start; i < url.Length; i++)
        {
            var ch = url[i];
            if (ch is '/' or '?' or '#')
            {
                return i;
            }
        }

        return url.Length;
    }
}
