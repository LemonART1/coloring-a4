using System;
using System.Windows.Forms;

namespace ColoringA4
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string imagePath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                UiLanguage lang;
                if (arg == "--lang" && i + 1 < args.Length && Strings.TryParse(args[i + 1], out lang))
                {
                    Strings.SetLanguage(lang);
                    i++;
                }
                else if (arg.StartsWith("--lang=") && Strings.TryParse(arg.Substring("--lang=".Length), out lang))
                {
                    Strings.SetLanguage(lang);
                }
                else if (imagePath == null && !arg.StartsWith("--"))
                {
                    imagePath = arg;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(imagePath));
        }
    }
}
