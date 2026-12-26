# SAPI 5 with the language chosen first and only that language's voices after it.
# Everything else is NVDA's own SAPI 5 driver.
from collections import OrderedDict

import languageHandler
import speech
import wx
from autoSettingsUtils.driverSetting import DriverSetting
from logHandler import log
from synthDriverHandler import VoiceInfo, changeVoice
from synthDrivers import sapi5


def _languageSetting():
	# NVDA's own label, so it is translated into every language of NVDA. The id is ours:
	# "language" already means something else in synth drivers.
	standard = sapi5.SynthDriver.LanguageSetting()
	return DriverSetting(
		"voicelanguage",
		standard.displayNameWithAccelerator,
		availableInSettingsRing=True,
		displayName=standard.displayName,
		useConfig=False,  # it always follows from the voice, which is saved
	)


def _openVoicePanels():
	from gui.settingsDialogs import VoiceSettingsPanel

	windows = list(wx.GetTopLevelWindows())
	while windows:
		window = windows.pop()
		if isinstance(window, VoiceSettingsPanel):
			yield window
		else:
			windows.extend(window.GetChildren())


class SynthDriver(sapi5.SynthDriver):
	name = "sapi5ByLanguage"
	description = (
		"SAPI 5: сначала язык, потом голос"
		if languageHandler.getLanguage().startswith("ru")
		else "SAPI 5: language first, then voice"
	)
	supportedSettings = (_languageSetting(),) + tuple(sapi5.SynthDriver.supportedSettings)

	def _allVoices(self):
		return super()._get_availableVoices()

	def _getAvailableVoices(self):
		voices = super()._getAvailableVoices()
		return OrderedDict(sorted(voices.items(), key=lambda item: item[1].displayName.lower()))

	def _get_availableVoices(self):
		language = self.voicelanguage
		return OrderedDict((id, v) for id, v in self._allVoices().items() if (v.language or "") == language)

	def _get_availableLanguages(self):
		# NVDA asks this to decide whether a text can be read, so it must know about all of them.
		return {v.language for v in self._allVoices().values()}

	def _get_availableVoicelanguages(self):
		languages = {v.language or "" for v in self._allVoices().values()}
		named = [(languageHandler.getLanguageDescription(x) or x or "?", x) for x in languages]
		return OrderedDict((x, VoiceInfo(x, name, x)) for name, x in sorted(named, key=lambda n: n[0].lower()))

	def _get_voicelanguage(self):
		voice = self._allVoices().get(self.voice)
		return (voice.language or "") if voice else ""

	def _set_voicelanguage(self, language):
		if language == self.voicelanguage:
			return
		voices = [id for id, v in self._allVoices().items() if (v.language or "") == language]
		if not voices:
			return
		# Come back to the voice used last in this language.
		last = getattr(self, "_lastVoices", {}).get(language)
		speech.cancelSpeech()
		changeVoice(self, last if last in voices else voices[0])
		panels = list(_openVoicePanels())
		for panel in panels:
			self._refresh(panel)
		if not panels:
			# Changed with the settings ring. In the dialog, OK saves and Cancel restores.
			self.saveSettings()

	def _refresh(self, panel):
		# NVDA fills the list of voices once and does not expect it to change.
		try:
			voices = list(self.availableVoices.values())
			panel._voices = voices
			panel.voiceList.Set([v.displayName for v in voices])
			panel.voiceList.SetSelection([v.id for v in voices].index(self.voice))
		except Exception:
			log.error("Could not refresh the list of voices", exc_info=True)

	def _set_voice(self, value):
		super()._set_voice(value)
		if not hasattr(self, "_lastVoices"):
			self._lastVoices = {}
		self._lastVoices[self.voicelanguage] = self.voice
