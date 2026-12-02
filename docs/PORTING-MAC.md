# Getting Event Print printing on the Mac

Written for whoever picks this up on the MacBook (a person, or Claude Code working for them). It says what is
already done, the one piece that needs proving on a Mac, and how to prove it.

## Where things stand (2026-12-01)

Everything was written and tested on a Windows PC. On Windows it lists the printers and reads
the DX400 driver's paper sizes, and has a printing part that goes through the Windows driver.

On the Mac, **one class has never been run**: `src/EventPrint.Printing.Mac/CupsPrintSystem.cs`. It was written
from how macOS printing works in general, without the DX400's Mac driver to look at. Everything else (the folder
watch, cropping, branding, the window) is the same code on both systems and needs no porting.

The scripts `run.sh` and `make-app.sh` have not been run on a Mac either.

## How the app is put together

```
src/EventPrint.Core               shared: folder watch, cropping + branding, the print file, settings
    IPrintSystem.cs               THE CONTRACT every printing part meets (read its comments first)
src/EventPrint.Printing.Mac       CupsPrintSystem      <- the part to prove and, if needed, change
src/EventPrint.Printing.Windows   WindowsPrintSystem   <- the working example of the same contract
src/EventPrint.App                the window; Platform.cs picks the printing part for this computer
src/EventPrint.Tests              tests; FakePrinters stands in for a printer
```

The app only ever talks to `IPrintSystem`. To change how the Mac prints, change `CupsPrintSystem`, or write a
new class that implements `IPrintSystem` and return it from `Platform.PrintSystem()` for macOS. Nothing else
needs to change, and the Windows part must keep working as it is.

`IPrintSystem` asks three things of a printing part:

1. `Queues()`: the printers' names.
2. `Papers(queue)`: the paper sizes the driver offers, each with the name needed to ask for it again and its
   width and height as the driver lays the sheet out.
3. `Send(queue, paper, file, copies, extraOptions)`: print a file that is already exactly the size of the paper,
   at 100%, with nothing added.

It also says which kind of file it wants made (`FileKind`: `"pdf"` or `"jpeg"`).

## Constraints that are not negotiable

- **USB only, no internet at the event.** Print through the Mac's own print queue for the USB-connected
  printer. Do not add anything that needs a network (no SNMP, no IPP to an address, no cloud).
- Everything the Mac needs must be installed before the event: the Fujifilm driver, and either the .NET 8 SDK
  or an app already built with `make-app.sh` (that app carries .NET inside it).
- The camera's folder is read-only. Tests use made-up pictures only.

## Proving it, step by step

Do these with the DX400 connected by USB and added in System Settings → Printers & Scanners, and after a test
page from Preview has printed (so any problem found here is this app's, not the Mac's).

1. `dotnet build EventPrint.sln` and `dotnet test EventPrint.sln`. All should pass on a Mac too. (One test only
   does anything on Windows.)

2. **Does it see the printer?**

   ```sh
   dotnet run --project src/EventPrint.App -- --check
   ```

   The DX400 should be in the list. If the list is empty, `lpstat -e` is the command behind it: run it by hand.

3. **Does it read the paper sizes?**

   ```sh
   dotnet run --project src/EventPrint.App -- --check "PRINTER_NAME"
   ```

   There should be a line per size, with borderless ones marked. If there are none: the sizes come from
   `/etc/cups/ppd/PRINTER_NAME.ppd`, read by `src/EventPrint.Core/Ppd.cs`. Open that file and compare its
   `*PageSize`, `*PaperDimension` and `*ImageableArea` lines with what `Ppd.cs` expects. `lpoptions -p
   PRINTER_NAME -l` shows the same choices as macOS sees them. When the real file is known, replace the made-up
   sample in `CoreTests.ThePrintersPaperListIsReadFromItsDescription` with lines copied from it.

4. **Does a page come out right?** This uses paper.

   ```sh
   dotnet run --project src/EventPrint.App -- --print some-photo.jpg --printer "PRINTER_NAME" --paper "PAPER_NAME"
   ```

   Check, against the photo: the right size; ink to every edge (borderless); the right way round; nothing
   scaled, cropped twice or shifted; colour believable. Add `--copies 2` and check two come out.

5. Open the window (`./run.sh`), point it at a folder, drop a JPEG into that folder and press Print.

## What is most likely to need changing

In rough order of likelihood:

- **The paper names.** The made-up sample uses names like `4x6.NMgn`; the real driver's will differ, and
  borderless may be a separate option rather than part of the size name. If so, add that option in `Send`
  (it already passes `extraOptions` from `settings.json` as `-o Name=Value`, which is a quick way to try one).
- **Scaling.** The file is a one-page PDF exactly the size of the paper. If the print comes out scaled or with
  margins, try `"sendAs": "jpeg"` in `~/.config/EventPrint/settings.json`, or options such as
  `-o fit-to-page` / `-o scaling=100`.
- **Which way round.** The page is made to the width and height the driver reports for the size. If prints come
  out sideways, the driver wants the other orientation for that size: compare with what `--check` reports.
- **Colour.** The PDF's picture is plain RGB with no colour profile attached. If colour is off, that is the
  first thing to look at (attach sRGB, or let the driver manage colour).
- **Roll width.** The driver may refuse a size that does not match the roll loaded. The app does not know which
  roll is in the machine; the person picks the paper to match it.

If `lp` turns out to be the wrong tool for this driver altogether, a replacement printing part can use
whatever does work on macOS (for example the system's own print APIs), as long as it still goes through the
print queue and meets `IPrintSystem`.

## When it works

Update the "not yet run on a Mac" notes in `CupsPrintSystem.cs`, `README.md` and `CLAUDE.md` to say what was
proven, on which macOS version and driver version, and commit.

## The Mac's part of the Settings page

The app has a Settings window (the Settings key, top right). Its first section, **Printer setup**, is not
written in the window: each system's printing part supplies it, through `IPrinterSetup`
(`src/EventPrint.Core/IPrinterSetup.cs`, three members):

- `Describe(queue)`: a paragraph, in plain words, saying how the printer is set up and what to do if prints
  come out wrong.
- `Actions(queue)`: a list of things that can be done, each shown as a key. Pressing one runs its code and
  shows the text it returns underneath.
- `UsesExtraOptions`: whether the "Extra printer options" box is shown.

On Windows this section has one key, **Driver settings…**, which opens the DX400 driver's own window; that is
the only place borderless can be switched on there (`WindowsPrintSystem`, `DriverSettings`).

On the Mac, `CupsPrintSystem` has a **starting point that has never been run**: a paragraph, the Extra
printer options box (each line goes to `lp` as `-o Name=Value`), and one key, **Show this printer's
options**, which shows `lpoptions -p PRINTER -l`.

### Building the Mac one out

Do this once the DX400 is connected and `--check "PRINTER"` lists its paper, because what belongs here
depends on what the Mac driver actually offers. Everything below is changes to `CupsPrintSystem` only; the
Settings window needs none.

1. Run `lpoptions -p PRINTER -l` and read it. Each line is `Name/Label: value *chosen value ...`. Find the
   ones a person at an event would care about: usually the paper type (glossy, lustre, matte), the quality,
   and anything about borderless or colour.
2. Make `Describe` say, for this printer, what is set now (parse the starred values) and whether borderless
   is on. If borderless turns out to be an option rather than part of the paper size's name, say so there
   and send it in `Send`.
3. Add an action for each choice worth having on screen. An action can be as small as "Paper type: Lustre"
   that writes `MediaType=Lustre` into the saved extra options, or "Print a test page" that sends a built-in
   test picture after asking. For a choice with several values, one action per value is fine (they wrap).
   Changing a setting for good can also be done with `lpoptions -p PRINTER -o Name=Value`, which macOS
   remembers for that user; then nothing needs passing at print time.
4. If a value should be remembered by the app instead, keep it in `Settings.ExtraOptions` (already saved in
   `settings.json` and passed to `Send`).
5. Add a test beside `SettingsPageTests` that feeds your parsing a copy of the real `lpoptions` output.

Keep it short. The person using it is at an event; three clear keys beat a full driver panel. macOS's own
print dialog is not reachable from `lp`, so do not try to open it; if it turns out a setting can only be
changed there, say so in `Describe` and tell the person where to click.
