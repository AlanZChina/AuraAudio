using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
public partial class Aura
{
    static readonly Dictionary<string, string> LightPalette = new()
    {
        ["#131315"] = "#F5F5F7",
        ["#1A1A1D"] = "#E9EAEE",
        ["#202023"] = "#FFFFFF",
        ["#222225"] = "#FFFFFF",
        ["#242425"] = "#FFFFFF",
        ["#242428"] = "#FFFFFF",
        ["#2A2A2E"] = "#FFFFFF",
        ["#2B2B2F"] = "#FFFFFF",
        ["#303034"] = "#ECEEF2",
        ["#353432"] = "#FFFFFF",
        ["#37373C"] = "#F1F2F6",
        ["#39393C"] = "#E4E4E6",
        ["#413A20"] = "#FFF1AF",
        ["#444448"] = "#DBDBDD",
        ["#48484C"] = "#D5D5D9",
        ["#56565C"] = "#BABAC1",
        ["#A6A6AE"] = "#57585F",
        ["#B6B6BB"] = "#5D5D68",
        ["#B8B8BE"] = "#54545D",
        ["#C2C2C5"] = "#FDFDFE",
        ["#C9C9D1"] = "#494952",
        ["#D4D4DD"] = "#29292C",
        ["#DDDEE3"] = "#303037",
        ["#E0E0E4"] = "#43434B",
        ["#E1E1E6"] = "#212126",
        ["#E8E8EB"] = "#282834",
        ["#EEEEF1"] = "#27272C",
        ["#F6F6F7"] = "#161618",
        ["#F8F8F8"] = "#18181A",
        ["#FFDB40"] = "#171719",
        ["#FFD83D"] = "#6D5200",
        ["#FFDA41"] = "#765400",
        ["#FFD739"] = "#6D5200",
        ["#151517"] = "#F1F2F4"
    };
    static bool light;
    int theme;
    static string Shade(string hex) => light ? LightPalette.GetValueOrDefault(hex, hex) : hex;
    void ThemeLabel()
    {
        ThemeButton.Content = (theme == 0 ? "◐  " : theme == 1 ? "☀  " : "☾  ") + T(new[] { "跟随系统", "白天", "夜间" }[theme]);
    }
    void InitTheme()
    {
        theme = Registry.GetValue(@"HKEY_CURRENT_USER\" + Preferences, "Theme", 0) is int n && n >= 0 && n <= 2 ? n : 0;
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("--day")) theme = 1;
        if (args.Contains("--night")) theme = 2;
        ApplyTheme();
        Activated += (_, _) => { if (theme == 0 && light != SystemLight() && !busy) { ApplyTheme(); Refresh(null, null); } };
    }
    static bool SystemLight() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is int v && v != 0;
    void ApplyTheme()
    {
        light = theme == 1 || (theme == 0 && SystemLight());
        foreach (var key in LightPalette.Keys) Resources["Z" + key[1..]] = Paint(key);
        Resources["HeaderColor"] = (Color)ColorConverter.ConvertFromString(light ? "#FFFFFF" : "#242425");
        Resources["HeaderEnd"] = (Color)ColorConverter.ConvertFromString(light ? "#FFEBA6" : "#FFD841");
        foreach (var b in bars) b.Fill = Paint(light ? "#9D7500" : "#FFD739");
        ThemeLabel();
    }
    void ToggleTheme(object sender, RoutedEventArgs e)
    {
        if (LangPopup.IsVisible) { LangPopup.Visibility = Visibility.Collapsed; return; }
        LangList.Children.Clear();
        LangPopup.Margin = new Thickness(0, 68, 240, 0);
        for (int i = 0; i < 3; i++)
        {
            int pick = i; bool chosen = theme == i;
            var option = new System.Windows.Controls.Button
            {
                Content = (chosen ? "✓    " : "      ") + T(new[] { "跟随系统", "白天", "夜间" }[i]),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Paint(chosen ? "#413A20" : "#2A2A2E"),
                Foreground = Paint(chosen ? "#FFDA41" : "#F8F8F8"),
                Margin = new Thickness(0, 1, 0, 1)
            };
            option.Click += (_, _) => { LangPopup.Visibility = Visibility.Collapsed; SelectTheme(pick); };
            LangList.Children.Add(option);
        }
        LangPopup.Visibility = Visibility.Visible;
    }
    void SelectTheme(int pick)
    {
        theme = pick;
        ApplyTheme();
        int codec = pending, freq = hz; bool changed = Save.IsEnabled; var key = id;
        Refresh(null, null);
        if (changed && id == key && monitor) { pending = codec; hz = freq; Frequencies(); Highlight(); }
        try { using var k = Registry.CurrentUser.CreateSubKey(Preferences); k.SetValue("Theme", theme); } catch { }
    }
}

