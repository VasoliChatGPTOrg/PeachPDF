using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PeachDrawing.PDF.Engine.Advanced;
using PeachDrawing.PDF.Engine.Annotations;

namespace PeachDrawing.PDF.Engine.AcroForms;

/// <summary>
/// The two states of each button of a check box or radio button field. The name of the "on" state is what the button stands for, its export value. Such a
/// name is limited to PDFDocEncoding, so as soon as one button stands for text in another script, "/Opt" holds what each of them stands for, and the
/// states of all are named by the buttons' positions (ISO 32000-1 12.7.4.2.3, Table 227).
/// </summary>
internal sealed class PdfButtonStates(PdfAcroField field)
{
    const string Off = "/Off";

    readonly List<(PdfAnnotation Button, PdfFormXObject On, PdfFormXObject Off, string ExportValue, bool IsOn)> _buttons = [];
    PdfArray? _exportValues;

    /// <summary>Gives a button its appearances, and the field its value when the button is on.</summary>
    public void Add(PdfAnnotation button, PdfFormXObject on, PdfFormXObject off, string exportValue, bool isOn)
    {
        _buttons.Add((button, on, off, exportValue, isOn));
        if (_exportValues is not null || Ascii.IsValid(exportValue))
        {
            Write(_buttons.Count - 1);
            return;
        }

        _exportValues = new PdfArray(field.Owner);
        field.Elements.SetObject(PdfAcroField.Keys.Opt, _exportValues);
        for (int position = 0; position < _buttons.Count; position++)
            Write(position);
    }

    void Write(int position)
    {
        var (button, on, off, exportValue, isOn) = _buttons[position];
        string name = "/" + (_exportValues is null ? exportValue : position.ToString(CultureInfo.InvariantCulture));
        _exportValues?.Elements.Add(PdfString.FromText(exportValue));

        var states = new PdfDictionary(field.Owner);
        states.Elements.SetReference(name, on);
        states.Elements.SetReference(Off, off);
        var appearances = new PdfDictionary(field.Owner);
        appearances.Elements.SetObject("/N", states);
        button.Elements.SetObject(PdfAnnotation.Keys.AP, appearances);
        button.Elements.SetName(PdfAnnotation.Keys.AS, isOn ? name : Off);
        if (isOn)
            field.Elements.SetName(PdfAcroField.Keys.V, name);
    }
}
