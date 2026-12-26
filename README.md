# Google Voices for SAPI 5

Google voices in NVDA, Balabolka and any other SAPI 5 program, 64- and 32-bit. Works offline and without Chrome.

Programs see one voice, "Google TTS". Its language and voice are chosen in the manager, `GoogleSapi.exe`, which also installs the program, downloads and deletes voice packages, updates itself, and can give every alphabet its own voice.

Instructions: [English](docs/README.en.txt), [русский](docs/README.ru.txt), [עברית](docs/README.he.txt). Downloads are on the releases page.

## Layout

| Folder | Contents |
|---|---|
| `src/server` | The shared background process (Node.js): Google's WASM engine, queue, interruption, division of text by language |
| `src/sapi` | The SAPI 5 engine (C#) that programs load. Talks to the background process through a named pipe |
| `src/manager` | Installer, package manager and updater (C#, WinForms). Texts are in `Texts.cs` |
| `dev` | Tests and measurements |

## Building

Needs Git Bash, Python 3 and the C# compiler that is part of Windows. Files of others are not in the repository:

- `vendor/node/node.exe` and `vendor/node/LICENSE`: Node.js for Windows x64 (26.15.1 is used);
- `devdata/engine`: Google WASM TTS engine 20260917.1, for example from the NVDA add-on googleTtsForNvda;
- `devdata/voices`: optional `.zvoice` packages.

Then run `./build.sh`. The program appears in `out/app`, the archive for a release in `out/release`.

A release needs the tag `v` + the `VERSION` in `build.sh` and the archive `GoogleSapi-<version>.zip`: the updater looks for exactly these.

## Rights

The engine and the voices belong to Google. For personal use; not affiliated with Google.
