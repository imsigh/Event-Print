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
- **Top right**: **Watching** (lit while new photos appear by themselves), **Refresh** (look in the
  folder now), **Add photo** (bring one in from anywhere, to print or reprint), and **Settings**.

Two things are done in their own window, so the main one stays simple: **Adjust** (beside
Branding) places the logo, and **Crop** (beside Copies) chooses which part of a photo prints.

![The Event Print window, with made-up test pictures](docs/window.png)

Event Print is separate from Just Print, the lab's own printing app. It shares no code and no
settings with it.

## Picking this up (for a person, or for Claude)

**Status, 2026-12-02:** everything except Mac printing is done. It prints on Windows (a
borderless print is the last thing to confirm there). The Mac version builds and passes all its
tests on a Mac at GitHub, but has never been near a printer, and nobody has looked at its windows
on a Mac screen. Getting it printing from the MacBook is the one job left.

### The short way: one message to Claude Code on the Mac

Open Claude Code on the MacBook (in any folder) and paste this:

> Clone https://github.com/imsigh/Event-Print, read its CLAUDE.md, and get it printing from this
> Mac. Do everything you can yourself, tell me only what needs my hands, and ask me before
> anything that uses paper.

That is all there is to type. Claude clones the repository, runs `./setup-mac.sh` (which installs
what is missing, builds, tests and lists the printers), and works through the Mac printing part.

### What still needs a person's hands

Only these, and Claude will say when it is time for each:

1. Install Fujifilm's macOS driver for the DX400 (it is an installer from Fujifilm's
   photofinishing downloads page; it asks for the Mac's password).
2. Plug the printer in by USB, switch it on, and add it in System Settings → Printers & Scanners.
3. Say yes when Claude asks to make a test print, and look at the print that comes out.

### Where the detail is

- [`CLAUDE.md`](CLAUDE.md) is the briefing: what this is, where it stands, the job, the rules.
  Claude Code reads it by itself.
- [`docs/PORTING-MAC.md`](docs/PORTING-MAC.md) is the step-by-step for the Mac printing part.
- The **Actions** tab on GitHub builds and tests the Mac version on every push and keeps the
  built app as a download (`Event-Print-mac`).

## What it does to a photo

- **Every print is horizontal.** A photo shot upright is cropped to a horizontal print.
- Crops to fill the paper (no white edges, nothing squashed), from the middle of the photo unless
  told otherwise. **Crop** opens the photo in its own window, the way a photo editor does it: the
  whole photo, with a box over the part that prints, a grid of thirds inside it, and the rest
  dimmed. Drag inside the box to move it; drag a corner spot to make it bigger or smaller (the
  mouse wheel does that too). The box keeps the shape of the print (2:3 on 4x6 paper) and cannot
  leave the photo. The choice is remembered for that photo, and the logo stays where it was put.
- Turns it whichever way the printer holds the paper.
- Lays the branding over the top, if one is chosen. It is a PNG, chosen once by whoever sets up
  the event, and it goes on every print; it is not something the customer picks. Choosing one
  opens the **Place the logo** window straight away, and **Adjust** opens it again later: press or
  drag anywhere on the print and the logo goes there; − and + change its size; Reset puts it back.
  Where it was put is remembered. There are two kinds, told apart by shape:
  - **A logo** (any shape that is not the shape of the print) sits on top of the photo. It starts
    in the bottom right corner.
  - **A frame** (a PNG the shape of the print, see-through wherever the photo should show: a band
    along the bottom, or a border all round) covers the whole sheet, and the photo is fitted into
    the see-through part, so a band along the bottom does not cover the bottom of the photo. Made
    smaller or moved in the Adjust window, it becomes a logo.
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
   - on any other PC, open **Settings → Driver settings…** in the app once, set borderless and the
     paper type in the window that opens, and press OK.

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

The short way is the one message to Claude Code near the top of this page. By hand, it is:

1. **Install the printer's Mac driver** from Fujifilm (the DX400 "macOS Driver" on Fujifilm's
   photofinishing downloads page), connect the printer by USB, and add it in
   System Settings → Printers & Scanners. Print something from Preview first, so you know the Mac
   and the printer are talking before this app is involved.
2. **Get this folder onto the Mac** (clone the repository, or copy the folder).
3. In Terminal, in this folder, run the setup script. It installs .NET 8 if it is missing (no
   password needed), builds, tests, lists the printers, and says what is left:

   ```sh
   ./setup-mac.sh
   ```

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

   If the Mac says a script "cannot be executed", run `chmod +x setup-mac.sh run.sh make-app.sh`
   once.

## At the event

1. Start the camera software (Capture One, Lightroom, EOS Utility, Imaging Edge, Image Capture: any
   of them) and note the folder it saves into.
2. Open Event Print. **Photos come from** → that folder. Pick the **Printer** and the **Paper** to
   match the roll in the machine. Choose the branding PNG under **Branding**.
3. Take a shot, check it on screen, and print one.
4. From then on: shoot, look, Print.

The app does not know which roll is loaded or how much paper is left. A paper size that does not
match the roll is the printer's to refuse.

## Settings

The **Settings** key (top right) opens the things that are set once and rarely touched:

- **Printer setup**: different on each system. On Windows, **Driver settings…** opens the printer
  driver's own window, which is the only place borderless can be switched on. On a Mac, it shows
  what the printer offers and takes extra options to send with every print.
- **Practice**: for a rehearsal. While on, Print makes the print file and saves it; nothing goes
  to the printer.
- **Where this app keeps its files**, with a key to open the folder.

Two more live only in `settings.json` in that folder: `"dpi"` (dots per inch the page is made at,
300) and `"sendAs"` (`"pdf"` or `"jpeg"`, to override the kind of file the printing part asks for).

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
