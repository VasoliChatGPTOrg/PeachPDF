# Text in any script reaches the PDF

One letter above U+00FF in the wrong place stopped a whole document with "RawString contains invalid character". An `id` that a link leads to
(`<a href="#глава">`), the producer, the language, the name of an attached file, the name, value or option of a form field: all of these were written as
PDF strings of one byte a character. `PdfString.FromText` and `Elements.SetText` now write ASCII text as before and any other text as UTF-16 with a
byte-order mark, and everything that is a *text string* in the specification goes through them.

## Names of destinations and attached files

- They are the keys of name trees. A tree is ordered and searched by the bytes of its keys, and "any encoding of the keys may be used as long as it is
  self-consistent" (ISO 32000-1 7.9.6). PDFium does not search by the bytes: it decodes each key as a text string and stops at the first one that is greater.
  With `(z1)` beside `<FEFF0061...>` ("a-глава") the two orders differ, and PDFium does not find the place. So the keys of a tree share one form: all of
  them become UTF-16 as soon as one name is not ASCII. UTF-16 code units compared as bytes and .NET's ordinal order are the same order.
- The form is known only when the last name is there, and a link is often made before that. `PdfDestinationName` asks the catalog for the form when the file
  is written.
- A link to a place is written by `PdfCatalog.DestinationKey` in exactly the bytes of the key: a reader may compare them.
- Pages that are copied object by object bring links of their own. A name is decoded and written again, also when the source used a PDF name (which leads into
  the old `/Dests` dictionary of the catalog; the output has only the name tree).

## Addresses

`/URI` is "encoded in 7-bit ASCII" (12.6.4.7), and an address used to be written with a currency sign for every letter above U+00FF. `PdfUriText` maps it as RFC 3987 3.1
does: UTF-8, percent-encoded, and the host of a web address through IDNA. The rows of `Address_IsWrittenAsTheUriItStandsFor` were printed with Chromium 158;
the four that differ from it say why. An address that is a URI already is not touched, not even normalized. The reader (`PdfPageSource.GetLinks`) understands
addresses that other writers left as raw UTF-8 or as UTF-16.

The action was a `PdfLiteral`, and the text of a literal is not encrypted. In an encrypted document the address stood in plain text, and a reader, which decrypts every
string, got garbage. `PdfUriAction` writes the same bytes as the literal did, but its string is one like any other. That it still writes `<</S/URI/URI(...)>>` in one
piece is not for a reader: nine of the eleven documents of `PdfOutputBaselineTests` have links and no encryption, and their unchanged hashes show that nothing
else in them changed. The hashes of the two encrypted ones were written anew for this reason only.

## Form fields

- Names, values and choices are text strings.
- The name of the "on" state of a check box or radio button is what it stands for, and the specification limits such a name to PDFDocEncoding. When a button of
  a field stands for other text, `/Opt` says what each of them stands for and the states of all are named by position (12.7.4.2.3, Table 227). Naming
  only the one that needs it would take the button at position 1 for the one whose value is "1". `PdfButtonStates` owns this; the reader
  takes the export value from `/Opt`, and a copy that loses buttons with their pages loses their entries.
- A name is written with `#` and two digits for every byte outside `!`-`~` and for all ten delimiters. `[`, `]`, `{` and `}` were written as they are, which cut
  the name (`value="a[1]"`), and PDFium takes a bare 0x80 for white space.

## An encrypted stream with a dictionary in its own was not encrypted

Found with an attached file in an encrypted document: the reader got nothing, because the data stood there *in plain text* under the length of its
ciphertext. `PdfDictionary.WriteObject` encrypts the stream, hands the bytes to the writer in `PdfWriter.EncryptedStreamBytes` and then writes its
entries. A direct dictionary among them runs through the same method and cleared the property. It now puts back what it found. Every stream with a direct
dictionary among its entries was affected: attached files (`/Params`), images (`/DecodeParms`) and form XObjects (`/Resources`, `/Group`), not page contents,
whose resources belong to the page, nor fonts. In a small document with two pictures, a field, translucent content and an attached file, 10 of the 15 streams
stood in plain text.

## Evidence

- `PdfTextInAnyScriptTests`, `PdfFormFieldImportTests.ChoicesAndStatesInAnyScript_AreReadAndWrittenAgain`, `PdfWriterTests.Write_PdfName_EscapesSpecialCharacters`;
  in `PeachPDF.Tests`: `AnchorLink_ToAnIdInAnyScript_LeadsToItsElement`, `FieldInAnyScript_KeepsItsNameValueAndOptions`,
  `RadioGroupInAnyScript_NamesItsStatesByPosition`, `FileNameOutsideLatin1_IsTheKeyAndTheNameOfTheFile`,
  `Generated_StreamsWithADictionaryInTheirOwn_AreEncryptedToo`. 47 of these cases fail without the change.
- Read back with PDFium, MuPDF and poppler, plain and encrypted: all eight named places are found, attached files have their names and data, form fields their
  values, and PDFium reports the export values of the buttons.
- A document with links, a bookmark, attached files, pictures and a form field and its encrypted twin, both opened with MuPDF: every object and every stream is the same.
- Not covered: `#%D0%B3...` as the target of a link inside a document is not decoded; the default appearance a reader uses once somebody types into a
  field is still Helvetica in WinAnsi.
