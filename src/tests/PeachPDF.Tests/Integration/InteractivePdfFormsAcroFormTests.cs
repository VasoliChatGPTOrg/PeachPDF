using PeachDrawing.PDF;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;

namespace PeachPDF.Tests.Integration
{
    public class InteractivePdfFormsAcroFormTests
    {
        [Fact]
        public async Task EnableInteractivePdfForms_False_AllocatesNoAcroFormObject()
        {
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input name='n' value='hi' /></body></html>", PageSize.A4);

            Assert.False(result.Inspect().Catalog.ContainsKey("/AcroForm"));
        }

        [Fact]
        public async Task TextField_ProducesTextFieldWithNameAndValue()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input name='email' value='a@b.com' /></body></html>", config);

            var fields = Fields(result.Inspect());
            var field = Assert.Single(fields);
            var textField = PdfFieldAssert.IsKind(PdfFieldKind.Text, field);

            Assert.Equal("/Tx", textField.FieldType);
            Assert.Equal("email", textField.PartialFieldName);
            Assert.Equal("a@b.com", textField.Value);
            Assert.True(textField.Rectangle.Width > 0);
            Assert.True(textField.Rectangle.Height > 0);
        }

        // The name of a field, its value and its options are text; one letter outside Latin-1 in any of them stopped the whole document.
        [Theory]
        [InlineData("<input name='место' value='Београд'>", "Београд", "")]
        [InlineData("<textarea name='место'>Београд</textarea>", "Београд", "")]
        [InlineData("<select name='место'><option>Ниш</option><option selected>Београд</option></select>", "Београд", "Ниш=Ниш, Београд=Београд*")]
        [InlineData("<select name='место'><option value='н'>Ниш</option><option value='б' selected>Београд</option></select>", "б", "н=Ниш, б=Београд*")]
        [InlineData("<input type='checkbox' name='место' value='Београд' checked>", "Београд", "")]
        [InlineData("<input type='radio' name='место' value='Београд' checked>", "Београд", "")]
        [InlineData("<input type='radio' name='место' value='a[1] {b}/c' checked>", "a[1] {b}/c", "")]
        public async Task FieldInAnyScript_KeepsItsNameValueAndOptions(string control, string value, string options)
        {
            using var stream = new MemoryStream();
            (await new PdfGenerator().GeneratePdf($"<html><body>{control}</body></html>", new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true })).Save(stream);

            byte[][] files =
            [
                stream.ToArray(),
                PdfOperation.LoadBytes(stream.ToArray()).WithCopyMode(PdfCopyMode.ObjectCopy).TakePages("1").ToArray(),
                PdfOperation.LoadBytes(stream.ToArray()).WithCopyMode(PdfCopyMode.Redraw).TakePages("1").ToArray(),
            ];

            Assert.All(files, file =>
            {
                var field = Assert.Single(PdfPageSource.Open(file).GetFormFields(0));
                Assert.Equal(("место", value, options), (field.Name, field.Value, string.Join(", ", field.Options.Select(o => $"{o.Value}={o.Label}{(o.Selected ? "*" : "")}"))));
                Assert.Equal(field.Kind is PdfFormFieldKind.Checkbox or PdfFormFieldKind.Radio, field.IsChecked);
            });
        }

        // The name of a button's "on" state is limited to PDFDocEncoding. When one button of a group stands for other text, /Opt says what each of them stands
        // for, and all are named by their positions (ISO 32000-1 12.7.4.2.3), so that the one with the value "1" is not taken for the second one.
        [Fact]
        public async Task RadioGroupInAnyScript_NamesItsStatesByPosition()
        {
            using var stream = new MemoryStream();
            (await new PdfGenerator().GeneratePdf("<html><body><input type='radio' name='град' value='1'><p style='break-before: page'><input type='radio' name='град' value='Београд' checked>" +
                                                  "<input type='radio' name='град' value='Ниш'></p></body></html>", new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true })).Save(stream);

            var group = PdfFieldAssert.IsKind(PdfFieldKind.Radio, Assert.Single(Fields(PdfFile.Parse(stream.ToArray()))));
            Assert.Equal("/1", group.Value);
            Assert.Equal(["/Off", "/1", "/Off"], group.Kids.Select(kid => kid.AppearanceState));
            var source = PdfPageSource.Open(stream.ToArray());
            Assert.Equal(["1", "Београд", "Ниш"], source.GetFormFields(0).Concat(source.GetFormFields(1)).Select(button => button.Value));

            // Without the first page the group has two buttons, and still says what each stands for.
            Assert.All([PdfCopyMode.ObjectCopy, PdfCopyMode.Redraw], mode =>
            {
                var part = PdfPageSource.Open(PdfOperation.LoadBytes(stream.ToArray()).WithCopyMode(mode).TakePages("2").ToArray());
                Assert.Equal([("Београд", true), ("Ниш", false)], part.GetFormFields(0).Select(button => (button.Value, button.IsChecked)));
            });
        }

        [Fact]
        public async Task Checkbox_Checked_ProducesCheckboxFieldWithYesState()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input type='checkbox' name='agree' checked /></body></html>", config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Checkbox, Assert.Single(Fields(result.Inspect())));

            Assert.Equal("/Btn", field.FieldType);
            Assert.Equal("/Yes", field.Value);
            Assert.Equal("/Yes", field.AppearanceState);
        }

        [Fact]
        public async Task Checkbox_Unchecked_ProducesOffState()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input type='checkbox' name='agree' /></body></html>", config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Checkbox, Assert.Single(Fields(result.Inspect())));

            Assert.Equal("/Off", field.Value);
            Assert.Equal("/Off", field.AppearanceState);
        }

        [Fact]
        public async Task RadioGroup_SharedName_ProducesOneFieldWithTwoKids()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var html = "<html><body>" +
                       "<input type='radio' name='color' value='red' checked />" +
                       "<input type='radio' name='color' value='green' />" +
                       "</body></html>";
            var result = await new PdfGenerator().GeneratePdf(html, config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Radio, Assert.Single(Fields(result.Inspect())));

            Assert.Equal("/Btn", field.FieldType);
            Assert.Equal("/Red", field.Value, ignoreCase: true);
            Assert.Equal(2, field.Kids.Count);
            Assert.Equal("/Red", field.Kids[0].AppearanceState, ignoreCase: true);
            Assert.Equal("/Off", field.Kids[1].AppearanceState);
        }

        [Fact]
        public async Task Select_ProducesComboFieldWithOptionsAndSelectedValue()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var html = "<html><body><select name='color'>" +
                       "<option value='r'>Red</option>" +
                       "<option value='g' selected>Green</option>" +
                       "</select></body></html>";
            var result = await new PdfGenerator().GeneratePdf(html, config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Combo, Assert.Single(Fields(result.Inspect())));

            Assert.Equal("/Ch", field.FieldType);
            Assert.Equal("g", field.Value);
            var opt = field.Dict.Array("/Opt");
            Assert.NotNull(opt);
            Assert.Equal(2, opt!.Count);
        }

        [Fact]
        public async Task Checkbox_Checked_WithValueLiterallyOff_StillDistinguishesFromUnchecked()
        {
            // A literal value="Off" would otherwise collide with PDF's own reserved "unchecked"
            // state name, making a checked box indistinguishable from an unchecked one.
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input type='checkbox' name='agree' value='Off' checked /></body></html>", config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Checkbox, Assert.Single(Fields(result.Inspect())));

            Assert.NotEqual("/Off", field.Value);
            Assert.Equal(field.Value, field.AppearanceState);
        }

        [Fact]
        public async Task TextField_AutoFontSize_SetsAutoSizeDefaultAppearance()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input name='n' value='hi' style='-peachpdf-pdf-form-field-auto-font-size:auto' /></body></html>", config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Text, Assert.Single(Fields(result.Inspect())));

            Assert.Equal("/Helv 0 Tf 0 g", field.DefaultAppearance);
        }

        [Fact]
        public async Task TextField_WithoutAutoFontSize_SetsFixedSizeDefaultAppearance()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input name='n' value='hi' /></body></html>", config);

            var field = PdfFieldAssert.IsKind(PdfFieldKind.Text, Assert.Single(Fields(result.Inspect())));

            Assert.DoesNotContain("0 Tf", field.DefaultAppearance);
            Assert.Contains("/Helv", field.DefaultAppearance);
        }

        [Fact]
        public async Task NoneOverride_ProducesNoField()
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A4, EnableInteractivePdfForms = true };
            var result = await new PdfGenerator().GeneratePdf(
                "<html><body><input name='n' style='-peachpdf-pdf-form-field:none' /></body></html>", config);

            Assert.Empty(Fields(result.Inspect()));
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        static IReadOnlyList<FormField> Fields(PdfFile document) => document.FormFields;
    }
}
