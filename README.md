# Event Print

Print photos at an event, as they are taken. A camera tethered to a laptop saves each photo into a
folder; Event Print shows the newest one, and one press of **Print** sends it to the printer at the
size of the paper. Built for Santa photos on the Fuji Frontier DX400W at Focal Point Photography.

It does three things: takes photos from a folder, lays the branding over them, and sends them to
the printer in the quantity asked.

It is one window:

- **Along the top**, set once at the start: the folder photos come from, the printer, the paper,
  and the branding laid over every photo.
- **Down the right**: every photo taken, newest at the top, with how many of each have printed.
- **In the middle**: the picked photo exactly as it will print, the number of copies, and Print
  (the Return key presses it).

![The Event Print window, with made-up test pictures](docs/window.png)

Event Print is separate from Just Print, the lab's own printing app. It shares no code and no
settings with it.

## Picking this up (for a person, or for Claude)

**Status, 2026-12-01:** the app is built and tested on Windows and prints there (borderless is the
last thing being checked). The Mac printing part has never been run on a Mac. Getting it printing
from the MacBook is the job that is left.

- [`CLAUDE.md`](CLAUDE.md) is the briefing: what this is, where it stands, the job, the rules.
  Claude Code reads it by itself when it is started in this folder.
- [`docs/PORTING-MAC.md`](docs/PORTING-MAC.md) is the step-by-step for the Mac.

To hand it to Claude Code on the Mac:

```sh
git clone https://github.com/imsigh/Event-Print.git
cd Event-Print
claude
```

and then say:

> Read CLAUDE.md and docs/PORTING-MAC.md, then get this printing from this Mac. The DX400 is
> connected by USB. Ask me before anything that uses paper.

To any other Claude, give it the link to this repository and the same sentence.

## What it does to a photo

- Crops from the centre to fill the paper (no white edges, nothing squashed).
- Turns it whichever way the printer holds the paper.
- Lays the branding over the top, if a frame is chosen. A frame is a PNG the shape of the print,
  see-through wherever the photo should show: a band along the bottom with the logo, or a border all
  round. It is chosen once by whoever sets up the event and goes on every print; it is not something
  the customer picks. The photo is centred in the see-through part, so a band along the bottom does
  not cover the bottom of the photo. **With a frame, the frame decides which way round the print
  is**: a landscape frame makes landscape prints, and a portrait photo is cropped to fit it.
- The camera's folder is only ever read. Nothing in it is moved, renamed or deleted.

Photos must be JPEG (or PNG). A camera set to RAW + JPEG is fine; RAW files are ignored.

## It works over USB, with no internet

Event Print hands each print to the computer's own printer queue, exactly as any other program
does, so a printer on a USB cable is all it needs. It never uses a network. The only things that
need the internet are the one-off installs below, so do them before the event.

## Mac and Windows

The app is the same on both except for one swappable piece, the **printing part**:

| Printing part | State |
|---|---|
| Windows (`src/EventPrint.Printing.Windows`) | Prints on the lab PC. The first prints had a white border; borderless now comes from saved driver settings, which has not been tried on paper yet. |
| Mac (`src/EventPrint.Printing.Mac`) | Written, **never run on a Mac**. `docs/PORTING-MAC.md` is the step-by-step for proving it. |

### Trying it on Windows

1. **Borderless.** A program cannot switch the DX400 to borderless; only its driver can. So Event
   Print prints with a saved copy of the driver's settings:
   - on a PC that also has Just Print set up for the printer, it copies Just Print's saved
     settings by itself the first time, and there is nothing to do;
   - on any other PC, run this once, set borderless and the paper type in the window that opens,
     and press OK:

     ```powershell
     dotnet run --project src/EventPrint.App -- --driver "FUJIFILM DX400"
     ```

   After a print, the line along the bottom says which settings it went out with.
2. Run it:

   ```powershell
   dotnet run --project src/EventPrint.App
   ```

3. Pick the printer. If the DX400 is listed twice, pick the USB one (`FUJIFILM DX400`), not the
   network copy.
4. Pick the paper. The DX400 lists each size both ways round, and **the first number is the width
   across the roll**: with the 6" roll loaded, a 4x6 is "6 x 4 in"; with the 4" roll, "4 x 6 in".
5. Press Print.

### Setting up the MacBook (once)

1. **Install the printer's Mac driver** from Fujifilm (the DX400 "macOS Driver" on Fujifilm's
   photofinishing downloads page), connect the printer by USB, and add it in
   System Settings → Printers & Scanners. Print something from Preview first, so you know the Mac
   and the printer are talking before this app is involved.
2. **Install the .NET 8 SDK** for macOS: <https://dotnet.microsoft.com/download/dotnet/8.0>
   (Arm64 for an Apple-silicon Mac, x64 for an Intel one).
3. **Get this folder onto the Mac** (clone the repository, or copy the folder).
4. Follow `docs/PORTING-MAC.md` to prove printing works, then either run it from the folder:

   ```sh
   ./run.sh
   ```

   or build a double-clickable app once (it carries everything it needs, so once built it needs
   no internet):

   ```sh
   ./make-app.sh
   open "build/Event Print.app"
   ```

   If the Mac says a script "cannot be executed", run `chmod +x run.sh make-app.sh` once.

## At the event

1. Start the camera software (Capture One, Lightroom, EOS Utility, Imaging Edge, Image Capture: any
   of them) and note the folder it saves into.
2. Open Event Print. **Photos come from** → that folder. Pick the **Printer** and the **Paper** to
   match the roll in the machine. Choose the branding PNG under **Branding**.
3. Take a shot, check it on screen, and
   print one for real.
4. From then on: shoot, look, Print.

The app does not know which roll is loaded or how much paper is left. A paper size that does not
match the roll is the printer's to refuse.

## Settings that are not on screen

`settings.json` in the data folder (`%APPDATA%\EventPrint` on Windows, `~/.config/EventPrint` on a
Mac) can be edited by hand:

- `"dpi"`: dots per inch the page is made at (300).
- `"practice": true`: a rehearsal. Print makes the file and saves it; nothing goes to the printer.
- `"sendAs"`: `"pdf"` or `"jpeg"`, to override the kind of file the printing part asks for.
- `"extraOptions": ["Name=Value"]`: driver options added to every print (Mac only).

## For whoever changes it

| Path | What |
|---|---|
| `src/EventPrint.Core` | Shared, no window: the folder watch, cropping and branding, the print file, settings. `IPrintSystem.cs` is the contract a printing part meets. |
| `src/EventPrint.Printing.Mac` | The Mac printing part (`lpstat`, `lp`, the printer's PPD). |
| `src/EventPrint.Printing.Windows` | The Windows printing part (the printer's Windows driver). |
| `src/EventPrint.App` | The window (Avalonia, which runs on Mac and Windows). `MainWindow.axaml` is the layout, `MainWindow.axaml.cs` what the buttons do, `Platform.cs` picks the printing part. |
| `src/EventPrint.Tests` | Tests. They also save pictures of the window to the temp folder `eventprint-shots`. |

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
dotnet run --project src/EventPrint.App -- --data /some/scratch/folder   # try it without touching real settings
dotnet run --project src/EventPrint.App -- --check                       # the printers this computer has
dotnet run --project src/EventPrint.App -- --check "PRINTER NAME"        # and that printer's paper sizes
```

`--print PHOTO --printer "NAME" --paper "PAPER"` makes one print with no window (it uses paper);
add `--practice` to make the file and send nothing. On Windows these also write their answer to
`check.txt` in the data folder.
