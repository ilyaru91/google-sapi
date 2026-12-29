using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    /// <summary>The interface in Russian, English and Hebrew. The Russian text is the key.</summary>
    static class L
    {
        public static readonly string[] Codes = { "ru", "en", "he" };
        public static readonly string[] Names = { "Русский", "English", "עברית" };
        const string SettingsKey = @"Software\GoogleSapi";
        static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>();
        static readonly Dictionary<string, string[]> languages = new Dictionary<string, string[]>();
        static int now;

        static L()
        {
            for (int i = 0; i < Rows.Length; i += 3) table.Add(Rows[i], new[] { Rows[i], Rows[i + 1], Rows[i + 2] });
            using (var reader = new StreamReader(typeof(L).Assembly.GetManifestResourceStream("languages.tsv")))
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    var cells = line.Split('\t');
                    languages[cells[0]] = new[] { cells[1], cells[2], cells[3] };
                }
            string saved = Saved, windows = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            now = Math.Max(Array.IndexOf(Codes, saved), -1);
            if (now < 0) now = Array.IndexOf(Codes, windows == "iw" ? "he" : windows);
            if (now < 0) now = 1;
        }

        public static string Current { get { return Codes[now]; } }
        public static bool RightToLeft { get { return Current == "he"; } }

        /// <summary>What the user has chosen, or null.</summary>
        public static string Saved
        {
            get { using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey)) return key == null ? null : key.GetValue("Interface") as string; }
        }

        public static void Choose(string code)
        {
            now = Array.IndexOf(Codes, code);
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue("Interface", code);
        }

        public static string T(string russian)
        {
            string[] row;
            return table.TryGetValue(russian, out row) ? row[now] : russian;
        }
        public static string F(string russian, params object[] values) { return string.Format(T(russian), values); }

        /// <summary>Name of a language such as he-IL, in the language of the interface.</summary>
        public static string Language(string code)
        {
            string[] row;
            return languages.TryGetValue(code, out row) ? row[now] : new CultureInfo(code).DisplayName;
        }
        /// <summary>In all three, for searching.</summary>
        public static string LanguageEverywhere(string code)
        {
            string[] row;
            return languages.TryGetValue(code, out row) ? string.Join(" ", row) : code;
        }

        static MessageBoxOptions Direction { get { return RightToLeft ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0; } }
        public static bool Ask(IWin32Window owner, string text, bool dangerous)
        {
            return MessageBox.Show(owner, text, Core.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                dangerous ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1, Direction) == DialogResult.Yes;
        }
        public static void Tell(string text, bool error)
        {
            MessageBox.Show(null, text, Core.Title, MessageBoxButtons.OK, error ? MessageBoxIcon.Error : MessageBoxIcon.None, MessageBoxDefaultButton.Button1, Direction);
        }

        static readonly string[] Rows =
        {
            "Голоса Google для SAPI 5", "Google Voices for SAPI 5", "קולות Google עבור SAPI 5",

            // The window
            "&Язык", "&Language", "&שפה",
            "&Голос", "&Voice", "&קול",
            "Сделать &основным голосом", "&Use as main voice", "הג&דרה כקול הראשי",
            "&Прослушать", "&Play sample", "&נגינת דוגמה",
            "&Включить в переключение: {0}", "Use &for {0}", "שי&מוש עבור: {0}",
            "&Скорость этого голоса: 50 обычная", "&Rate of this voice: 50 is normal", "מ&הירות הקול הזה: 50 היא הרגילה",
            "&Читать числа и знаки этим голосом", "Read &numbers and signs with this voice", "קריאת מספרים וסימנים &בקול הזה",
            "&Автоматически переключать языки", "&Automatically switch languages", "החלפת שפות &אוטומטית",
            "У&брать из переключения: {0}", "Stop using &for {0}", "הפסקת שי&מוש עבור: {0}",
            "П&оиск пакетов: язык или название, например ru или иврит", "&Search packages: language or name, for example en or Hebrew", "&חיפוש חבילות: שפה או שם, למשל he או רוסית",
            "&Только скачанные", "&Only downloaded", "הצ&גת חבילות שהורדו בלבד",
            "Пак&еты", "Pac&kages", "ח&בילות",
            "&Скачать пакет", "&Download package", "הורד&ת חבילה",
            "&Удалить пакет", "D&elete package", "מח&יקת חבילה",
            "Проверить об&новления", "Check for upda&tes", "בדיקת &עדכונים",
            "&Закрыть", "&Close", "&סגירה",
            "Язык &интерфейса (Interface language)", "&Interface language", "ש&פת הממשק (Interface language)",
            "Состояние", "Status", "מצב",

            // Lists
            "обычные", "standard", "רגילים",
            "{0}, {1:0.0} МБ, скачан, голосов {2}", "{0}, {1:0.0} MB, downloaded, voices: {2}", "{0}, {1:0.0} מ\"ב, הורדה, קולות: {2}",
            "{0}, {1:0.0} МБ, не скачан, голосов {2}", "{0}, {1:0.0} MB, not downloaded, voices: {2}", "{0}, {1:0.0} מ\"ב, לא הורדה, קולות: {2}",
            "{0}, основной голос: {1}", "{0}, main voice: {1}", "{0}, הקול הראשי: {1}",
            "{0}, {1}: {2}", "{0}, for {1}: {2}", "{0}, עבור {1}: {2}",
            "{0}, не используется", "{0}, not used", "{0}, לא בשימוש",

            // Results
            "Сейчас Google TTS говорит голосом: {0}, {1}.", "Google TTS now speaks with: {0}, {1}.", "Google TTS מדבר עכשיו בקול: {0}, {1}.",
            "Образец проигран.", "The sample has been played.", "הדוגמה הושמעה.",
            "Голос не говорит, оставлен прежний. {0}", "This voice does not speak, the previous one is kept. {0}", "הקול הזה אינו מדבר, הקול הקודם נשאר. {0}",
            "Голос не говорит, ничего не изменено. {0}", "This voice does not speak, nothing has been changed. {0}", "הקול הזה אינו מדבר, דבר לא השתנה. {0}",
            "Ошибка: {0}", "Error: {0}", "שגיאה: {0}",
            "Подождите, действие ещё выполняется.", "Please wait, the operation is still running.", "נא להמתין, הפעולה עדיין מתבצעת.",
            "Отменено: права администратора не даны.", "Cancelled: administrator rights were not granted.", "בוטל: לא ניתנו הרשאות מנהל.",

            // Switching
            "Автопереключение выключено. Всё читает основной голос.", "Automatic switching is off. The main voice reads everything.", "ההחלפה האוטומטית כבויה. הקול הראשי קורא הכול.",
            "Автопереключение включено. {0}. Остальное читает основной голос.", "Automatic switching is on. {0}. The main voice reads everything else.", "ההחלפה האוטומטית פועלת. {0}. הקול הראשי קורא את כל השאר.",
            "Числа и знаки", "Numbers and signs", "מספרים וסימנים",
            "Автопереключение включено, но читать может только основной голос. Скачайте пакет другого языка или включите его голос в переключение.", "Automatic switching is on, but there is only the main voice to read. Download a package for another language, or add a voice of it to switching.", "ההחלפה האוטומטית פועלת, אבל רק הקול הראשי יכול לקרוא. יש להוריד חבילה של שפה נוספת או להוסיף קול שלה להחלפה.",
            "{0}: выбран {1}. Автопереключение сейчас выключено.", "{0}: {1} chosen. Automatic switching is off now.", "{0}: נבחר {1}. ההחלפה האוטומטית כבויה כרגע.",
            "{0}: теперь читает {1}.", "{0}: now read by {1}.", "{0}: מעכשיו קורא {1}.",
            "{0}, {1}, если язык непонятен: {2}", "{0}, for {1} when the language is not clear: {2}", "{0}, עבור {1} כשהשפה אינה ברורה: {2}",
            "Если язык &непонятен, читает этот: {0}", "Unclear lan&guage is read by this voice: {0}", "קול זה קורא כשהשפה אינה ברו&רה: {0}",
            "{0}: теперь читают {1}. Язык определяется по словам, а если он непонятен, читает {2}.", "{0}: now read by {1}. The words show the language, and when it is not clear, {2} reads.", "{0}: מעכשיו קוראים {1}. השפה מזוהה לפי המילים, וכשהיא אינה ברורה, קורא {2}.",
            "{0}: теперь это достаётся основному голосу.", "{0}: now left to the main voice.", "{0}: מעכשיו באחריות הקול הראשי.",

            // Packages
            "Скачиваю {0:0.#} МБ. Escape отменяет.", "Downloading {0:0.#} MB. Escape cancels.", "מתבצעת הורדה של {0:0.#} מ\"ב. Escape מבטל.",
            "Скачано {0}%", "{0}% downloaded", "הורדו {0}%",
            "Отменяю скачивание.", "Cancelling the download.", "ההורדה מתבטלת.",
            "Скачивание отменено.", "The download has been cancelled.", "ההורדה בוטלה.",
            "Удалить пакет «{0}» с диска вместе со всеми его голосами?", "Delete the package \"{0}\" from the disk with all its voices?", "למחוק מהדיסק את החבילה \"{0}\" עם כל הקולות שלה?",
            "Вместе с ним удалится «{0}»: без этого пакета он не работает.", "\"{0}\" will be deleted too: it does not work without this package.", "גם \"{0}\" תימחק: היא אינה פועלת בלי החבילה הזאת.",
            "Это последние голоса. Google TTS исчезнет из всех программ. Если он выбран в NVDA, сначала переключитесь на другой синтезатор.", "These are the last voices. Google TTS will disappear from all programs. If NVDA uses it, switch to another synthesizer first.", "אלה הקולות האחרונים. Google TTS ייעלם מכל התוכנות. אם הוא נבחר ב-NVDA, יש לעבור קודם למנוע דיבור אחר.",
            "Сейчас Google TTS говорит голосом из этого пакета. Он перейдёт на другой скачанный голос.", "Google TTS now speaks with a voice from this package. It will change to another downloaded voice.", "Google TTS מדבר עכשיו בקול מהחבילה הזאת. הוא יעבור לקול אחר שהורד.",
            "Удаляю пакет.", "Deleting the package.", "החבילה נמחקת.",
            "Пакет удалён. {0}", "The package has been deleted. {0}", "החבילה נמחקה. {0}",
            "Голосов больше нет.", "There are no voices left.", "לא נשארו קולות.",

            // Updates
            "Проверяю обновления.", "Checking for updates.", "מתבצעת בדיקת עדכונים.",
            "Доступна версия {0}, у вас {1}. Скачать {2:0.#} МБ и обновить?\n\nГолоса и настройки сохранятся. Windows попросит права администратора.", "Version {0} is available, you have {1}. Download {2:0.#} MB and update?\n\nVoices and settings will be kept. Windows will ask for administrator rights.", "גרסה {0} זמינה, מותקנת גרסה {1}. להוריד {2:0.#} מ\"ב ולעדכן?\n\nהקולות וההגדרות יישמרו. Windows יבקש הרשאות מנהל.",
            "Обновление отложено.", "The update has been postponed.", "העדכון נדחה.",
            "Скачано, устанавливаю.", "Downloaded, installing.", "ההורדה הסתיימה, מתבצעת התקנה.",
            "Программа обновлена до версии {0}. Перезапустите NVDA и другие говорящие программы.", "The program has been updated to version {0}. Restart NVDA and other speaking programs.", "התוכנה עודכנה לגרסה {0}. יש להפעיל מחדש את NVDA ותוכנות מדברות אחרות.",
            "Страница обновлений недоступна. Проверьте интернет или попробуйте позже.", "The update page is not available. Check the internet connection or try later.", "דף העדכונים אינו זמין. יש לבדוק את החיבור לאינטרנט או לנסות מאוחר יותר.",
            "В обновлении не хватает нужных данных, оно не установлено.", "The update lacks required data and has not been installed.", "חסרים בעדכון נתונים נדרשים, והוא לא הותקן.",

            // Tabs
            "Голос", "Voice", "קול",
            "Загрузка голосов", "Download voices", "הורדת קולות",
            "Словарь", "Dictionary", "מילון",
            "Обновления и язык", "Updates and language", "עדכונים ושפה",
            "Голосов пока нет. Скачайте пакет на вкладке «Загрузка голосов», тогда голос Google TTS появится в программах.", "There are no voices yet. Download a package on the \"Download voices\" tab, then the Google TTS voice will appear in programs.", "עדיין אין קולות. יש להוריד חבילה בלשונית \"הורדת קולות\", ואז הקול Google TTS יופיע בתוכנות.",

            // Newer and new voices
            "&Скачать новую версию", "&Download new version", "הורד&ת גרסה חדשה",
            "{0}, {1:0.0} МБ, скачан, есть новая версия, голосов {2}", "{0}, {1:0.0} MB, downloaded, new version available, voices: {2}", "{0}, {1:0.0} MB, החבילה הורדה, יש גרסה חדשה, קולות: {2}",
            "Ищу на сервере последнюю версию.", "Looking for the latest version on the server.", "מתבצע חיפוש הגרסה האחרונה בשרת.",
            "Скачано и проверено, устанавливаю.", "Downloaded and checked, installing.", "ההורדה והבדיקה הסתיימו, מתבצעת התקנה.",
            "нет прав администратора, ничего не изменено", "no administrator rights, nothing has been changed", "אין הרשאות מנהל, דבר לא השתנה",
            "Пакет скачан и проверен. Голос можно выбрать на вкладке «Голос».", "The package has been downloaded and checked. The voice can be chosen on the \"Voice\" tab.", "החבילה הורדה ונבדקה. אפשר לבחור את הקול בלשונית \"קול\".",
            "Этот голос не работает с нашим движком, ничего не изменено.", "This voice does not work with our engine, nothing has been changed.", "הקול הזה לא עובד עם המנוע שלנו, דבר לא השתנה.",
            "Голоса обновлены. Программы заговорят ими через несколько секунд.", "The voices have been updated. Programs will speak with them in a few seconds.", "הקולות עודכנו. התוכנות ידברו בהם בעוד כמה שניות.",
            "Добавилось голосов: {0}.", "Voices added: {0}.", "קולות שנוספו: {0}.",
            "Новая версия не работает с нашим движком, оставлена прежняя: {0}.", "The new version does not work with our engine, the previous one stays: {0}.", "הגרסה החדשה לא עובדת עם המנוע שלנו, הקודמת נשארת: {0}.",
            "Доступна версия программы {0}.", "Version {0} of the program is available.", "גרסה {0} של התוכנה זמינה.",
            "Обновились голоса: {0}.", "Voices with a new version: {0}.", "קולות עם גרסה חדשה: {0}.",
            "Новые голоса: {0}.", "New voices: {0}.", "קולות חדשים: {0}.",
            "Скачать можно на вкладке «Обновления и язык».", "They can be downloaded on the \"Updates and language\" tab.", "אפשר להוריד בלשונית \"עדכונים ושפה\".",
            "Открыть обновления?", "Open updates?", "לפתוח את העדכונים?",
            "Сервер голосов недоступен. Проверьте интернет или попробуйте позже.", "The voice server is not available. Check the internet connection or try later.", "שרת הקולות לא זמין. יש לבדוק את החיבור לאינטרנט או לנסות מאוחר יותר.",
            "Проверено не всё: {0}", "Not everything has been checked: {0}", "לא הכול נבדק: {0}",
            "Версия программы: {0}, движка: {1}", "Program version: {0}, engine: {1}", "גרסת התוכנה: {0}, המנוע: {1}",
            "&Каждый день проверять обновления и новые голоса", "Check for updates and new voices every &day", "&בדיקה יומית של עדכונים וקולות חדשים",
            "У вас последняя версия программы: {0}. Новых версий движка и голосов нет, новых голосов тоже.", "You have the latest version of the program: {0}. There are no new versions of the engine or the voices, and no new voices.", "גרסת התוכנה שלך היא האחרונה: {0}. אין גרסאות חדשות של המנוע או הקולות, ואין קולות חדשים.",
            "Вышел новый речевой движок: {0}.", "There is a new speech engine: {0}.", "יש מנוע דיבור חדש: {0}.",
            "Вышел новый речевой движок {0}, у вас {1}. Скачать {2:0.#} МБ и попробовать?\n\nПрограмма проверит на нём все скачанные голоса. Если хоть один не заговорит или станет медленнее, останется прежний движок.", "There is a new speech engine {0}, you have {1}. Download {2:0.#} MB and try it?\n\nThe program tries all downloaded voices with it. If any of them does not speak or becomes slower, the previous engine stays.", "יש מנוע דיבור חדש {0}, אצלך {1}. להוריד {2:0.#} MB ולנסות?\n\nהתוכנה בודקת איתו את כל הקולות שהורדו. אם אחד מהם לא מדבר או נעשה איטי יותר, המנוע הקודם נשאר.",
            "Скачано. Проверяю на новом движке все ваши голоса. Escape отменяет.", "Downloaded. Trying all your voices with the new engine. Escape cancels.", "ההורדה הסתיימה. כל הקולות שלך נבדקים עם המנוע החדש. Escape מבטל.",
            "Новый движок не подходит к вашим голосам, оставлен прежний.", "The new engine does not suit your voices, the previous one stays.", "המנוע החדש לא מתאים לקולות שלך, הקודם נשאר.",
            "Движок обновлён до версии {0}. Программы перейдут на него через несколько секунд.", "The engine has been updated to version {0}. Programs will use it in a few seconds.", "המנוע עודכן לגרסה {0}. התוכנות יעברו אליו בעוד כמה שניות.",
            "не скачан", "not downloaded", "לא הורד",
            "Программе нужен речевой движок Google, без него голоса не говорят. Он не входит в программу и скачивается один раз с сервера Google. Скачать {0:0.#} МБ?\n\nWindows попросит права администратора.", "The program needs Google's speech engine, the voices do not speak without it. It is not part of the program and is downloaded once from Google's server. Download {0:0.#} MB?\n\nWindows will ask for administrator rights.", "התוכנה צריכה את מנוע הדיבור של Google, בלעדיו הקולות אינם מדברים. הוא אינו חלק מהתוכנה ויורד פעם אחת מהשרת של Google. להוריד {0:0.#} מ\"ב?\n\nWindows יבקש הרשאות מנהל.",
            "Движок не скачан. Программа предложит его снова, когда вы будете скачивать голос.", "The engine has not been downloaded. The program will offer it again when you download a voice.", "המנוע לא הורד. התוכנה תציע אותו שוב בהורדת קול.",
            "Движок установлен.", "The engine is installed.", "המנוע הותקן.",
            "Движок установлен. Теперь выберите пакет и скачайте голос.", "The engine is installed. Now choose a package and download a voice.", "המנוע הותקן. כעת יש לבחור חבילה ולהוריד קול.",
            "Файл движка повреждён.", "The engine file is damaged.", "קובץ המנוע פגום.",
            "Вышли новые версии скачанных голосов: {0}. Скачать {1:0.#} МБ и обновить?\n\nКаждый голос сначала проверяется. Если новая версия не заговорит, останется прежняя.", "There are new versions of downloaded voices: {0}. Download {1:0.#} MB and update?\n\nEach voice is checked first. If a new version does not speak, the previous one stays.", "יש גרסאות חדשות של קולות שהורדו: {0}. להוריד {1:0.#} MB ולעדכן?\n\nכל קול נבדק קודם. אם גרסה חדשה לא מדברת, הקודמת נשארת.",
            "Для ваших языков появились новые голоса: {0}. Открыть их на вкладке «Загрузка голосов»?", "There are new voices for your languages: {0}. Open them on the \"Download voices\" tab?", "יש קולות חדשים לשפות שלך: {0}. לפתוח אותם בלשונית \"הורדת קולות\"?",
            "Инфор&мация о версиях", "Version in&formation", "&מידע על גרסאות",
            "Информация о версиях", "Version information", "מידע על גרסאות",
            "Программа: {0}", "Program: {0}", "תוכנה: {0}",
            "Речевой движок: {0}", "Speech engine: {0}", "מנוע דיבור: {0}",
            "Скачанные пакеты голосов: {0}", "Downloaded voice packages: {0}", "חבילות קולות שהורדו: {0}",
            "Скачанных голосов нет.", "No voices have been downloaded.", "לא הורדו קולות.",
            "{0}: версия {1}", "{0}: version {1}", "{0}: גרסה {1}",
            "{0}: версия {1}, есть новая {2}", "{0}: version {1}, new one available: {2}", "{0}: גרסה {1}, יש חדשה: {2}",

            // Dictionary
            "&Слова и как их читать, во всех программах", "&Words and how to read them, in all programs", "&מילים והגייתן, בכל התוכנות",
            "&Добавить запись", "&Add entry", "&הוספת ערך",
            "Из&менить запись", "&Edit entry", "&עריכת ערך",
            "&Удалить запись", "&Delete entry", "מחי&קת ערך",
            "{0}: {1}", "{0}: {1}", "{0}: {1}",
            "{0}: не читать", "{0}: do not read", "{0}: לא להקריא",
            "{0}, с учётом регистра", "{0}, match case", "{0}, עם הבחנה בין אותיות גדולות לקטנות",
            "{0}, и внутри слов", "{0}, also inside words", "{0}, גם בתוך מילים",
            "Сохранено: {0}.", "Saved: {0}.", "נשמר: {0}.",
            "Удалено: {0}.", "Deleted: {0}.", "נמחק: {0}.",
            "&Экспорт словаря", "E&xport dictionary", "&ייצוא המילון",
            "&Импорт словаря", "&Import dictionary", "יי&בוא המילון",
            "Экспорт словаря", "Export dictionary", "ייצוא המילון",
            "Импорт словаря", "Import dictionary", "ייבוא המילון",
            "Словарь сохранён в файл {0}, записей: {1}.", "The dictionary has been saved to {0}, entries: {1}.", "המילון נשמר בקובץ {0}, ערכים: {1}.",
            "Это не файл словаря, ничего не изменено.", "This is not a dictionary file, nothing has been changed.", "זה אינו קובץ מילון, דבר לא השתנה.",
            "Добавлено записей: {0}. Уже были в словаре и не изменены: {1}.", "Entries added: {0}. Already in the dictionary and not changed: {1}.", "ערכים שנוספו: {0}. כבר היו במילון ולא שונו: {1}.",
            "Словарь не читается: {0}", "The dictionary cannot be read: {0}", "אי אפשר לקרוא את המילון: {0}",
            "Новая запись", "New entry", "ערך חדש",
            "Изменение записи", "Edit entry", "עריכת ערך",
            "С&лово или фраза", "&Word or phrase", "&מילה או ביטוי",
            "&Как читать. Пусто: не читать совсем", "&Read as. Empty: do not read at all", "&איך להקריא. ריק: לא להקריא כלל",
            "Только &целое слово", "W&hole word only", "מילה &שלמה בלבד",
            "Учитывать &регистр букв", "&Match case", "הבחנה בין אותיות &גדולות לקטנות",
            "&Ударение на букву перед курсором", "S&tress on the letter before the cursor", "&הטעמה באות שלפני הסמן",
            "&Сохранить", "&Save", "שמי&רה",
            "О&тмена", "&Cancel", "&ביטול",
            "Напишите слово или фразу.", "Enter a word or phrase.", "יש לכתוב מילה או ביטוי.",
            "Такая запись уже есть.", "There is already such an entry.", "ערך כזה כבר קיים.",

            // Installing
            "Окно уже открыто.", "The window is already open.", "החלון כבר פתוח.",

            // Errors
            "Ошибка в каталоге голосов.", "The voice catalogue has an error.", "יש שגיאה בקטלוג הקולות.",
            "Голос Google TTS не найден в системе. Запустите установку ещё раз.", "The Google TTS voice was not found in the system. Run the installation again.", "הקול Google TTS לא נמצא במערכת. יש להפעיל את ההתקנה שוב.",
            "Неожиданный адрес для скачивания.", "Unexpected download address.", "כתובת הורדה לא צפויה.",
            "Сервер ответил: {0}", "The server answered: {0}", "השרת השיב: {0}",
            "Файл больше, чем должен быть.", "The file is larger than it should be.", "הקובץ גדול מהצפוי.",
            "Файл скачался с ошибкой. Попробуйте ещё раз.", "The file was damaged while downloading. Try again.", "הקובץ נפגם בהורדה. יש לנסות שוב.",
            "голос не издал ни звука", "the voice made no sound", "הקול לא השמיע שום צליל",
            "Действие не выполнено.", "The operation was not completed.", "הפעולה לא הושלמה.",
            "Файл голоса повреждён.", "The voice file is damaged.", "קובץ הקול פגום.",
            "Сначала установите программу.", "Install the program first.", "יש להתקין קודם את התוכנה.",

            // Alphabets
            "Кириллица", "Cyrillic", "קירילית",
            "Латиница", "Latin", "אותיות לטיניות",
            "Ивритские буквы", "Hebrew letters", "אותיות עבריות",
            "Арабские буквы", "Arabic letters", "אותיות ערביות",
            "Греческие буквы", "Greek letters", "אותיות יווניות",
            "Деванагари", "Devanagari", "דוונאגרי",
            "Бенгальские буквы", "Bengali letters", "אותיות בנגליות",
            "Гурмукхи", "Gurmukhi", "גורמוקהי",
            "Гуджаратские буквы", "Gujarati letters", "אותיות גוג'ראטיות",
            "Буквы ория", "Odia letters", "אותיות אודיה",
            "Тамильские буквы", "Tamil letters", "אותיות טמיליות",
            "Буквы телугу", "Telugu letters", "אותיות טלוגו",
            "Буквы каннада", "Kannada letters", "אותיות קנאדה",
            "Буквы малаялам", "Malayalam letters", "אותיות מלאיאלאם",
            "Сингальские буквы", "Sinhala letters", "אותיות סינהליות",
            "Кхмерские буквы", "Khmer letters", "אותיות קמריות",
            "Тайские буквы", "Thai letters", "אותיות תאיות",
            "Японское письмо", "Japanese writing", "כתב יפני",
            "Корейское письмо", "Korean writing", "כתב קוריאני",
            "Китайские иероглифы", "Chinese characters", "סימניות סיניות",
            "Ол-чики", "Ol Chiki", "אול צ'יקי",
        };
    }
}
