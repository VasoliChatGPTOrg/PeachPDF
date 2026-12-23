// See the LICENSE file in the solution root for more information.

using PeachDrawing.PDF.Engine.IO;

namespace PeachDrawing.PDF.Engine;

/// <summary>
/// The name of a destination, where something leads to it (the <c>/Dest</c> of a link, the <c>/D</c> of its action). It is written as the key the
/// destination has in the name tree at that time, since a name added later can change the form of every key.
/// </summary>
internal sealed class PdfDestinationName(PdfDocument document, string name) : PdfItem
{
    private PdfString Key => document.Internals.Catalog.DestinationKey(name);

    /// <summary>
    /// Returns the string as it is written.
    /// </summary>
    public override string ToString() => Key.ToString();

    internal override void WriteObject(PdfWriter writer) => writer.Write(Key);
}
