// See the LICENSE file in the solution root for more information.

using System;
using System.Buffers;
using System.Globalization;
using System.Text;

namespace PeachDrawing.PDF.Engine.Internal;

/// <summary>
/// Writes the address a link or a bookmark leads to. A PDF holds it in 7-bit ASCII (ISO 32000-1 12.6.4.7), while a document may state it in any script.
/// </summary>
internal static class PdfUriText
{
    // RFC 3986 2: the unreserved and the reserved characters, and the percent sign of an escape that is there already.
    private static readonly SearchValues<char> UriCharacters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~:/?#[]@!$&'()*+,;=%");

    /// <summary>
    /// The URI of an address. A character a URI has no room for becomes the percent-encoded bytes of its UTF-8 form, which is how RFC 3987 3.1 maps an
    /// address in another script; the host of a web address becomes its ASCII form (IDNA), which is what a name server knows; and what a browser
    /// overlooks in a link - white space around it, a line break inside it, a backslash for a slash - is written as the browser understands it. An address that
    /// is a URI already stays as it is.
    /// </summary>
    public static string Of(string address)
    {
        int start = 0, end = address.Length;
        while (start < end && address[start] <= ' ')
            start++;
        while (end > start && address[end - 1] <= ' ')
            end--;
        address = address[start..end];

        if (address.AsSpan().IndexOfAnyExcept(UriCharacters) < 0)
            return address;

        int colon = address.IndexOf(':');
        bool isWebAddress = colon > 0 && address[..colon].ToLowerInvariant() is "http" or "https" or "ftp" or "ws" or "wss";
        var uri = new StringBuilder(address.Length + 32);
        int host = isWebAddress && address.AsSpan(colon + 1).StartsWith("//") ? colon + 3 : -1;
        if (host < 0)
        {
            Append(uri, address, isWebAddress);
            return uri.ToString();
        }

        int hostEnd = address.AsSpan(host).IndexOfAny(@"/\?#") is >= 0 and var length ? host + length : address.Length;
        host += address.AsSpan(host, hostEnd - host).LastIndexOf('@') + 1;
        int port = address.AsSpan(host, hostEnd - host).LastIndexOf(':') is >= 0 and var before ? host + before : hostEnd;

        Append(uri, address.AsSpan(0, host), isWebAddress);
        Append(uri, HostInAscii(address[host..port]), isWebAddress);
        Append(uri, address.AsSpan(port), isWebAddress);
        return uri.ToString();
    }

    private static string HostInAscii(string host)
    {
        if (Ascii.IsValid(host))
            return host;

        try
        {
            return new IdnMapping().GetAscii(host);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            // Not a name IDNA allows, or a platform without it: it is written percent-encoded, as RFC 3987 leaves room for.
            return host;
        }
    }

    private static void Append(StringBuilder uri, ReadOnlySpan<char> text, bool isWebAddress)
    {
        Span<byte> bytes = stackalloc byte[4];
        bool isPath = true;
        foreach (var rune in text.EnumerateRunes())
        {
            isPath &= rune.Value is not ('?' or '#');
            if (rune.IsAscii && UriCharacters.Contains((char)rune.Value))
            {
                uri.Append((char)rune.Value);
            }
            else if (rune.Value == '\\' && isWebAddress && isPath)
            {
                uri.Append('/');
            }
            else if (rune.Value is not ('\t' or '\r' or '\n'))
            {
                foreach (var part in bytes[..rune.EncodeToUtf8(bytes)])
                    uri.Append(CultureInfo.InvariantCulture, $"%{part:X2}");
            }
        }
    }
}
