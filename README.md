# Event Print

Print photos at an event, as they are taken. A camera tethered to a MacBook saves each photo into a
folder; Event Print shows the newest one, and one press of **Print** sends it to the printer at the
size of the paper. Built for Santa photos on the Fuji Frontier DX400W at Focal Point Photography.

It is one window:

- **Along the top**, set once at the start: the folder photos come from, the printer, the paper,
  and an optional frame laid over every photo.
- **Down the right**: every photo taken, newest at the top, with how many of each have printed.
- **In the middle**: the picked photo exactly as it will print, the number of copies, and Print
  (the Return key presses it).

Two switches: **Practice** makes the print file without using paper, for a rehearsal; **Print every
new photo as it arrives** sends each new shot without anyone pressing anything.

Event Print is separate from Just Print, the lab's own printing app. It shares no code and no
settings with it.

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

## Setting up the MacBook (once)

1. **Install the printer's Mac driver** from Fujifilm (the DX400 "macOS Driver" on Fujifilm's
   photofinishing downloads page), connect the printer, and add it in
   System Settings → Printers & Scanners. Print something from Preview first, so you know the Mac
   and the printer are talking before this app is involved.
2. **Install the .NET 8 SDK** for macOS: <https://dotnet.microsoft.com/download/dotnet/8.0>
   (Arm64 for an Apple-silicon Mac, x64 for an Intel one).
3. **Get this folder onto the Mac** (clone the repository, or copy the folder).
4. In Terminal, in this folder:

   ```sh
   ./run.sh
   ```

   or build a double-clickable app once, and use that from then on:

   ```sh
   ./make-app.sh
   open "build/Event Print.app"
   ```

   If the Mac says a script "cannot be executed", run `chmod +x run.sh make-app.sh` once.

## At the event

1. Start the camera software (Capture One, Lightroom, EOS Utility, Imaging Edge, Image Capture: any
   of them) and note the folder it saves into.
2. Open Event Print. **Photos come from** → that folder. Pick the **Printer** and the **Paper**
   (choose a *borderless* size that matches the roll in the machine).
3. Tick **Practice**, take a shot, press Print, and check the saved file looks right. Untick it and
   print one for real.
4. From then on: shoot, look, Print.

## Not proven yet

Everything was built and tested on a Windows PC, where the app can only practise. **Nothing has
been printed from a Mac yet.** Before relying on it at an event, check on the MacBook with the
printer attached:

- the printer appears in the Printer list and its paper sizes appear in the Paper list;
- a print comes out the right size, borderless, and the right way round;
- the colour looks right.

If something is off, two settings in `settings.json` (in `~/.config/EventPrint/`) can help without
changing any code:

- `"sendAs": "jpeg"` hands the printer a JPEG instead of a PDF;
- `"extraOptions": ["Name=Value"]` adds driver options to every print. To see what a printer
  offers: `lpoptions -p PRINTER_NAME -l` in Terminal.

## For whoever changes it

| Path | What |
|---|---|
| `src/EventPrint.Core` | No window. The folder watch, cropping and framing, the print file, the Mac printing commands, settings. |
| `src/EventPrint.App` | The window (Avalonia, which runs on Mac and Windows). `MainWindow.axaml` is the layout, `MainWindow.axaml.cs` what the buttons do. |
| `src/EventPrint.Tests` | Tests. They also save pictures of the window to the temp folder `eventprint-shots`. |

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
dotnet run --project src/EventPrint.App -- --data /some/scratch/folder   # try it without touching real settings
```

Printing goes through macOS's own printing system: `lpstat -e` lists the printers, the printer's
description in `/etc/cups/ppd/` lists its paper, and `lp` sends the file
(`src/EventPrint.Core/PrintSystem.cs`). On Windows there is no printing, only practice.
