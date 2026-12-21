using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class Aura
{
    const string Preferences = @"Software\AuraAudio";
    static readonly string[] locales = { "auto", "zh", "en", "id" };
    static readonly Dictionary<string, string[]> translation = LoadTranslations();
    static int column;
    static Dictionary<string, string[]> LoadTranslations()
    {
        using var reader = new StreamReader(typeof(Aura).Assembly.GetManifestResourceStream("AuraAudio.Languages.txt"));
        return reader.ReadToEnd().Split(new[] { "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(row => row.Split('|')).ToDictionary(row => row[0]);
    }
    static string T(string text) => translation.TryGetValue(text, out var row) ? row[column] : text;
    void SetLanguage(string choice)
    {
        if (choice == "auto") choice = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        column = choice == "zh" ? 0 : choice == "id" ? 2 : 1;
        foreach (var (key, row) in translation) Resources[key] = row[column];
        SystemOption.Content = T("跟随系统"); ThemeLabel();
        if (tray != null)
        {
            var items = tray.ContextMenuStrip.Items;
            items[0].Text = T("打开 EZ Sound"); items[1].Text = T("蓝牙设备管理"); items[2].Text = T("退出");
        }
    }
    void OpenLanguages(object sender, RoutedEventArgs args)
    {
        if (LangPopup.IsVisible) { LangPopup.Visibility = Visibility.Collapsed; return; }
        LangList.Children.Clear(); LangPopup.Margin = new Thickness(0, 68, 116, 0);
        for (int i = 0; i < locales.Length; i++)
        {
            int pick = i; bool active = i == Languages.SelectedIndex;
            var option = new Button
            {
                Content = (active ? "✓    " : "      ") + ((ComboBoxItem)Languages.Items[i]).Content,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Paint(active ? "#413A20" : "#2A2A2E"),
                Foreground = Paint(active ? "#FFDA41" : "#F8F8F8"),
                Margin = new Thickness(0, 1, 0, 1)
            };
            option.Click += (_, _) => { LangPopup.Visibility = Visibility.Collapsed; Languages.SelectedIndex = pick; ReadSong(); LoadRadio(); };
            LangList.Children.Add(option);
        }
        LangPopup.Visibility = Visibility.Visible;
        if (SystemParameters.ClientAreaAnimation) LangPopup.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(150)));
    }
    void InitLanguage()
    {
        string saved = Registry.GetValue(@"HKEY_CURRENT_USER\" + Preferences, "Language", "auto") as string;
        var choice = Environment.GetCommandLineArgs().FirstOrDefault(x => x.StartsWith("--lang="))?.Substring(7) ?? saved;
        Languages.SelectedIndex = Math.Max(0, Array.IndexOf(locales, choice));
        SetLanguage(locales[Languages.SelectedIndex]);
        Languages.SelectionChanged += (_, _) =>
        {
            if (Languages.SelectedIndex < 0) return;
            string value = locales[Languages.SelectedIndex];
            SetLanguage(value);
            int codec = pending, freq = hz;
            string key = id;
            bool changed = Save.IsEnabled;
            Refresh(null, null);
            if (changed && id == key && monitor) { pending = codec; hz = freq; Frequencies(); Highlight(); }
            try { using var k = Registry.CurrentUser.CreateSubKey(Preferences); k.SetValue("Language", value); }
            catch (Exception) { Footer.Text = T("无法保存语言设置。"); }
        };
    }
}


