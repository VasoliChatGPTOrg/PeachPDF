# A JPEG that is not resized is embedded byte for byte, with or without an ICC profile

An untagged RGB or gray JPEG used to be decoded and encoded again at the image source's default quality (75), whatever
its own quality was, because only a file with a usable ICC profile offered its bytes (`PeachImageSource.DecodeRgbOrGrayJpeg`).
The first version of the pass-through had recorded the profile as the only reason to prefer it; the loss of a second encode is
the other one. BookProof found it on imposed sheets with `DownscaleImages = false`: the importer hands a page's `/DCTDecode` data
to the canvas as a JPEG, so every generation of a PDF encoded it once more. One photo took 89,385 bytes on the page and 72,673
on the sheet, at the same 472 × 354 pixels.

- `EmbedJpegPassthrough` already wrote a bare `/DeviceRGB` or `/DeviceGray` for data without a profile; nothing changed there.
- **The bare color space is right without looking at markers.** PDF's `/DCTDecode` takes three components as YCbCr unless an
  Adobe marker says otherwise, and PeachImage's `ColorSpaceResolver` applies the same rule, so the file means the same pixels to a
  reader as it did to the decoder. A file with component ids `R`, `G`, `B` and no Adobe marker is read as RGB by readers built on
  libjpeg and as YCbCr by the letter of the PDF specification; the re-encode had fixed the second reading into the pixels.
- **The profile has to match the component count.** The old code took the first usable profile of either kind and took the color
  space from the profile, so a gray JPEG tagged with an RGB profile became a three-component `/ICCBased` image over one-component
  data. The color space now comes from the decoded pixel format, and a profile of the other kind is left out.
- A resized embed still takes `SaveAsJpeg` at `DownscaleQuality`; `ImageCompression` never applied to JPEG sources and still does not.
- The file is not trimmed: EXIF, XMP and anything after the end-of-image marker go into the PDF, as they already did for a tagged JPEG.
- A JPEG XL made by recompressing a JPEG re-enters `Decode` as that JPEG, so an untagged one is now embedded as it was, too.

**Evidence.** One page with a PNG and the same picture as a YCbCr, a progressive, an RGB (with and without the Adobe marker) and a
gray JPEG: every file is in the PDF byte for byte, and poppler and PDFium both draw all of them within 4 of 255 of the PNG's
colors, the one without the marker included.

Tests: `PeachImageSourceTests` (`JpegPassthrough_*`), `CmykImageIntegrationTests` (`RgbJpeg_WithoutIccProfile_*`,
`GrayJpeg_NaturalSize_UsesDeviceGray`), `PeachImageSourceJxlTests.RecompressedJpegWithoutIccProfile_EmbedsTheOriginalJpegBytes`,
`PdfPagePainterTests.Jpeg_DrawnIntoAnotherPdf_KeepsItsBytes`.
