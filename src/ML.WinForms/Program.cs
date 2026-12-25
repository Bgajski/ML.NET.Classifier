using System.Globalization;

namespace ML.WinForms
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ConfigureEnglish();
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }

        private static void ConfigureEnglish()
        {
            var english = new CultureInfo("en-US", useUserOverride: false);
            english.NumberFormat.PercentPositivePattern = 1;
            english.NumberFormat.PercentNegativePattern = 1;
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = english;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = english;
        }
    }
}
