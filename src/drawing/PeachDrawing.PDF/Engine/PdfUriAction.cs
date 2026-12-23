// See the LICENSE file in the solution root for more information.

using PeachDrawing.PDF.Engine.Internal;
using PeachDrawing.PDF.Engine.IO;

namespace PeachDrawing.PDF.Engine;

/// <summary>
/// The action of a link or a bookmark that opens an address (ISO 32000-1 12.6.4.7). Its string is one like any other, so it is encrypted with the rest
/// of the document, which the text of a <see cref="PdfLiteral"/> is not.
/// </summary>
internal sealed class PdfUriAction(string address) : PdfItem
{
    private readonly PdfString _uri = new(PdfUriText.Of(address));

    /// <summary>
    /// Returns the URI as it is written.
    /// </summary>
    public override string ToString() => _uri.ToString();

    internal override void WriteObject(PdfWriter writer) => writer.WriteUriAction(_uri);
}
