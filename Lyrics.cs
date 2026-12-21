using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

public partial class Aura
{
    static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 4000000 };
    CancellationTokenSource lookup;
    bool manual;
    string lookupState="";
    string attempted;
    static string Canon(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]", "");
    static async Task<string> SearchLyrics(string title, string artist, double duration, CancellationToken ct)
    {
        title = Regex.Replace(title, @"\s*[\[(](?:official (?:music )?(?:video|audio)|lyrics?|lyric video|audio|mv|hd|4k)[\])]\s*$", "", RegexOptions.IgnoreCase).Trim();
        artist = Regex.Replace(artist, @"\s*- Topic$", "", RegexOptions.IgnoreCase).Trim();
        var pair = Regex.Split(title, " [–—-] ");
        if (pair.Length == 2 && (artist.Length == 0 || Canon(artist).Replace("vevo","") == Canon(pair[0])))
            (artist,title) = (pair[0],pair[1]);
        if (Canon(title)=="" || Canon(artist)=="" || title.Length>160 || artist.Length>120) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get,"https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(artist));
        request.Headers.UserAgent.ParseAdd("EZSound/0.8.1 (https://github.com/AlanZChina/AuraAudio)");
        using var response = await client.SendAsync(request,ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        var hits = doc.RootElement.EnumerateArray().Where(x => Canon(x.GetProperty("trackName").GetString())==Canon(title) &&
            Canon(x.GetProperty("artistName").GetString())==Canon(artist) && x.GetProperty("syncedLyrics").ValueKind==JsonValueKind.String)
            .Select(x => (delta:Math.Abs(x.GetProperty("duration").GetDouble()-duration),body:x.GetProperty("syncedLyrics").GetString()))
            .Where(x=>duration<=0 || x.delta<=3).OrderBy(x=>duration>0?x.delta:0);
        return hits.FirstOrDefault().body;
    }
    void CancelLookup()
    {
        lookup?.Cancel(); lookup?.Dispose(); lookup=null; attempted=null;
    }
    void ResetLyrics()
    {
        CancelLookup(); manual=false; shownLine=int.MinValue; lookupState=""; lyrics.Clear(); Lyric.Text=Following.Text="";
    }
    void ChangeAuto(object s,RoutedEventArgs e)
    {
        try { using var key=Registry.CurrentUser.CreateSubKey(Preferences);key.SetValue("AutoLyrics",AutoLrc.IsChecked==true?1:0); } catch {}
        if(!manual) ResetLyrics();
        ReadSong();
    }
    async void MatchLyrics(string title,string artist,double duration)
    {
        if(!Player.IsVisible || WindowState==WindowState.Minimized || manual || lyrics.Count>0 || AutoLrc.IsChecked!=true ||
            attempted==track || Environment.GetCommandLineArgs().Contains("--preview")) return;
        attempted=track; lookupState=T("正在匹配同步歌词…");
        var ct=(lookup=new CancellationTokenSource()).Token;
        try
        {
            await Task.Delay(650,ct);
            var body=await SearchLyrics(title??"",artist??"",duration,ct);
            if(ct.IsCancellationRequested)return;
            if(body!=null)lyrics.AddRange(ParseLrc(body.Split('\n')));
            lookupState=lyrics.Count==0?T("未找到同步歌词，可导入 LRC"):"";
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested) {}
        catch(Exception) { if(!ct.IsCancellationRequested)lookupState=T("歌词获取失败，请重开自动歌词或导入 LRC"); }
    }
}
