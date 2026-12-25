using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Games installed through Steam and Epic, read from the lists the two launchers keep on the disk.
public static class Games
{
    const string SteamLink = "steam://rungameid/";
    static string SteamFolder { get { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ?? ""; } }
    static string EpicFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); } }

    public static List<AppEntry> Installed() { return Steam(SteamFolder).Concat(Epic(EpicFolder)).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }

    static string Field(string text, string name) { return Regex.Match(text, "\"" + name + "\"\\s+\"(.*?)\"").Groups[1].Value; }
    // a launcher may be just writing its file; such a game is left out until the next look
    static IEnumerable<string> Texts(string folder, string pattern)
    {
        if (!Directory.Exists(folder)) yield break;
        foreach (string f in Directory.GetFiles(folder, pattern)) { string t; try { t = File.ReadAllText(f); } catch (IOException) { continue; } yield return t; }
    }

    public static List<AppEntry> Steam(string steam)
    {
        var games = new List<AppEntry>(); if (steam == "") return games;
        var folders = Texts(Path.Combine(steam, "steamapps"), "libraryfolders.vdf").SelectMany(t => Regex.Matches(t, "\"path\"\\s+\"(.*?)\"").Cast<Match>()).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));
        foreach (string t in folders.SelectMany(f => Texts(Path.Combine(f, "steamapps"), "appmanifest_*.acf")))
        {
            string id = Field(t, "appid"), name = Field(t, "name"); int state; int.TryParse(Field(t, "StateFlags"), out state);
            if (id != "" && name != "" && (state & 4) != 0 && !Regex.IsMatch(name, "^(Steamworks|Proton|Steam Linux)")) games.Add(new AppEntry { Name = name, Target = SteamLink + id }); // 4 = fully installed; the rest are Steam's own parts
        }
        return games;
    }

    public static List<AppEntry> Epic(string folder)
    {
        var games = new List<AppEntry>(); var js = new JavaScriptSerializer();
        foreach (string t in Texts(folder, "*.item"))
            try
            {
                dynamic g = js.DeserializeObject(t); if (!((object[])g["AppCategories"]).Contains("games")) continue;
                games.Add(new AppEntry { Name = g["DisplayName"], Target = "com.epicgames.launcher://apps/" + g["CatalogNamespace"] + "%3A" + g["CatalogItemId"] + "%3A" + g["AppName"] + "?action=launch&silent=true" });
            }
            catch (Exception) { } // not a game's file
        return games;
    }

    // small picture Steam keeps for each game, null = none
    public static string Picture(string target)
    {
        if (!target.StartsWith(SteamLink)) return null;
        string dir = Path.Combine(SteamFolder, @"appcache\librarycache", target.Substring(SteamLink.Length)); if (!Directory.Exists(dir)) return null;
        return Directory.GetFiles(dir, "*.jpg").FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f), "^[0-9a-f]{40}\\.jpg$"));
    }
}
