# Event Print — start here

You have been pointed at this repository to help with it. This file tells you what the app is,
where it stands, and what needs doing. Read it to the end before changing anything.

## What this is

A deliberately small app for printing photos at events (first use: Santa photos). A camera is
tethered to a laptop and saves each photo into a folder. Event Print:

1. watches that folder and shows the newest photo,
2. lays a branding PNG over it (a band along the bottom with the studio's logo),
3. sends it to a Fuji Frontier DX400W over **USB**, in the number of copies asked for.

One window, one Print button. `docs/window.png` is what it looks like. .NET 8, C#, Avalonia (so
the same window runs on Mac and Windows). Made by Chris at Focal Point Photography with Claude
Code on a Windows PC; his boss works on a Mac.

It is **separate from Just Print** (the lab's Windows printing app, another repository). Nothing
is shared; do not add a dependency on it.

## Where it stands (2026-12-01)

| Part | State |
|---|---|
| Folder watch, cropping, branding, copies, the windows | Done. Same code on Mac and Windows. 26 tests pass on Windows. |
| Printing on Windows (`src/EventPrint.Printing.Windows`) | **Prints** on the lab PC (Chris, 2026-12-01): the first prints came out with a white border. Borderless now comes from saved driver settings (see below); **that has not been tried on paper yet.** |
| Printing on a Mac (`src/EventPrint.Printing.Mac`) | Written from general knowledge of macOS printing. **Never run on a Mac.** The DX400's Mac driver has not been seen. |
| Settings page | The window is done and shared. Each system supplies its own "Printer setup" section (`IPrinterSetup`): Windows opens the driver's settings (where borderless lives); the Mac one is a starting point to build out, see `docs/PORTING-MAC.md`. |
| Mac build | **Passes on a GitHub Mac** (2026-12-01, Apple silicon): `setup-mac.sh` builds and all its tests pass, `make-app.sh` makes `Event Print.app`, and the app starts and lists printers (none there). It runs at every push (Actions tab) and keeps the app as a download. `run.sh` has not been run. Nothing has run on a Mac with a printer. |

## The job right now: make it print from the MacBook

The event laptop is a MacBook. The one thing between this repository and a working event is the
Mac printing part. **`docs/PORTING-MAC.md` is the step-by-step**; follow it. In short:

1. Run `./setup-mac.sh`. It installs .NET 8 into `~/.dotnet` if it is missing (no password),
   builds, runs the tests, lists this Mac's printers, and prints what is left to do. Fix anything
   that fails. Run it again whenever something changes; it never prints.
2. If it says the DX400 is not set up, that part needs the person: installing Fujifilm's macOS
   driver, plugging in the USB cable, and adding the printer in System Settings → Printers &
   Scanners. Tell them exactly that, wait, and run the script again. When the printer is there,
   the script lists its paper sizes.
3. Fix `src/EventPrint.Printing.Mac/CupsPrintSystem.cs` (and `src/EventPrint.Core/Ppd.cs` if the
   paper list is wrong) until they are.
4. **Ask the person before using paper**, then make one print with `--print` and check it
   against the photo: right size, ink to every edge, right way round, colour believable.
5. Build out the Mac's section of the Settings page (the last part of `docs/PORTING-MAC.md`).
   Then run `./run.sh` and `./make-app.sh`; fix them if they do not work.
6. Write down what was proven (macOS version, driver version, the paper names that work) in this
   file and in `docs/PORTING-MAC.md`, and commit.

Done means: on the MacBook, a photo dropped into the watched folder appears in the window, and
pressing Print produces a correct borderless print with the branding on it.

**The person on the Mac should have as little to do as possible.** Do everything yourself that
you can: cloning, installing .NET (the script does it), building, testing, fixing, committing.
Ask them only for the things that need hands or eyes: installing the Fujifilm driver, plugging
in and adding the printer, saying yes to a test print, and looking at what comes out. Ask for
one thing at a time, in plain words, and say why.

You are expected to change the Mac printing part freely. You should not need to change anything
else; if you think you do, say why before doing it. The Windows part must keep working.

If you are **not** on a Mac, or no printer is attached, you cannot do steps 2 to 5. Say so rather
than guessing, and do not mark anything as proven that you did not see happen.

## How it is put together

```
src/EventPrint.Core               shared: folder watch, cropping + branding, the print file, settings
    IPrintSystem.cs               the contract every printing part meets (read its comments)
src/EventPrint.Printing.Mac       CupsPrintSystem      <- the part to prove and change
src/EventPrint.Printing.Windows   WindowsPrintSystem   <- a working example of the same contract
src/EventPrint.App                the window; Platform.cs picks the printing part for this computer
src/EventPrint.Tests              tests; FakePrinters stands in for a printer
docs/PORTING-MAC.md               the Mac step-by-step
```

Everything is shared between Mac and Windows except the printing part. Change printing on one
system by changing its class only. Do not test for the operating system anywhere but
`Platform.cs`.

## Rules

- **USB only, no internet at the event.** Print through the computer's own print queue. Nothing
  may need a network: no SNMP, no printing to an address, no cloud.
- The camera's folder is **read-only**: never move, rename or delete anything in it.
- The preview and the print come from the same code (`PageComposer.View`). Do not add a second
  way of drawing the photo.
- Tests use made-up pictures (`Scratch.Photo`). **Never commit a real photo**: these are pictures
  of other people's children, and this repository is public.
- No test or script sends anything to a real printer. `--print` without `--practice` uses paper:
  run it only when a person has said to.
- Asking a printer driver questions can hang or crash a program when the printer is unreachable.
  Only the picked printer is asked, off the main thread, with a time limit; keep it that way.
- Any change to the window gets looked at: run `dotnet test` and open the pictures it saves in the
  temp folder `eventprint-shots`.
- Describe changes to the people who use it in their terms (photos, paper, printer), not code terms.

## Keep it simple

The people using this are at an event with a queue of children. Before adding anything, ask
whether they need it. Three things were on screen and were taken off because they read as
clutter (Chris, 2026-12-01); do not bring them back unasked:

- a Practice switch on the main window (it is in Settings now, where it is out of the way);
- "Print every new photo as it arrives" (removed altogether: Print sends the photo on screen,
  and nothing prints by itself);
- a Print button that changed its name. It always says Print;
- a tick on the Crop key for photos that had been cropped. It always says Crop;
- logo controls on the main window (keys and dragging on the preview). Chris wants the main
  window "dead simple": anything done by hand on the print is done in its own window.

Settings that are rarely touched belong in `settings.json`, not on screen.

## Things done by hand: the logo, the crop, bringing photos in

- **Every print is horizontal** (Chris, 2026-12-02). `PageComposer.View` always makes a
  wide picture; an upright photo is cropped to it.
- **`PlaceWindow`** places the logo: press or drag anywhere on the print and the logo goes there;
  − and + size it. For every print; saved as `brandX`, `brandY` (fractions of the print) and
  `brandSize` (fraction of the long side) in `settings.json`. It redraws the real print as the
  logo moves.
- **`CropWindow`** crops one photo the way a photo editor does (Chris asked for exactly that,
  2026-12-02, after a first version that slid the photo under a fixed frame): the whole photo, a
  box locked to the print's shape with a grid of thirds and a spot at each corner, the rest
  dimmed. Drag inside to move, drag a spot to resize from the opposite corner. Saved by path in
  `crops.json` (`PhotoCrop`: the middle of the box and a zoom). It redraws nothing: the box is
  shapes laid over one picture. The logo is drawn inside the box, because it belongs to the print:
  the logo and the crop never affect each other.
- In both, the presses land on `Touch`, a see-through layer over the picture.
- **Dragging was broken twice in ways the tests missed.** First, every mouse movement cancelled the
  redraw before it, so nothing showed until the hand stopped (the tests paused between movements).
  Then the lighter picture shown while dragging was a slightly different shape from the full one,
  so the photo twitched sideways. `PlaceTests` now moves the mouse without pausing and compares
  where the photo sits on screen; keep those passing, and when changing anything that is dragged,
  try it with a real mouse or get the person to.
- `Branding.cs` explains logo versus frame. Choosing a branding file opens the logo window at once
  (`Frame_Click`); with no photo yet it shows a stand-in picture (`AppData.StandInPhoto`).
- **Watching** (`settings.watching`): on, the once-a-second timer brings new photos in; off, they
  wait for **Refresh** (`FolderWatch.TakeNow`). **Add photo** brings files in from anywhere,
  read in place, then asks whether to keep watching (`AskWindow`), because a new shot arriving
  would take a reprint off the screen.

## Build and test

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
dotnet run --project src/EventPrint.App                          # the window
dotnet run --project src/EventPrint.App -- --check               # the printers this computer has
dotnet run --project src/EventPrint.App -- --check "NAME"        # and that printer's paper sizes
```

On a Mac: `./run.sh` to run, `./make-app.sh` to build `build/Event Print.app`.

## Known facts about the DX400 on Windows

Useful as a comparison when the Mac behaves differently:

- The Windows driver offers these sizes, each in a fixed direction: 3.5x5, 4x6, 5x3.5, 5x7, 6x4,
  8x10, 8x12, A4, plus two the lab added (4x8, 4x4). The first number is taken to be the width
  across the roll (that is how Just Print treats them): "6 x 4 in" is a 4x6 on the 6" roll.
- Borderless cannot be switched on by a program: it lives in a part of the driver settings only the
  driver understands. Prints go out with a saved copy of those settings (`DriverSettings`): made in
  the driver's own window with `--driver "PRINTER NAME"`, or copied once from Just Print when it
  is on the same PC and has the printer set up. With neither, prints use Windows' own Printing
  preferences, which is how the first prints came out with a white border.
- The lab PC lists the DX400 twice: `FUJIFILM DX400` (USB) and `FUJIFILM9AF0BE (DX400)` (a network
  copy). The app picks neither by itself when there are two.
- The printer takes rolls of 4, 5, 6 and 8 inches. The app does not know which is loaded.

## The look

The window follows Just Print's look: one soft grey sheet (`#E8EAEE`), things you press standing
up out of it (class `key`), things you read or choose from let down into it (class `well`), photos
as white paper with a hairline, ink `#1B1C20`, and Focal Point orange `#F0641E` only in the mark
and the lamps. Text must stay readable: no orange text on the grey sheet. All of it is styles at
the top of `MainWindow.axaml`.

