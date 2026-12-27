Google Voices for SAPI 5

Installation
1. Run GoogleSapi-Setup and confirm the Windows request for administrator rights. The installer is not signed,
   so Windows may warn about an unknown publisher.
2. At the end the voice manager opens. If there are no voices yet, find a package and press "Download package".
   Packages already downloaded by the NVDA add-on googleTtsForNvda are taken from the disk. The rest come
   from dl.google.com. Escape cancels a download.
3. At the top of the window choose the main voice, then press "Use this voice".
4. Restart NVDA, press NVDA+Ctrl+S, choose "Microsoft Speech API version 5", and in the speech settings
   choose the voice "Google TTS". It has the same name in other programs.

Changing the voice
Open the manager from the Start menu, choose the main voice, press "Use this voice".
All programs use it from the next phrase, without a restart. The choice is shared by the whole computer.
After changing the language restart NVDA: it learns the language of a voice only when it starts.

Automatic language switching
Check "Automatically switch languages". Each alphabet is then read by its own voice, for example Cyrillic by
a Russian one, Hebrew letters by a Hebrew one, Latin by an English one. The "Auto-switch list" shows them.
To add or replace a voice there, press "Add or change voice" and pick a language and a voice in the menu.
The list can be changed while switching is off and is kept.
Languages with the same letters, such as English and French, cannot be told apart: one voice per alphabet.
Numbers and signs such as % or @ are read by the main voice. Commas and full stops only shape the melody of a phrase,
so they stay with it. Digits inside a word, as in MP3, are read together with the word.
Each extra language takes about 260 MB of memory and releases it after 10 minutes without use.
Do not combine this with other automatic switching, for example in NVDA or the autoTTS add-on.

Packages
"Delete package" removes a package from the disk. If Google TTS was using a voice from it, it changes to another
downloaded voice. Natural packages work only together with the standard package of the same language, which is
downloaded automatically.

Updates
The manager looks for a new version when it opens. "Check for updates" downloads and installs it.

Interface language
Russian, English and Hebrew. The field is near the bottom of the window.

Removing
Windows Settings, Apps, "Google Voices for SAPI 5". Switch NVDA to another synthesizer first.

How it works
Chrome is not needed. All programs share one background process, node.exe. It starts by itself and closes
10 minutes after the last speaking program. The internet is needed only for new voices and updates.

The engine comes from Chromium under the BSD license, see the licenses folder. The voices belong to Google, they are
not included and are downloaded from its server. The program is not affiliated with Google.
