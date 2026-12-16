using System;
using System.Collections.Generic;
using System.IO;

namespace ColoringA4
{
    internal enum UiLanguage
    {
        English,
        Russian
    }

    // All user-visible strings in one place. A third language later is
    // one more dictionary here, without touching the logic.
    internal static class Strings
    {
        private static UiLanguage current = LoadSaved();

        internal static UiLanguage Current
        {
            get { return current; }
        }

        internal static string Get(string key)
        {
            string value;
            if (Table(current).TryGetValue(key, out value))
                return value;
            if (Table(UiLanguage.English).TryGetValue(key, out value))
                return value;
            return key;
        }

        internal static string[] Keys(UiLanguage lang)
        {
            var keys = new List<string>(Table(lang).Keys);
            keys.Sort(StringComparer.Ordinal);
            return keys.ToArray();
        }

        internal static string Format(string key, params object[] args)
        {
            string text = Get(key);
            for (int i = 0; i < args.Length; i++)
                text = text.Replace("{" + i + "}", Convert.ToString(args[i]));
            return text;
        }

        internal static void SetLanguage(UiLanguage lang)
        {
            current = lang;
            Save(lang);
        }

        internal static bool TryParse(string value, out UiLanguage lang)
        {
            lang = UiLanguage.English;
            if (string.Equals(value, "en", StringComparison.OrdinalIgnoreCase))
            {
                lang = UiLanguage.English;
                return true;
            }
            if (string.Equals(value, "ru", StringComparison.OrdinalIgnoreCase))
            {
                lang = UiLanguage.Russian;
                return true;
            }
            return false;
        }

        private static string SettingsFile()
        {
            string baseFolder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(baseFolder, "ColoringA4"), "language.txt");
        }

        private static UiLanguage LoadSaved()
        {
            try
            {
                string text = File.ReadAllText(SettingsFile()).Trim();
                UiLanguage lang;
                if (TryParse(text, out lang))
                    return lang;
            }
            catch
            {
            }
            return UiLanguage.English;
        }

        private static void Save(UiLanguage lang)
        {
            try
            {
                string path = SettingsFile();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, lang == UiLanguage.Russian ? "ru" : "en");
            }
            catch
            {
            }
        }

        private static Dictionary<string, string> Table(UiLanguage lang)
        {
            return lang == UiLanguage.Russian ? Russian : English;
        }

        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "app_title", "Coloring A4" },
            { "open_image", "Open image" },
            { "paste", "Paste" },
            { "save", "Save" },
            { "print", "Print…" },
            { "original", "Original" },
            { "coloring", "Coloring page" },
            { "settings", "Settings" },
            { "processing", "Processing" },
            { "mode", "Mode" },
            { "mode_neural", "Clean line art" },
            { "mode_soft", "Soft shadows" },
            { "mode_crisp", "Crisp drawing" },
            { "detail", "Detail level" },
            { "thickness", "Line thickness" },
            { "sheet_a4", "A4 sheet" },
            { "orientation", "A4 orientation" },
            { "portrait", "Portrait" },
            { "landscape", "Landscape" },
            { "selected", "Selected" },
            { "margins10", "10 mm margins" },
            { "open_title", "Open image" },
            { "open_filter", "PNG and JPG images|*.png;*.jpg;*.jpeg" },
            { "save_title", "Save coloring page on A4" },
            { "save_filter", "PDF (*.pdf)|*.pdf|PNG, 300 dpi (*.png)|*.png" },
            { "err_open", "Could not open the image." },
            { "err_paste", "Could not paste the image." },
            { "clipboard_empty", "There is no image on the clipboard." },
            { "pasted_name", "Coloring page" },
            { "building_neural", "Building line art on this computer…" },
            { "building", "Preparing contours…" },
            { "ready_lines", "Ready-made contours" },
            { "err_build", "Could not build the contours." },
            { "saved", "Saved  •  {0}" },
            { "err_save", "Could not save the file." },
            { "err_print", "Could not start printing. The coloring page can be saved as PDF." },
            { "preview_coloring_name", "Coloring page preview on an A4 sheet" },
            { "preview_original_name", "Original image" },
            { "caption_coloring", "The coloring page will appear here" },
            { "caption_original", "Drag a PNG or JPG here" },
            { "err_no_a4", "The selected printer has no A4 paper size." },
            { "err_bad_print_area", "The printer returned an invalid print area." },
            { "err_neural_timeout", "The local model took too long." },
            { "err_neural_failed", "The local model could not process the image. Try another mode." },
        };

        private static readonly Dictionary<string, string> Russian = new Dictionary<string, string>
        {
            { "app_title", "Раскраски А4" },
            { "open_image", "Открыть картинку" },
            { "paste", "Вставить" },
            { "save", "Сохранить" },
            { "print", "Печать…" },
            { "original", "Оригинал" },
            { "coloring", "Раскраска" },
            { "settings", "Настройки" },
            { "processing", "Обработка" },
            { "mode", "Режим" },
            { "mode_neural", "Чистый лайнарт" },
            { "mode_soft", "Мягкие тени" },
            { "mode_crisp", "Чёткий рисунок" },
            { "detail", "Детализация" },
            { "thickness", "Толщина линий" },
            { "sheet_a4", "Лист А4" },
            { "orientation", "Ориентация листа А4" },
            { "portrait", "Книжная" },
            { "landscape", "Альбомная" },
            { "selected", "Выбрано" },
            { "margins10", "Поля 10 мм" },
            { "open_title", "Открыть картинку" },
            { "open_filter", "Картинки PNG и JPG|*.png;*.jpg;*.jpeg" },
            { "save_title", "Сохранить раскраску на листе А4" },
            { "save_filter", "PDF (*.pdf)|*.pdf|PNG, 300 dpi (*.png)|*.png" },
            { "err_open", "Не удалось открыть картинку." },
            { "err_paste", "Не удалось вставить картинку." },
            { "clipboard_empty", "В буфере обмена нет картинки." },
            { "pasted_name", "Раскраска" },
            { "building_neural", "Строю лайнарт на компьютере…" },
            { "building", "Готовлю контуры…" },
            { "ready_lines", "Готовые контуры" },
            { "err_build", "Не удалось построить контуры." },
            { "saved", "Сохранено  •  {0}" },
            { "err_save", "Не удалось сохранить файл." },
            { "err_print", "Не удалось начать печать. Раскраску можно сохранить как PDF." },
            { "preview_coloring_name", "Предпросмотр раскраски на листе А4" },
            { "preview_original_name", "Оригинал изображения" },
            { "caption_coloring", "Здесь появится раскраска" },
            { "caption_original", "Перетащи сюда PNG или JPG" },
            { "err_no_a4", "У выбранного принтера нет формата бумаги А4." },
            { "err_bad_print_area", "Принтер вернул недопустимую область печати." },
            { "err_neural_timeout", "Локальная модель заняла слишком много времени." },
            { "err_neural_failed", "Локальная модель не обработала картинку. Можно выбрать другой режим." },
        };
    }
}
