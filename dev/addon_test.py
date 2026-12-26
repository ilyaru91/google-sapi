# Runs the add-on's driver with NVDA's own settings classes and a real wx window. Only SAPI and NVDA's globals are faked.
# usage: python addon_test.py <folder with NVDA source files: baseObject.py, synthDriverHandler.py, ...>
import ast, builtins, importlib.util, os, sys, types
from collections import OrderedDict
from unittest.mock import MagicMock
import wx

src = sys.argv[1]
builtins._ = builtins.ngettext = lambda s, *a: s
builtins.pgettext = lambda c, s: s


class Fake(types.ModuleType):
	def __getattr__(self, n):
		if n.startswith("__"):
			raise AttributeError(n)
		m = MagicMock(name=n)
		setattr(self, n, m)
		return m


def fake(name, **kw):
	m = sys.modules[name] = Fake(name)
	m.__path__ = []
	m.__dict__.update(kw)
	return m


def real(name, file):
	spec = importlib.util.spec_from_file_location(name, os.path.join(src, file))
	m = sys.modules[name] = importlib.util.module_from_spec(spec)
	spec.loader.exec_module(m)
	return m


class Section(dict):
	spec = {}

	def isSet(self, k):
		return k in self

	def __setitem__(self, k, v):
		super().__setitem__(k, Section(v) if type(v) is dict else v)


class DriverBase:
	pass


log = MagicMock()
errors = []
log.error = lambda *a, **k: errors.append((a, sys.exc_info()[1]))
fake("logHandler", log=log)
conf = Section(speech=Section())
fake("config", conf=conf, confspec={"speech": {"__many__": {}}})
globalVars = fake("globalVars", settingsRing=None)
names = {"ru_RU": "Russian (Russia)", "he_IL": "Hebrew (Israel)", "en_AU": "English (Australia)", "en_US": "English (United States)"}
fake("languageHandler", getLanguage=lambda: "en", getLanguageDescription=names.get, normalizeLanguage=lambda x: x)
cancelled = []
fake("speech", cancelSpeech=lambda: cancelled.append(1))
for n in "ui scriptHandler queueHandler speechDictHandler extensionPoints winVersion synthDrivers synthDrivers.silence".split():
	fake(n)
fake("garbageHandler", TrackedObject=type("TrackedObject", (), {}))
real("baseObject", "baseObject.py")
fake("autoSettingsUtils")
fake("autoSettingsUtils.utils", UnsupportedConfigParameterError=type("U", (NotImplementedError,), {}), StringParameterInfo=type("S", (), {"__init__": lambda s, id, displayName: s.__dict__.update(id=id, displayName=displayName)}))
real("autoSettingsUtils.driverSetting", "driverSetting.py")
real("autoSettingsUtils.autoSettings", "autoSettings.py")
real("driverHandler", "driverHandler.py")
sys.path.append(src)  # synthSettingsRing and synthDriverHandler import each other
handler = real("synthDriverHandler", "synthDriverHandler.py")

IDS = [("ru1", "Google русский 1", "ru_RU"), ("ru2", "Google русский 2", "ru_RU"), ("he2", "Google עברית 2", "he_IL"), ("he1", "Google עברית 1", "he_IL"),
	("au1", "Google Australian English 1", "en_AU"), ("david", "Microsoft David", "en_US"), ("odd", "No language", None)]


class Sapi(handler.SynthDriver):
	name = "sapi5"
	description = "sapi5"
	supportedSettings = (handler.SynthDriver.VoiceSetting(), handler.SynthDriver.RateSetting(), handler.SynthDriver.RateBoostSetting())
	_v = "david"
	rateBoost = False

	def _getAvailableVoices(self):
		return OrderedDict((i, handler.VoiceInfo(i, n, l)) for i, n, l in IDS)

	def _get_voice(self):
		return self._v

	def _set_voice(self, v):
		if v in [i[0] for i in IDS]:
			self._v = v

	def speak(self, s): ...


sapi5 = types.ModuleType("synthDrivers.sapi5")
sapi5.SynthDriver = Sapi
pkg = fake("synthDrivers", sapi5=sapi5)
sys.modules["synthDrivers.sapi5"] = sapi5

# NVDA's own dialog code: the mixin and the two event handlers, unchanged.
tree = ast.parse(open(os.path.join(src, "settingsDialogs.py"), encoding="utf-8").read())
wanted = {"DriverSettingChanger", "StringDriverSettingChanger", "AutoSettingsMixin"}
tree.body = [n for n in tree.body if isinstance(n, ast.ClassDef) and n.name in wanted]


class Labeled:
	def __init__(self, parent, label, cls, **kw):
		if "minValue" in kw:
			kw = {"minValue": kw["minValue"], "maxValue": kw["maxValue"]}
		self.sizer = wx.BoxSizer(wx.VERTICAL)
		text = wx.StaticText(parent, label=label)
		self.control = cls(parent, **kw)
		self.sizer.Add(text)
		self.sizer.Add(self.control)


from abc import ABCMeta, abstractmethod
import typing, weakref
gui = fake("gui", _isDebug=lambda: False)
drv = sys.modules["autoSettingsUtils.driverSetting"]
ns = dict(wx=wx, weakref=weakref, gui=gui, log=log, ABCMeta=ABCMeta, abstractmethod=abstractmethod, Any=typing.Any, AutoSettings=object, SynthDriver=handler.SynthDriver,
	DriverSetting=drv.DriverSetting, NumericDriverSetting=drv.NumericDriverSetting, BooleanDriverSetting=drv.BooleanDriverSetting, UnsupportedConfigParameterError=NotImplementedError,
	guiHelper=types.SimpleNamespace(LabeledControlHelper=Labeled), nvdaControls=types.SimpleNamespace(EnhancedInputSlider=wx.Slider), speech=sys.modules["speech"], changeVoice=handler.changeVoice)
exec(compile(tree, "settingsDialogs.py", "exec"), ns)


class Meta(ABCMeta, type(wx.Panel)):
	pass


class VoiceSettingsPanel(ns["AutoSettingsMixin"], wx.Panel, metaclass=Meta):
	helpId = ""

	def __init__(self, parent):
		self.settingsSizer = wx.BoxSizer(wx.VERTICAL)
		super().__init__(parent)
		self.makeSettings(self.settingsSizer)

	def getSettings(self):
		return synth

	def makeSettings(self, s):
		self.updateDriverSettings()

	def bindHelpEvent(self, *a): ...


fake("gui.settingsDialogs", VoiceSettingsPanel=VoiceSettingsPanel)

spec = importlib.util.spec_from_file_location("drv", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "addon", "synthDrivers", "sapi5ByLanguage.py"))
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)

app = wx.App()
synth = mod.SynthDriver()
synth.initSettings()
checks = 0


def same(what, got, want):
	global checks
	checks += 1
	assert got == want, f"{what}: got {got!r}, want {want!r}"


def choose(panel, name, index):
	c = getattr(panel, name + "List")
	c.SetSelection(index)
	e = wx.CommandEvent(wx.wxEVT_CHOICE, c.GetId())
	e.SetInt(index)
	e.SetEventObject(c)
	c.GetEventHandler().ProcessEvent(e)


saved = lambda: conf["speech"]["sapi5ByLanguage"]["voice"]
same("first voice", (synth.voice, synth.voicelanguage, saved()), ("david", "en_US", "david"))
same("all languages known", synth.availableLanguages, {"ru_RU", "he_IL", "en_AU", "en_US", None})
same("foreign text is supported", synth.languageIsSupported("ru"), True)

frame = wx.Frame(None)
panel = VoiceSettingsPanel(frame)
order = [c for c in panel.GetChildren() if isinstance(c, (wx.Choice, wx.Slider, wx.CheckBox))]
same("language, then voice, by Tab", order[:2], [panel.voicelanguageList, panel.voiceList])
print("languages:", panel.voicelanguageList.GetStrings())
same("voices of the current language only", panel.voiceList.GetStrings(), ["Microsoft David"])
langs = [v.id for v in panel._voicelanguages]
choose(panel, "voicelanguage", langs.index("he_IL"))
same("Hebrew voices, sorted", panel.voiceList.GetStrings(), ["Google עברית 1", "Google עברית 2"])
same("Hebrew voice speaks and is selected", (synth.voice, panel.voiceList.GetSelection()), ("he1", 0))
choose(panel, "voice", 1)
same("second Hebrew voice", (synth.voice, synth.voicelanguage, panel.voicelanguageList.GetSelection()), ("he2", "he_IL", langs.index("he_IL")))
choose(panel, "voicelanguage", langs.index("ru_RU"))
same("Russian", (synth.voice, len(panel.voiceList.GetStrings())), ("ru1", 2))
choose(panel, "voicelanguage", langs.index("he_IL"))
same("returns to the last Hebrew voice", (synth.voice, panel.voiceList.GetSelection()), ("he2", 1))
choose(panel, "voicelanguage", langs.index(""))
same("voice without a language", synth.voice, "odd")
same("nothing saved before OK", saved(), "david")
choose(panel, "voicelanguage", langs.index("ru_RU"))
panel.onSave()
same("OK saves", saved(), "ru1")
choose(panel, "voicelanguage", langs.index("en_AU"))
panel.onDiscard()
same("Cancel restores", (synth.voice, synth.voicelanguage), ("ru1", "ru_RU"))
frame.Destroy()
wx.SafeYield()

ring = globalVars.settingsRing
same("ring", [s.setting.id for s in ring.settings][:2], ["voicelanguage", "voice"])
lang = ring.settings[0]
before = lang.reportValue
said = lang.decrease()
print("ring:", before, "->", said, "| voice", synth.voice)
same("ring changes the voice and saves it", (synth.voicelanguage == "ru_RU", saved()), (False, synth.voice))
synth2 = mod.SynthDriver()
synth2.initSettings()
same("after restart", (synth2.voice, synth2.voicelanguage), (synth.voice, synth.voicelanguage))
same("errors", errors, [])
print("ok,", checks, "checks")
