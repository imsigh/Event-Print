# Event Print — project guide for Claude Code

A deliberately small app (.NET 8, Avalonia, C#) for printing photos at events from a MacBook
tethered to a camera, onto the Fuji Frontier DX400W. Read `README.md` first: it says what the app
does and what has not been proven.

It is **separate from Just Print** (the lab's Windows printing app, another repository). Nothing
is shared; do not add a dependency on it.

## Keep it simple

One window, one Print button. Before adding anything, ask whether the person at the event, with a
queue of children, needs it. Settings that are rarely touched belong in `settings.json`, not on
screen.

## Rules

- The camera's folder is **read-only**: never move, rename or delete anything in it.
- The preview and the print come from the same code (`PageComposer.View`). Do not add a second
  way of drawing the photo.
- Tests use made-up pictures (`Scratch.Photo`). Never commit a real photo: these are pictures of
  other people's children.
- Any change to the window gets looked at: run `dotnet test` and open the pictures it saves in the
  temp folder `eventprint-shots`.
- Describe changes to the people who use it in their terms (photos, paper, printer), not code terms.

## Build and test

```sh
dotnet build EventPrint.sln
dotnet test EventPrint.sln
```

On a Mac: `./run.sh` to run, `./make-app.sh` to build `build/Event Print.app`.

## What is and is not known (2026-12-01)

- Built and tested on Windows, where the app can only practise (it writes the print file and
  sends nothing). **No print has been made from a Mac.**
- The Mac side (`CupsPrintSystem`: `lpstat`, the PPD in `/etc/cups/ppd`, `lp -o PageSize=...`) is
  written from how macOS printing works in general. The DX400's Mac driver has not been seen: its
  paper names, whether it takes a PDF at exact size, and its colour are all unverified. The PPD
  test uses a made-up file in the usual Epson shape.
- `make-app.sh` and `run.sh` have not been run on a Mac.
