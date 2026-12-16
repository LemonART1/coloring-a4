using System;
using System.Collections.Generic;
using ColoringA4;

internal static class StringsCheck
{
    private static int Main()
    {
        var failures = new List<string>();
        string[] en = Strings.Keys(UiLanguage.English);
        string[] ru = Strings.Keys(UiLanguage.Russian);
        if (en.Length != ru.Length)
            failures.Add("key count differs: en=" + en.Length + " ru=" + ru.Length);
        for (int i = 0; i < Math.Min(en.Length, ru.Length); i++)
        {
            if (en[i] != ru[i])
                failures.Add("key mismatch at " + i + ": en=" + en[i] + " ru=" + ru[i]);
        }
        foreach (UiLanguage lang in new[] { UiLanguage.English, UiLanguage.Russian })
        {
            foreach (string key in Strings.Keys(lang))
            {
                Strings.SetLanguage(lang);
                if (string.IsNullOrWhiteSpace(Strings.Get(key)))
                    failures.Add(lang + "." + key + " is empty");
            }
        }

        Strings.SetLanguage(UiLanguage.English);
        Expect(failures, Strings.Get("app_title") == "Coloring A4", "english app_title");
        Expect(failures, Strings.Format("saved", "x.pdf") == "Saved  •  x.pdf", "english saved format");
        Strings.SetLanguage(UiLanguage.Russian);
        Expect(failures, Strings.Get("app_title") == "Раскраски А4", "russian app_title");
        Expect(failures, Strings.Format("saved", "x.pdf") == "Сохранено  •  x.pdf", "russian saved format");
        Strings.SetLanguage(UiLanguage.English);

        if (failures.Count > 0)
        {
            foreach (string failure in failures)
                Console.WriteLine("FAIL: " + failure);
            return 1;
        }
        Console.WriteLine("StringsCheck passed: " + en.Length + " keys in both languages.");
        return 0;
    }

    private static void Expect(List<string> failures, bool condition, string label)
    {
        if (!condition)
            failures.Add(label);
    }
}
