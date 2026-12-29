SAPI Link for Google TTS

Installation
1. Run GoogleSapi-Setup and confirm the Windows request for administrator rights. The installer is not signed,
   so Windows may warn about an unknown publisher.
2. At the end the voice manager opens and offers to download Google's speech engine, 24 MB. It is needed once, is not part
   of the installer and comes from dl.google.com. If you refuse, it is offered again before a voice is downloaded.
3. If there are no voices yet, it opens on the "Download voices"
   tab: find a package and press "Download package". Ctrl+Tab moves between tabs.
   Packages already downloaded by the NVDA add-on googleTtsForNvda are taken from the disk. The rest come
   from dl.google.com. Escape cancels a download.
4. On the "Voice" tab choose a language and a voice, then press "Use as main voice".
5. Restart NVDA, press NVDA+Ctrl+S, choose "Microsoft Speech API version 5", and in the speech settings
   choose the voice "Google TTS". It has the same name in other programs.

Changing the voice
Open the manager from the Start menu, choose a language and a voice, press "Use as main voice".
All programs use it from the next phrase, without a restart. The choice is shared by the whole computer.
Each voice has its own rate: move the slider under the voice, 50 is normal. It is added to the rate set in NVDA.
After changing the language restart NVDA: it learns the language of a voice only when it starts.

Automatic language switching
Check "Automatically switch languages". Each alphabet is then read by its own voice, for example Cyrillic by
a Russian one, Hebrew letters by a Hebrew one, Latin by an English one. The "Language" field tells what each language is used for.
To choose the voice for Hebrew letters, choose Hebrew, then a voice, and press "Use for Hebrew letters". Other alphabets
work the same way. If the voice is already in use, the same button removes it. Choices are kept while switching is off.
One alphabet can have voices of several languages, for example English and French for Latin letters, Russian and Ukrainian
for Cyrillic: add them to switching one after another. The words of the sentence then show the language. If it is not clear, as in
the single word "Menu", the main voice reads, or the one chosen with "Unclear language is read by this voice".
Sentences of four words and more are almost always told apart, single words less often. Very close languages are confused more often.
For some languages, such as Hindi and Marathi, this does not work: a new voice replaces the previous one.
Numbers and signs such as % or @ are read by the main voice. To give them to another voice, choose it and
check "Read numbers and signs with this voice". Commas and full stops only shape the melody of a phrase,
so they stay with it. Digits inside a word, as in MP3, are read together with the word.
Each extra language takes about 260 MB of memory and releases it after 10 minutes without use.
Do not combine this with other automatic switching, for example in NVDA or the autoTTS add-on.

Pronunciation dictionary
The "Dictionary" tab says how to read a word or a phrase. There is one dictionary for all programs and all voices,
and it counts from the next phrase. If "Read as" is empty, the word is not read.
"Stress on the letter before the cursor" puts a stress mark, for example замо́к. The Russian voices understand it, standard and Natural.
"Export dictionary" saves it to a file, for example for another computer. "Import dictionary" adds the entries of such
a file. Words you already have are not changed.
NVDA applies its own dictionaries first, so this one gets the text already changed by them.
The dictionary is in C:\ProgramData\GoogleSapi\dictionary.json and stays after the program is removed.

Downloading voices
On this tab packages are found, downloaded, updated and deleted. The newest version that works with the engine is downloaded.
"Delete package" removes a package from the disk. If Google TTS was using a voice from it, it changes to another
downloaded voice. Natural packages work only together with the standard package of the same language, which is
downloaded automatically.

Updates
Once a day, and when the manager opens, the program looks for four things: its own new version, a new speech engine of Google, new versions of the
downloaded voices, and new voices for the downloaded languages. If there is something, a window with a question opens,
only once for the same thing. Nothing is installed by itself: answer "Yes", or press "Check for updates"
on the "Updates and language" tab. The daily check can be turned off there.
"Version information" shows the versions of the program, the engine and each downloaded voice package.
Each voice is first downloaded and tried. If a new version does not work with our engine, the previous one stays.
A new engine is first tried with all downloaded voices. If any of them does not speak or becomes slower, the previous
engine stays. The previous engine is kept: if the new one does not start, it speaks instead.
New versions are found for all languages. Google gives a list of entirely new voices only for the languages of Chrome,
without Russian and Hebrew: new voices for these appear if Google adds them to a package you already have.

Interface language
Russian, English and Hebrew, on the "Updates and language" tab.

Removing
Windows Settings, Apps, "SAPI Link for Google TTS". Switch NVDA to another synthesizer first.

How it works
Chrome is not needed. All programs share one background process, node.exe. It starts by itself and closes
10 minutes after the last speaking program. The internet is needed only for the engine, new voices and updates.

The speech engine and the voices belong to Google. They are not in the installer, the program downloads them from Google's server.
Languages are told apart by the ELD library, Apache 2.0. See the licenses folder. The program is not affiliated with Google.
