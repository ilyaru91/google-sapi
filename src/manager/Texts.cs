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
            "Говорить &этим голосом", "&Use this voice", "&דיבור בקול הזה",
            "&Прослушать", "&Play sample", "&נגינת דוגמה",
            "Поставить &в автопереключение", "Add to automatic s&witching", "&הוספה להחלפה האוטומטית",
            "&Автоматически переключать языки", "&Automatically switch languages", "החלפת שפות &אוטומטית",
            "&Кто что читает", "W&ho reads what", "&מי קורא מה",
            "У&брать из автопереключения", "&Remove from automatic switching", "הס&רה מההחלפה האוטומטית",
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
            "{0}: {1}, {2}", "{0}: {1}, {2}", "{0}: {1}, {2}",
            "{0}: {1}, {2}, основной голос", "{0}: {1}, {2}, main voice", "{0}: {1}, {2}, הקול הראשי",

            // Results
            "Сейчас Google TTS говорит голосом: {0}, {1}.", "Google TTS now speaks with: {0}, {1}.", "Google TTS מדבר עכשיו בקול: {0}, {1}.",
            "Скачайте пакет голосов, чтобы голос Google TTS появился в программах.", "Download a voice package to make the Google TTS voice appear in your programs.", "יש להוריד חבילת קולות כדי שהקול Google TTS יופיע בתוכנות.",
            "Образец проигран.", "The sample has been played.", "הדוגמה הושמעה.",
            "Голос не говорит, оставлен прежний. {0}", "This voice does not speak, the previous one is kept. {0}", "הקול הזה אינו מדבר, הקול הקודם נשאר. {0}",
            "Голос не говорит, ничего не изменено. {0}", "This voice does not speak, nothing has been changed. {0}", "הקול הזה אינו מדבר, דבר לא השתנה. {0}",
            "Ошибка: {0}", "Error: {0}", "שגיאה: {0}",
            "Подождите, действие ещё выполняется.", "Please wait, the operation is still running.", "נא להמתין, הפעולה עדיין מתבצעת.",
            "Отменено: права администратора не даны.", "Cancelled: administrator rights were not granted.", "בוטל: לא ניתנו הרשאות מנהל.",

            // Switching
            "Автопереключение выключено. Всё читает основной голос.", "Automatic switching is off. The main voice reads everything.", "ההחלפה האוטומטית כבויה. הקול הראשי קורא הכול.",
            "Автопереключение включено. Голосов: {0}, они в списке «Кто что читает».", "Automatic switching is on. Voices: {0}, see the list \"Who reads what\".", "ההחלפה האוטומטית פועלת. קולות: {0}, הם מופיעים ברשימה \"מי קורא מה\".",
            "Автопереключение включено, но скачан только один алфавит. Скачайте пакет другого языка.", "Automatic switching is on, but only one alphabet is downloaded. Download a package for another language.", "ההחלפה האוטומטית פועלת, אבל הורד רק אלפבית אחד. יש להוריד חבילה של שפה נוספת.",
            "Этот язык пишут разными буквами, автопереключение для него не работает.", "This language is written in several alphabets, automatic switching does not work for it.", "השפה הזאת נכתבת בכמה אלפביתים, ולכן ההחלפה האוטומטית אינה פועלת עבורה.",
            "{0}: это читает основной голос. Чтобы его сменить, нажмите «Говорить этим голосом».", "{0}: read by the main voice. To change it, press \"Use this voice\".", "{0}: נקרא בידי הקול הראשי. כדי להחליף אותו יש ללחוץ על \"דיבור בקול הזה\".",
            "{0}: теперь читает {1}.", "{0}: now read by {1}.", "{0}: מעכשיו קורא {1}.",
            "{0}: теперь это достаётся основному голосу.", "{0}: now left to the main voice.", "{0}: מעכשיו באחריות הקול הראשי.",

            // Packages
            "Скачиваю {0:0.#} МБ. Escape отменяет.", "Downloading {0:0.#} MB. Escape cancels.", "מתבצעת הורדה של {0:0.#} מ\"ב. Escape מבטל.",
            "Скачано {0}%", "{0}% downloaded", "הורדו {0}%",
            "Отменяю скачивание.", "Cancelling the download.", "ההורדה מתבטלת.",
            "Скачивание отменено.", "The download has been cancelled.", "ההורדה בוטלה.",
            "Файлы уже есть на диске, добавляю.", "The files are already on the disk, adding them.", "הקבצים כבר נמצאים בדיסק, מתבצעת הוספה.",
            "Пакет скачан, но голос не говорит: {0}", "The package has been downloaded, but the voice does not speak: {0}", "החבילה הורדה, אבל הקול אינו מדבר: {0}",
            "Пакет скачан и проверен. Выберите голос в начале окна.", "The package has been downloaded and checked. Choose a voice at the top of the window.", "החבילה הורדה ונבדקה. אפשר לבחור קול בראש החלון.",
            "Удалить пакет «{0}» с диска вместе со всеми его голосами?", "Delete the package \"{0}\" from the disk with all its voices?", "למחוק מהדיסק את החבילה \"{0}\" עם כל הקולות שלה?",
            "Вместе с ним удалится «{0}»: без этого пакета он не работает.", "\"{0}\" will be deleted too: it does not work without this package.", "גם \"{0}\" תימחק: היא אינה פועלת בלי החבילה הזאת.",
            "Это последние голоса. Google TTS исчезнет из всех программ. Если он выбран в NVDA, сначала переключитесь на другой синтезатор.", "These are the last voices. Google TTS will disappear from all programs. If NVDA uses it, switch to another synthesizer first.", "אלה הקולות האחרונים. Google TTS ייעלם מכל התוכנות. אם הוא נבחר ב-NVDA, יש לעבור קודם למנוע דיבור אחר.",
            "Сейчас Google TTS говорит голосом из этого пакета. Он перейдёт на другой скачанный голос.", "Google TTS now speaks with a voice from this package. It will change to another downloaded voice.", "Google TTS מדבר עכשיו בקול מהחבילה הזאת. הוא יעבור לקול אחר שהורד.",
            "Удаляю пакет.", "Deleting the package.", "החבילה נמחקת.",
            "Пакет удалён. {0}", "The package has been deleted. {0}", "החבילה נמחקה. {0}",
            "Голосов больше нет.", "There are no voices left.", "לא נשארו קולות.",

            // Updates
            "Проверяю обновления.", "Checking for updates.", "מתבצעת בדיקת עדכונים.",
            "У вас последняя версия: {0}.", "You have the latest version: {0}.", "הגרסה שלך היא האחרונה: {0}.",
            "Доступна версия {0}. Чтобы обновить, нажмите «Проверить обновления».", "Version {0} is available. To update, press \"Check for updates\".", "גרסה {0} זמינה. כדי לעדכן יש ללחוץ על \"בדיקת עדכונים\".",
            "Доступна версия {0}, у вас {1}. Скачать {2:0.#} МБ и обновить?\n\nГолоса и настройки сохранятся. Windows попросит права администратора.", "Version {0} is available, you have {1}. Download {2:0.#} MB and update?\n\nVoices and settings will be kept. Windows will ask for administrator rights.", "גרסה {0} זמינה, מותקנת גרסה {1}. להוריד {2:0.#} מ\"ב ולעדכן?\n\nהקולות וההגדרות יישמרו. Windows יבקש הרשאות מנהל.",
            "Обновление отложено.", "The update has been postponed.", "העדכון נדחה.",
            "Скачано, устанавливаю.", "Downloaded, installing.", "ההורדה הסתיימה, מתבצעת התקנה.",
            "Программа обновлена до версии {0}. Перезапустите NVDA и другие говорящие программы.", "The program has been updated to version {0}. Restart NVDA and other speaking programs.", "התוכנה עודכנה לגרסה {0}. יש להפעיל מחדש את NVDA ותוכנות מדברות אחרות.",
            "Страница обновлений недоступна. Проверьте интернет или попробуйте позже.", "The update page is not available. Check the internet connection or try later.", "דף העדכונים אינו זמין. יש לבדוק את החיבור לאינטרנט או לנסות מאוחר יותר.",
            "В обновлении не хватает нужных данных, оно не установлено.", "The update lacks required data and has not been installed.", "חסרים בעדכון נתונים נדרשים, והוא לא הותקן.",

            // Installing
            "Программа уже установлена. Обновить её файлы из этой папки?\n\nГолоса и настройки сохранятся.", "The program is already installed. Update it from this folder?\n\nVoices and settings will be kept.", "התוכנה כבר מותקנת. לעדכן אותה מהתיקייה הזאת?\n\nהקולות וההגדרות יישמרו.",
            "Установить голоса Google для SAPI 5?\n\nWindows попросит права администратора. Ваши текущие голоса и настройки не изменятся.", "Install Google Voices for SAPI 5?\n\nWindows will ask for administrator rights. Your current voices and settings will not change.", "להתקין את קולות Google עבור SAPI 5?\n\nWindows יבקש הרשאות מנהל. הקולות וההגדרות הנוכחיים לא ישתנו.",
            "Окно уже открыто.", "The window is already open.", "החלון כבר פתוח.",
            "Удалить программу и все её голоса?\n\nЕсли Google TTS выбран в NVDA или другой программе, сначала переключитесь на другой голос.", "Remove the program and all its voices?\n\nIf NVDA or another program uses Google TTS, switch to another voice first.", "להסיר את התוכנה ואת כל הקולות שלה?\n\nאם Google TTS נבחר ב-NVDA או בתוכנה אחרת, יש לעבור קודם לקול אחר.",
            "Программа удалена. Остатки файлов исчезнут после перезагрузки.", "The program has been removed. Remaining files will disappear after a restart.", "התוכנה הוסרה. שאריות הקבצים ייעלמו לאחר הפעלה מחדש.",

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
            "Программа уже установлена.", "The program is already installed.", "התוכנה כבר מותקנת.",
            "В папке программы не хватает файла {0}", "A file is missing from the program folder: {0}", "חסר קובץ בתיקיית התוכנה: {0}",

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
