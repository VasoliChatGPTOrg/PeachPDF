# An RGB or gray JPEG without an ICC profile keeps its bytes in the PDF

Before, such a JPEG was decoded and encoded again at quality 75 when it was drawn at its own size; now its file is embedded unchanged, as a tagged one already was. The picture no longer loses detail. A PDF with JPEG files of a higher quality than 75 gets larger, one with files of a lower quality gets smaller, and the file's metadata (EXIF, XMP) is now in the PDF. A JPEG that is downscaled for its display size is still encoded again at `DownscaleQuality`.
