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
        SystemOption.Content = T("跟随系统");
        if (tray != null)
        {
            var items = tray.ContextMenuStrip.Items;
            items[0].Text = T("打开 EC Sound"); items[1].Text = T("蓝牙设备管理"); items[2].Text = T("退出");
        }
    }
    void OpenLanguages(object sender, RoutedEventArgs args)
    {
        var menu = new ContextMenu { PlacementTarget = (Button)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, Background = System.Windows.Media.Brushes.White, Padding = new Thickness(6), BorderThickness = new Thickness(0) };
        for (int i = 0; i < locales.Length; i++)
        {
            int pick = i; var option = new MenuItem { Header = ((ComboBoxItem)Languages.Items[i]).Content, IsChecked = i == Languages.SelectedIndex, Padding = new Thickness(10, 6, 12, 6) };
            option.Click += (_, _) => Languages.SelectedIndex = pick; menu.Items.Add(option);
        }
        menu.IsOpen = true;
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

