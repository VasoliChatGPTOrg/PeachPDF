# A damaged colour profile in a picture takes seconds

PeachImage 0.8.1 reads the table of an ICC profile without comparing the lengths in it with the length of the profile, and allocates what a damaged one names: up to two gigabytes, which are given back at once
but take about 4 seconds, twice for a picture. The picture is drawn. A profile in a PNG is not concerned, because its compression has a checksum. The check belongs to PeachImage; here the profile would have to
be found in every container format first.
