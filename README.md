# SAPI Link for Google TTS

**An independent, unofficial program. It is not made, endorsed or supported by Google.** The speech engine and the voices belong to Google and are downloaded from its servers. Until 1.14 the program was called "Google Voices for SAPI 5".

Google voices in NVDA, Balabolka and any other SAPI 5 program, 64- and 32-bit. Works offline and without Chrome.

Programs see one voice, "Google TTS". Its language and voice are chosen in the manager, which also downloads and deletes voice packages, looks for new versions of the program, the engine and the voices every day, keeps a pronunciation dictionary for all programs, and can give every alphabet its own voice.

Instructions: [English](docs/README.en.txt), [русский](docs/README.ru.txt), [עברית](docs/README.he.txt). The installer is on the [releases page](https://github.com/ilyaru91/google-sapi/releases/latest). It is not signed, so Windows may warn about an unknown publisher.

## Help

Questions, problems and wishes: open an [issue](https://github.com/ilyaru91/google-sapi/issues), in English, Russian or Hebrew.

## Layout

| Folder | Contents |
|---|---|
| `src/server` | The shared background process (Node.js): Google's WASM engine, queue, interruption, division of text by language, pronunciation dictionary; `check.js` tries a downloaded package or engine before it is installed |
| `src/sapi` | The SAPI 5 engine (C#) that programs load. Talks to the background process through a named pipe |
| `src/manager` | Voice and package manager, dictionary, updates of the program and the voices, registration (C#, WinForms). `Window.cs` and one `...Page.cs` per tab; texts are in `Texts.cs` |
| `src/setup` | Installer (Inno Setup) |
| `dev` | Tests and measurements |

## Building

Needs Git Bash, Inno Setup 6 and the C# compiler that is part of Windows. Files of others are not in the repository:

- `vendor/node/node.exe` and `vendor/node/LICENSE`: Node.js for Windows x64 (26.15.1 is used);
- `devdata/engine`: Google WASM TTS engine 20260917.1, for example from the NVDA add-on googleTtsForNvda. Only `voices.json` and its notice go into the installer, the rest is for the tests;
- `devdata/voices`: optional `.zvoice` packages.

Then run `./build.sh`. The program appears in `out/app`, the installer in `out/release`. `./build.sh test` also builds what `dev/setup-test.ps1` needs.

To publish a tested version: [Actions, Publish](https://github.com/ilyaru91/google-sapi/actions/workflows/publish.yml), "Run workflow". It takes the installer that the last run on `claude/windows-build` has made and tested.

A release needs the tag `v` + the `VERSION` in `build.sh` and the file `GoogleSapi-Setup-<version>.exe`: the updater looks for exactly these. `GoogleSapi-<version>.zip` is only for the updater of version 1.3.

## Rights

- The speech engine is a component of Chrome published by Google. Its JavaScript bindings are BSD 3-Clause in the Chromium sources; no licence is stated there for `bindings_main.wasm`. So the engine is neither in this repository nor in the installer (since 1.14): the manager downloads it from Google's server.
- Languages with the same letters are told apart by [ELD](https://github.com/nitotm/efficient-language-detector-js), Apache 2.0, in `src/server/eld`. The installer puts the text into `licenses`.
- `voices.json`, the list of voices, was prepared by the developers of the NVDA add-on Google TTS For NVDA; see `VOICE_CATALOG_NOTICE.txt` in the `engine` folder.
- The voices belong to Google. They are not in this repository or in the installer: the manager downloads them from Google's server.
- Not affiliated with Google.
