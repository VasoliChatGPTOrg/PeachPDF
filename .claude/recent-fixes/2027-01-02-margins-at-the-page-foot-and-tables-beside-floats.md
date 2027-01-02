# Margins at the foot of a page, tables beside floats of the next page

- A table below a picture that floated to the next page asked for a break to the page after its own, and its own pass set it back to the page before
  (`MoveTheTableOffAFootWithoutRoomForItsFirstRow` lowered the slot by any number of pages). The two took turns and the layout never ended. The slot is lowered only from the page
  right after the one being filled, and `RequestBreakBelowFloats` asks with `StaticTop`. As a bound for what is not known yet, `DriveBlockChildPass` counts the starts of a child:
  after 32 `StaysWhereItBegins` makes every mover leave it alone.
- A table beside a float that begins the next page was laid out by the pass of the page before: its caption and header were placed, its rows stopped at once, and the continuation
  drew the header again. Such a table asks for the break (`isTheNextPageLeftToIt`).
- `CssRect.BottomWithinLine` counts the margins of a picture in a line, so a line whose picture margin does not fit goes on. Not where picture and margins are higher than a page.
- A float whose border box fits and whose margin below does not begins the next page (`HasNoRoomForTheMarginBelowIt`), for a float between blocks and for one in a line. One whose own box
  goes over the foot is divided or moved as before: the first version took those too and made the comparison worse.
- `TopOnThePageItLeft` keeps where such a float was placed first. `HeightWithTheFloatsFrom` needs it to tell whether an undivided figure fits the next page with its float.
- `ActualBottom` contains the bottom border. `CollapsedMarginBefore` and `MarginBelow` added the border once more where an empty block or a float stood between the two, which
  the remark there ruled out for the wrong reason.
- `ConvertEmToPoints` rounded to a tenth of a point. `text-indent` is the property that shows it, as the others keep the `em`.
- The estimate of a row's height took the height of the font where the line-height is lower, and a line for an empty cell. Real layout cannot take back an estimate that is too high.
- The line above a picture as high as the page went on with it and left the heading alone: `LeavesNothingOnItsPage` is asked there as well.
- Test changed: `TheMarginBelowAFloatDoesNotShortenTheLinesOfTheNextPage` has a float that begins the page now, as the one it had goes to the next page in Chromium too. The
  former geometry is in `AFloatBelowText_ThatHasNoRoomForItsMargin_BeginsTheNextPage`.
- Random documents like books that print each word where Chromium does: 257 to 260 of 400, and 297 of 400 without orphans and widows. Those with pictures: 186 to 196 of 300, 279 to
  280 of 291, 278 to 281 of 320. All 1200 documents end.
