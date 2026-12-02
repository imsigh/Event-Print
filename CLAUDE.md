# Event Print — start here

You have been pointed at this repository to help with it. This file is the whole briefing: what
the app is, where it stands, the one job left, and how to do it with the least work for the
person you are helping. Read it to the end before changing anything.

## If you are on the Mac: do this first

```sh
./setup-mac.sh
```

It installs .NET 8 into `~/.dotnet` if it is missing (no password), builds, runs the tests, lists
this Mac's printers, and prints what is left to do. It never prints on paper and is safe to run as
often as you like. Read what it prints and carry on from there. (If the Mac says it cannot be
run: `chmod +x setup-mac.sh run.sh make-app.sh`.)

Then follow "The job" below. `docs/PORTING-MAC.md` has the detail for each step.

## What this is

A deliberately small app for printing photos at events (first use: Santa photos). A camera is
tethered to a laptop and saves each photo into a folder. Event Print:

1. watches that folder and shows the newest photo,
2. lays the studio's branding over it (a logo, or a frame),
3. sends it to a Fuji Frontier DX400W over **USB**, in the number of copies asked for.

One main window with one Print button; `docs/window.png` is what it looks like. .NET 8, C#,
Avalonia (so the same windows run on Mac and Windows). Made by Chris at Focal Point Photography
with Claude Code on a Windows PC. His boss, who you are probably working for, uses a Mac, and the
event laptop is a MacBook.

It is **separate from Just Print** (the lab's Windows printing app, another repository). Nothing
is shared; do not add a dependency on it.

## Where it stands (2026-12-02)

| Part | State |
|---|---|
| Everything except printing: folder watch, cropping, branding, copies, all the windows | **Done**, and the same code on Mac and Windows. 26 tests pass on Windows and on a Mac. |
| Printing on Windows | **Prints** on the lab PC. The first prints had a white border; borderless now comes from saved driver settings, and nobody has yet confirmed a borderless print on paper. |
| Printing on a Mac (`src/EventPrint.Printing.Mac/CupsPrintSystem.cs`) | **Never run against a printer.** Written from how macOS printing works in general; the DX400's Mac driver has not been seen. This is the job. |
| The Mac's section of the Settings page | A starting point, never run. Build it out once the driver can be looked at (end of `docs/PORTING-MAC.md`). |
| Building on a Mac | **Proven** on a GitHub Mac (Apple silicon) at every push: `setup-mac.sh` builds and the tests pass, `make-app.sh` makes `Event Print.app`, and the app starts and lists printers. See the Actions tab. |
| The windows on a real Mac screen | **Nobody has looked.** The tests draw them off-screen. Fonts, the file choosers, and dragging with a trackpad are all unseen on a Mac. |

## The job: make it print from the MacBook

Done means: on the MacBook, a photo dropped into the watched folder appears in the window, and
pressing Print produces a correct borderless 4x6 with the branding on it.

1. `./setup-mac.sh`. Fix anything that fails.
2. If it says the DX400 is not set up, that needs the person (see "What to ask the person").
   Run the script again afterwards. With the printer there, it lists the printer's paper sizes.
3. If the printer or its paper sizes are missing or wrong, fix `CupsPrintSystem.cs` (and
   `src/EventPrint.Core/Ppd.cs` if the paper list is misread) until `--check "PRINTER NAME"`
   is right.
4. **Ask before using paper.** Then make one print without the window:
   `dotnet run --project src/EventPrint.App -- --print PHOTO --printer "NAME" --paper "PAPER"`
   and have the person check it: right size, ink to every edge, right way round, nothing scaled
   or shifted, colour believable. Fix and repeat until it is right.
5. `./run.sh`: open the window, choose a folder, drop a JPEG into it, press Print. Have the
   person try Adjust (placing the logo) and Crop with their own trackpad or mouse.
6. Build out the Mac's section of the Settings page from what the driver offers.
7. `./make-app.sh` and open `build/Event Print.app`, so they have something to double-click.
8. Write down what was proven (macOS version, driver version, the paper names that work, anything
   that had to change) in this file's table and in `docs/PORTING-MAC.md`, commit, and push.

You are expected to change the Mac printing part freely. You should not need to change anything
else; if you think you do, say why first. The Windows part must keep working: the tests cover it,
and GitHub runs them on a Mac at every push.

If you are **not** on a Mac, or no printer is attached, you cannot do steps 2 to 7. Say so rather
than guessing, and never mark something proven that you did not see happen.

## What to ask the person, and nothing more

The person on the Mac should have as little to do as possible. Do everything yourself that you
can: cloning, installing .NET (the script does it), building, testing, fixing, committing. Ask
only for what needs hands or eyes, one thing at a time, in plain words, saying why:

1. **Install Fujifilm's macOS driver for the Frontier DX400.** It is on Fujifilm's photofinishing
   downloads page, under DX400. It is an installer and asks for the Mac's password. You cannot
   do this for them.
2. **Plug the printer in by USB, switch it on, and add it** in System Settings → Printers &
   Scanners → Add Printer. Then print anything from Preview, so you both know the Mac and printer
   are talking before this app is involved.
3. **Which roll is loaded** (4, 5, 6 or 8 inch). The app cannot tell, and the paper size must
   match it.
4. **"May I make a test print?"** before every print, then **"how does it look?"**: size, borders,
   which way round, colour.
5. **Try the Adjust and Crop windows by hand.** Dragging has fooled the tests twice (see below).

If they want their changes to reach Chris, they need to be a collaborator on the GitHub
repository; without that, `git push` is refused. Tell them if it is.

## How it is put together

```
src/EventPrint.Core                 shared, no windows
    IPrintSystem.cs                 THE CONTRACT a printing part meets: read its comments first
    IPrinterSetup.cs                the contract for a printing part's own section of Settings
    FolderWatch.cs                  the camera's folder: new photos, Refresh, read-only
    PageComposer.cs                 makes the picture that prints AND the previews (one code path)
    Branding.cs, PhotoCrop.cs       where the logo goes; which part of a photo prints
    PrintFile.cs                    the PDF or JPEG handed to the printer
    Ppd.cs                          reads a Mac printer's paper sizes
    Settings.cs                     settings.json, crops.json, printed.json; the data folder
src/EventPrint.Printing.Mac         CupsPrintSystem       <- THE PART TO PROVE AND CHANGE
src/EventPrint.Printing.Windows     WindowsPrintSystem, DriverSettings  <- a working example
src/EventPrint.App
    Platform.cs                     picks the printing part; the only place that asks which system this is
    MainWindow                      the one window used all day
    PlaceWindow                     placing the logo (Adjust)
    CropWindow                      cropping one photo (Crop)
    SettingsWindow                  printer setup, Practice, where files are kept
    AskWindow                       a question with two answers
    Look.axaml                      how everything looks; shared by every window
    Cli.cs                          --check, --print, --driver: printing with no window
src/EventPrint.Tests                26 tests; FakePrinters stands in for a printer
docs/PORTING-MAC.md                 the Mac step-by-step, and how to build out the Mac's settings
setup-mac.sh, run.sh, make-app.sh   set up, run, and build the double-clickable app on a Mac
.github/workflows/mac.yml           builds and tests on a GitHub Mac at every push
```

The app's own files (settings, crops, the print files it makes) live in `~/.config/EventPrint` on
a Mac and `%APPDATA%\EventPrint` on Windows. `--data FOLDER` uses another folder, for trying
things without touching real settings.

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
- Any change to a window gets looked at: `dotnet test` saves pictures of every window into the
  temp folder `eventprint-shots`. Open them.
- A passing test is not a working drag. Twice the tests passed while dragging was dead or
  twitching for Chris (see "Things done by hand"). Anything worked with a mouse gets tried with a
  mouse, by you if you can and by the person if you cannot.
- Describe changes to the people who use it in their terms (photos, paper, printer), not code
  terms.

## Keep it simple

The people using this are at an event with a queue of children. Chris wants the main window
"dead simple". Before adding anything, ask whether they need it. These were on screen and were
taken off because they read as clutter; do not bring them back unasked:

- a Practice switch on the main window (it is in Settings, out of the way);
- "Print every new photo as it arrives" (removed altogether: Print sends the photo on screen,
  and nothing prints by itself);
- a Print button that changed its name (it always says Print);
- a tick on the Crop key for photos already cropped (it always says Crop);
- logo controls on the main window (anything done by hand on the print has its own window).

Settings that are rarely touched belong in the Settings window or `settings.json`.

## Things done by hand: the logo, the crop, bringing photos in

- **Every print is horizontal.** `PageComposer.View` always makes a wide picture; an upright
  photo is cropped to it.
- **Branding is a logo or a frame**, told apart by shape (`Branding.cs`). A PNG the shape of the
  print is a frame: it fills the sheet and the photo is fitted into its see-through part. Any
  other shape is a logo: it sits on the photo.
- **`PlaceWindow`** (the Adjust key) places the logo: press or drag anywhere on the print and the
  logo goes there; − and + size it. For every print; saved as `brandX`, `brandY` (fractions of the
  print) and `brandSize` (fraction of the long side). Choosing a branding file opens it at once;
  with no photo taken yet it shows a stand-in picture. It redraws the real print as the logo moves.
- **`CropWindow`** (the Crop key) crops one photo the way a photo editor does: the whole photo, a
  box locked to the print's shape with a grid of thirds and a spot at each corner, the rest
  dimmed. Drag inside to move, drag a spot to resize from the opposite corner. Saved per photo in
  `crops.json`. It redraws nothing: the box is shapes laid over one picture. The logo is drawn
  inside the box, because it belongs to the print: the logo and the crop never affect each other.
- In both, the presses land on `Touch`, a see-through layer over the picture.
- **Dragging was broken twice in ways the tests missed.** First, every mouse movement cancelled
  the redraw before it, so nothing showed until the hand stopped (the tests paused between
  movements). Then the lighter picture shown while dragging was a slightly different shape from
  the full one, so the photo twitched sideways. `PlaceTests` now moves the mouse without pausing
  and compares where the photo sits on screen. Keep those passing.
- **Watching, Refresh, Add photo.** Watching on (the usual): new photos appear by themselves.
  Off: they wait for Refresh. Add photo brings files in from anywhere, read where they are, then
  asks whether to keep watching, because a new shot arriving would take a reprint off the screen.

## Build and test

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
dotnet run --project src/EventPrint.App                          # the window
dotnet run --project src/EventPrint.App -- --check               # the printers this computer has
dotnet run --project src/EventPrint.App -- --check "NAME"        # and that printer's paper sizes
dotnet run --project src/EventPrint.App -- --print PHOTO --paper 4x6 --practice   # makes the file, sends nothing
```

On a Mac, after `./setup-mac.sh`: `./run.sh` to run, `./make-app.sh` to build
`build/Event Print.app`. If `dotnet` is "not found" in a new terminal, it is in `~/.dotnet`
(the scripts add it to the path themselves; by hand: `export PATH="$HOME/.dotnet:$PATH"`).

## What is known about the DX400, from Windows

Useful for comparison when the Mac behaves differently:

- The Windows driver offers these sizes, each in a fixed direction: 3.5x5, 4x6, 5x3.5, 5x7, 6x4,
  8x10, 8x12, A4, plus two the lab added (4x8, 4x4). The first number is taken to be the width
  across the roll (that is how Just Print treats them): "6 x 4 in" is a 4x6 on the 6" roll.
- On Windows, borderless cannot be switched on by a program: it lives in a part of the driver's
  settings only the driver understands, so prints go out with a saved copy of those settings
  (`DriverSettings`). On a Mac it is usually part of the paper size's name instead; that is
  unconfirmed for this driver.
- The printer takes rolls of 4, 5, 6 and 8 inches. Neither system's app knows which is loaded.
- The lab PC lists the DX400 twice (USB, and a network copy). The app picks neither by itself
  when there are two. A Mac may do something similar.

## The look

Every window follows Just Print's look, defined once in `src/EventPrint.App/Look.axaml`: one soft
grey sheet (`#E8EAEE`), things you press standing up out of it (class `key`), things you read or
choose from let down into it (class `well`), photos as white paper, ink `#1B1C20`, and Focal Point
orange `#F0641E` only in the mark and the lamps. Text must stay readable: no orange text on the
grey sheet. The font asked for is Segoe UI, which a Mac does not have; what it falls back to
there has not been looked at.
