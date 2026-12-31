# Damaged pictures

A picture whose bytes cannot be decoded is a broken image, which `PeachImageSource.DecodeCore` says with an `InvalidOperationException`. It did so for `ImageFormatException` only, and a damaged length in a
file ends in whatever the read it leads to throws (`ArgumentOutOfRangeException` for a PNG chunk of four gigabytes). Everything but a lack of memory is now a broken image.

A damaged header can name a size that takes gigabytes: PeachImage's own limit is 2^28 pixels, a gigabyte before anything is drawn, and two such pictures at a time ended the process. A picture of more than 40
million pixels must now have a byte for each 4000 of them (`IsBiggerThanItsFileCanSay`); below that no size is refused, as an empty scanned page is 35 million pixels in a kilobyte.

Found by printing pictures of 26 kinds (PNG, JPEG, GIF, WebP, BMP, TIFF, ICO, AVIF, JPEG 2000) with random damage: 60,000 print without an exception. One in ten thousand still takes some seconds, see the
accepted gap about damaged colour profiles.
