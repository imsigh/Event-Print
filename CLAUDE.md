# Event Print — project guide for Claude Code

A deliberately small app (.NET 8, Avalonia, C#) for printing photos at events from a laptop
tethered to a camera, onto the Fuji Frontier DX400W over USB. Read `README.md` first: it says what
the app does and what has not been proven. **If you are on a Mac and the job is to get printing
working there, read `docs/PORTING-MAC.md` next.**

It is **separate from Just Print** (the lab's Windows printing app, another repository). Nothing
is shared; do not add a dependency on it.

## Keep it simple

It does three things: takes photos from a folder, lays the branding PNG over them, and sends them
to the printer in the quantity asked. One window, one Print button. Before adding anything, ask
whether the person at the event, with a queue of children, needs it. Settings that are rarely
touched belong in `settings.json`, not on screen.

## How it is put together

Everything is shared between Mac and Windows except the **printing part**, which sits behind one
interface, `src/EventPrint.Core/IPrintSystem.cs`:

- `src/EventPrint.Printing.Mac/CupsPrintSystem.cs`
- `src/EventPrint.Printing.Windows/WindowsPrintSystem.cs`
- `src/EventPrint.App/Platform.cs` picks one.

Change printing on one system by changing its class only. Do not test for the operating system
anywhere else.

## Rules

- **USB only, no internet at the event.** Print through the computer's own print queue. Nothing
  may need a network.
- The camera's folder is **read-only**: never move, rename or delete anything in it.
- The preview and the print come from the same code (`PageComposer.View`). Do not add a second
  way of drawing the photo.
- Tests use made-up pictures (`Scratch.Photo`). Never commit a real photo: these are pictures of
  other people's children.
- No test or script sends anything to a real printer. `--print` without `--practice` uses paper:
  run it only when a person has asked for a print.
- Any change to the window gets looked at: run `dotnet test` and open the pictures it saves in the
  temp folder `eventprint-shots`.
- Asking a printer driver questions can hang or crash a program when the printer is unreachable.
  Only the picked printer is asked, off the main thread, with a time limit; keep it that way.
- Describe changes to the people who use it in their terms (photos, paper, printer), not code terms.

## Build and test

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
```

On a Mac: `./run.sh` to run, `./make-app.sh` to build `build/Event Print.app`.

## What is and is not known (2026-12-01)

- Built and tested on the lab's Windows PC. There, the Windows printing part lists the printers
  and reads the DX400 driver's paper sizes (each by the driver's own number, e.g. 670 =
  "6 x 4 in"). **Sending a print on Windows has not been tried**: that code has only been run
  against stand-ins and a printer that does not exist.
- On Windows, borderless lives in the driver's own saved settings (Printing preferences) and
  cannot be set from a program; the app prints with whatever is saved there.
- That PC lists the DX400 twice: `FUJIFILM DX400` (USB) and `FUJIFILM9AF0BE (DX400)` (a network
  copy). The app picks neither by itself when there are two.
- **Nothing has run on a Mac**: not `CupsPrintSystem`, not `run.sh`, not `make-app.sh`. The DX400's
  Mac driver has not been seen; the PPD test uses a made-up file in the usual Epson shape.

## The look

The window follows Just Print's look (2026-12-01, asked for by Chris): one soft grey sheet
(`#E8EAEE`), things you press standing up out of it (class `key`), things you read or choose from
let down into it (class `well`), photos as white paper with a hairline, ink `#1B1C20`, and Focal
Point orange `#F0641E` only in the mark, the lamps and the word Print. Photos scroll, so their
tiles are flat. All of it is styles at the top of `MainWindow.axaml`; there is no shared theme
file with Just Print.

Print sends the photo on screen and nothing else: there is no "print every new photo" (Chris, 2026-12-01). The Print button always says Print. There is no Practice switch on screen (Chris, 2026-12-01: it read as clutter). A rehearsal without paper is `"practice": true` in `settings.json`, or `--print ... --practice` from the command line.
