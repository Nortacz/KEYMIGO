using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Text.RegularExpressions;
using System.Windows.Markup;

// The texts in the code are Czech; here is their English. What is stored in the settings stays Czech and is translated only on the screen.
// build.ps1 stops when a Czech text is missing here.
public static class Lang
{
    public static bool English;
    // as chosen in the settings; who starts KEYMIGO for the first time gets Czech only on a Czech or Slovak Windows
    public static void Pick(string settings)
    {
        try { var s = Settings.Load(settings); English = s != null ? s.English : !new[] { "cs", "sk" }.Contains(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); } catch (Exception) { }
    }
    public static bool Knows(string cs) { return Table.ContainsKey(cs); }
    public static string T(string cs) { string en; return English && cs != null && Table.TryGetValue(cs, out en) ? en : cs; }
    // a shortcut like "Ctrl + Mezerník"
    public static string Keys(string combo) { return string.Join(" + ", combo.Split(new[] { " + " }, StringSplitOptions.None).Select(T)); }
    // a window with its texts in the right language
    public static object Page(string xaml)
    {
        using (var x = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(xaml)))
            return XamlReader.Parse(Regex.Replace(x.ReadToEnd(), "\\b(Text|Content|ToolTip|AutomationProperties\\.Name|Title)=\"([^\"{][^\"]*)\"", m => m.Groups[1].Value + "=\"" + (English ? SecurityElement.Escape(T(m.Groups[2].Value)) : m.Groups[2].Value) + "\""));
    }

    static readonly Dictionary<string, string> Table = new Dictionary<string, string> {
        // the main window
        {"English", "Čeština"}, {"Switch KEYMIGO to English", "Přepnout KEYMIGO do češtiny"},
        {"Vrátit změnu", "Undo"}, {"Zálohy", "Backups"}, {"Vrátit tlačítka a barvy z dřívějška nebo je uložit do souboru", "Bring back earlier keys and colours, or save them to a file"},
        {"Kliknutím změníš barvu loga", "Click to change the colour of the logo"}, {"KEYMIGO, změnit barvu loga", "KEYMIGO, change the colour of the logo"},
        {"Připojit znovu", "Reconnect"}, {"Kliknutím zjistíš, jestli je nová verze", "Click to check for a new version"}, {"Spouštět s Windows", "Start with Windows"},
        {"Vyprázdnit", "Clear"}, {"Zmáčknout", "Press"}, {"Vybrat", "Browse"}, {"Na který profil", "To which profile"},
        {"Klikni na tlačítko a vyber, co má dělat. Nebo na něj přetáhni program, složku či odkaz, třeba z plochy.", "Click the key and choose what it does. Or drag a program, a folder or a link onto it, for example from the desktop."},
        {"Vlastní název", "Custom name"}, {"Zablikat, když přijde přímá zpráva", "Blink when a direct message comes"}, {"Jen zprávy od jednotlivých lidí, kanály nikdy", "Only messages from single people, never from channels"},
        {"Návod", "Guide"}, {"Jak si v Discordu založit vlastní aplikaci", "How to create your own application in Discord"}, {"Client ID tvojí aplikace v Discordu", "Client ID of your Discord application"},
        {"Barva tlačítka", "Key colour"}, {"Jen blikne", "Just a flash"}, {"Jinak svítí až do dalšího stisku", "Otherwise it stays lit until the next press"},
        {"Barva", "Colour"}, {"Sytost", "Saturation"}, {"Jas", "Brightness"}, {"Barva celého profilu", "Profile colour"}, {"Název profilu", "Profile name"}, {"Smazat profil", "Delete profile"},
        {"Světla profilu", "Profile lights"}, {"Barvy tlačítek, nebo světelný efekt přes celou klávesnici", "Key colours, or a light effect across the whole pad"}, {"Rychlost", "Speed"},
        {"Hlasitost v Sonaru", "Volume in Sonar"}, {"Posun po snímcích", "Frame by frame"}, {"Otočit směr", "Reverse"}, {"Jas světel", "Brightness of the lights"},
        {"Zhasínat samo", "Auto off"}, {"Když u počítače 10 minut nikdo není. Rozsvítí se hned, jak se někdo vrátí.", "When nobody is at the computer for 10 minutes. The lights come back as soon as somebody returns."},
        {"Hledat příkaz", "Find a command"}, {"+  Přidat aplikaci", "+  Add an app"}, {"Zpět na seznam", "Back to the list"}, {"Hledat aplikaci", "Find an app"}, {"Vybrat z disku", "Choose from disk"},

        // places and names
        {"KEYMIGO: tahák", "KEYMIGO: cheat sheet"}, {"Tlačítko ", "Key "}, {"Kolečko doprava", "Knob right"}, {"Kolečko doleva", "Knob left"}, {"Zmáčknutí kolečka", "Knob press"},
        {"Bez názvu", "No name"}, {"Hlavní", "Main"}, {"Stažené soubory", "Downloads"}, {"Prázdné", "Empty"}, {"Mikrofon", "Microphone"}, {"Ztlumit: ", "Mute: "}, {"Ztlumit:", "Mute:"}, {"Ztlumeno:", "Muted:"},
        {"Tahák", "Cheat sheet"}, {"Nahrávat", "Record"}, {"Kamera ", "Camera "}, {"Ztlumit", "Mute"}, {"Hlasitost +", "Volume +"}, {"Hlasitost −", "Volume −"}, {"Přehrát zvuk", "Play a sound"},
        {"Na ", "To "}, {"smazaný profil", "a deleted profile"}, {"Otevřít složku", "Open a folder"}, {"Otevřít web", "Open a website"}, {"Vlastní zkratka", "Custom shortcut"},
        {"Hra", "Game"}, {"Hudba", "Music"}, {"Snímky", "Frames"}, {"Vlastní", "Custom"}, {"Ticho", "Silent"}, {"Kolečko", "Knob"}, {"Doprava: ", "Right: "}, {"Doleva: ", "Left: "}, {"Stisk: ", "Press: "},
        {"Snímek vpřed", "Next frame"}, {"Snímek zpět", "Previous frame"}, {"Přehrát / pauza", "Play / pause"}, {"Mezerník", "Space"}, {"Čárka", "Comma"}, {"Tečka", "Period"},
        {"Zelená", "Green"}, {"Modrá", "Blue"}, {"Fialová", "Purple"}, {"Oranžová", "Orange"}, {"Bílá", "White"}, {"Zhasnuto", "Off"}, {"Červená", "Red"}, {"Vlastní barva", "Custom colour"},
        {"A, bílá nožka", "A, white leg"}, {"B, tyrkysová nožka", "B, turquoise leg"}, {"C, tlumená zelená nožka", "C, soft green leg"}, {"D, celé v přechodu", "D, all in a gradient"},
        {"Barvy tlačítek", "Key colours"}, {"Vlna", "Wave"}, {"Vlna nahoru a dolů", "Wave up and down"}, {"Duha", "Rainbow"}, {"Dýchání", "Breathing"}, {"Hvězdy", "Stars"}, {"Déšť", "Rain"},
        {"Kruhy po stisku", "Ripples on press"}, {"Kruhy ve tmě", "Ripples in the dark"}, {"Jen zmáčknuté", "Only pressed keys"},

        // the list of commands
        {"Systém", "System"}, {"Přepnout profil", "Switch profile"}, {"Ukáže, co které tlačítko dělá", "Shows what each key does"}, {"Výstřižek", "Screen snip"}, {"Ukázat plochu", "Show the desktop"}, {"Zamknout počítač", "Lock the computer"},
        {"Zvuk a Sonar", "Sound and Sonar"}, {"Vypnutý svítí červeně", "Red while it is off"}, {"Hudba: přehrát / pauza", "Music: play / pause"}, {"Hudba: další skladba", "Music: next track"},
        {"Kolečko: hra", "Knob: game"}, {"Kolečko: Discord", "Knob: Discord"}, {"Kolečko: hudba", "Knob: music"}, {"Ztlumit: hra", "Mute: game"}, {"Ztlumit: Discord", "Mute: Discord"}, {"Ztlumit: hudba", "Mute: music"}, {"Ztlumit: aux", "Mute: aux"},
        {"Kanál ", "Channel "}, {", ztlumený svítí červeně", ", red while muted"}, {"Zvuky", "Sounds"}, {"Vlastní zvuk", "Custom sound"}, {"Vybereš ho ze souboru", "You choose a file"},
        {"Smích", "Laughter"}, {"Potlesk", "Applause"}, {"Víření bubnů", "Drum roll"}, {"Píšťala", "Slide whistle"}, {"Klakson", "Horn"}, {"Hry", "Games"},
        {"Nahrávat: začít a skončit", "Record: start and stop"}, {"Červená svítí, když se opravdu nahrává", "Red when it is really recording"},
        {"Předstřih: kamera ", "Preview: camera "}, {"Zelená svítí v předstřihu", "Green in preview"}, {"Střih: kamera ", "Cut: camera "}, {"Červená svítí ve vysílání", "Red on air"}, {"Scéna: ", "Scene: "},
        {"Nový příkaz", "New command"}, {"Vlastní zkratka pro tenhle program", "A shortcut for this program"}, {"Spustit ", "Start "},
        {"Střih", "Cut"}, {"Smazat i mezeru", "Ripple delete"}, {"Zpět", "Undo"}, {"Značka", "Marker"}, {"Přichytávání", "Snapping"}, {"Uložit projekt", "Save project"},
        {"Nový panel", "New tab"}, {"Zavřít panel", "Close tab"}, {"Vrátit zavřený panel", "Reopen closed tab"}, {"Anonymní okno", "Private window"}, {"Ztlumit mikrofon", "Mute microphone"}, {"Ztlumit všechno", "Deafen"},
        {"Celá obrazovka", "Full screen"}, {"Paleta příkazů", "Command palette"}, {"Uložit", "Save"}, {"Kopírovat", "Copy"}, {"Přesunout", "Move"}, {"Nová složka", "New folder"}, {"Přejmenovat", "Rename"}, {"Průzkumník souborů", "File Explorer"},
        {"Nic takového v seznamu není. Zkus přidat aplikaci.", "Nothing like that in the list. Try adding an app."}, {", rozbalené", ", expanded"}, {", sbalené", ", collapsed"},
        {"Přidat hru", "Add a game"}, {"Vyber hru, kterou chceš mít ve skupině Hry.", "Choose a game for the group Games."}, {"Odebrat ze seznamu", "Remove from the list"}, {" už v seznamu není. Tlačítka, která ho používají, zůstala.", " is no longer in the list. Keys that use it stay."},
        {"Odebrat ze skupiny Hry", "Remove from the group Games"}, {"Odebrat ", "Remove "}, {" už ve skupině Hry není. Na tlačítkách zůstala.", " is no longer in the group Games. It stays on the keys."},
        {"Hry ze Steamu a Epicu, pod nimi vše ostatní", "Games from Steam and Epic, everything else below"}, {"Aplikace v počítači", "Apps on this computer"}, {"Takovou aplikaci tu nevidím. Zkus ji vybrat z disku.", "No such app here. Try choosing it from disk."},
        {" je ve skupině Hry. Přetáhni ji odtud na tlačítko.", " is in the group Games. Drag it from there onto a key."}, {"Aplikace ", "The app "}, {" je v seznamu. Teď z ní přetáhni příkaz na tlačítko.", " is in the list. Now drag one of its commands onto a key."},

        // editing a key
        {"Spustit program", "Start a program"}, {"Vyber program. ", "Choose a program. "}, {" ho pak spustí.", " will start it."}, {"Klávesová zkratka", "Keyboard shortcut"}, {"Vypnout a zapnout mikrofon", "Turn the microphone on and off"}, {"Tahák: co které tlačítko dělá", "Cheat sheet: what each key does"},
        {"Vymazat", "Clear"}, {"Vymazat ", "Clear "}, {"Podle profilu", "Same as profile"}, {"Beze změny", "No change"}, {"Který zvuk", "Which sound"}, {"Která složka", "Which folder"}, {"Adresa webu", "Web address"}, {"Které klávesy (klikni a zmáčkni je)", "Which keys (click and press them)"}, {"Který program", "Which program"},
        {"Barva vypnutého mikrofonu", "Colour when the microphone is off"}, {"Barva ztlumeného zvuku", "Colour when muted"}, {"Barva při nahrávání", "Colour when recording"}, {"Barva, když zvuk hraje", "Colour while the sound plays"}, {"Barva ve vysílání", "Colour on air"}, {"Barva v předstřihu", "Colour in preview"}, {"Barva po zmáčknutí", "Colour after a press"},
        {"Upravuješ tlačítko ", "You are editing key "}, {". Zmáčkni ho znovu a spustí se.", ". Press it again to run it."}, {" je prázdné. Vyber mu něco ze seznamu vpravo.", " is empty. Choose something for it from the list on the right."},
        {"Příkazy jsou prohozené.", "The commands are swapped."}, {"Tohle na tlačítko nejde: ", "This cannot go on a key: "}, {": vloženo. ", ": done. "}, {") je vymazané. Zpátky ho dáš přes Vrátit změnu.", ") is cleared. Undo brings it back."},
        {"Teď na velké klávesnici zmáčkni zkratku, která se má uložit.", "Now press the shortcut on your keyboard."}, {"Vyber dole zvuk ze souboru.", "Choose a sound file below."}, {"Doplň dole, co se má otevřít.", "Fill in below what should open."},
        {"Tuhle klávesu uložit neumím.", "This key cannot be used."}, {"Uložená zkratka: ", "Saved shortcut: "}, {"Která složka se má otevřít?", "Which folder should open?"}, {"Vyber zvuk", "Choose a sound"}, {"Vyber program", "Choose a program"}, {"Programy|*.exe;*.lnk", "Programs|*.exe;*.lnk"}, {"Zvuky|", "Sounds|"},
        {"Po zmáčknutí se barva nezmění.", "The colour will not change after a press."}, {"Po zmáčknutí jen krátce blikne.", "It only flashes after a press."}, {"Po zmáčknutí změní barvu, dalším stiskem se vrátí.", "It changes colour after a press, the next press brings it back."},
        {"Posouvej a koukej na klávesnici, barva se mění rovnou.", "Move the sliders and watch the pad, the colour changes right away."}, {"Klikej a koukej na klávesnici, světla se mění rovnou.", "Click and watch the pad, the lights change right away."},
        {"V tomhle profilu svítí barvy tlačítek.", "This profile shows the colours of its keys."}, {". Barvy tlačítek teď v tomhle profilu neuvidíš, ani červený mikrofon.", ". You will not see the key colours in this profile now, nor the red microphone."},
        {"Kolečko teď posouvá video po snímcích.", "The knob now moves a video frame by frame."}, {"Kolečko teď mění hlasitost.", "The knob now changes the volume."}, {"Jas světel: ", "Brightness: "}, {"+  Nový profil", "+  New profile"}, {"Profil ", "Profile "},
        {"Smazat profil ", "Delete the profile "}, {" i s jeho tlačítky?", " and all its keys?"}, {"Logo ", "Logo "}, {". Dalším kliknutím přepneš na další.", ". Click again for the next one."},
        {"Klikni na prázdné tlačítko, nebo na některé přetáhni program či složku z plochy.", "Click an empty key, or drag a program or a folder from the desktop onto one."}, {"Klávesy ", "The keys "}, {" už používá jiný program, část tlačítek nebude fungovat.", " are used by another program, some keys of the pad will not work."},

        // pressing a key
        {"Zvuk", "Sound"}, {" nejde přepnout, Sonar ", " cannot be switched, Sonar: "}, {"Kolečko teď ovládá: ", "The knob now controls: "}, {"Tenhle profil už neexistuje. Vyber jiný dole.", "This profile no longer exists. Choose another one below."},
        {"Tlačítku chybí zkratka. Nastav ji dole.", "The key has no shortcut. Set it below."}, {"Zkratka ", "The shortcut "}, {" jde do programu, který je zrovna vpředu. Vyzkoušej ji přímo tlačítkem na klávesnici.", " goes to the program in front. Try it with the real key on the pad."},
        {"Tlačítku chybí zvuk. Vyber ho dole.", "The key has no sound. Choose one below."}, {"Zvuk neexistuje: ", "The sound does not exist: "}, {"Tlačítku chybí složka. Vyber ji dole.", "The key has no folder. Choose one below."}, {"Složka neexistuje: ", "The folder does not exist: "},
        {"Adresa webu není správně: ", "The web address is not right: "}, {"Spouštím ", "Starting "}, {": nejde spustit (", ": cannot start ("}, {" vypnutý", " off"}, {"vypnutý", "off"}, {"zapnutý", "on"}, {"ztlumeno", "muted"}, {" (ztlumeno)", " (muted)"}, {" (nová zpráva)", " (new message)"}, {" (Sonar neběží)", " (Sonar is not running)"},
        {"Zvuk slyšíš jen ty, mikrofon ze Sonaru nevidím.", "Only you hear the sound, the Sonar microphone is missing."}, {"Tenhle zvuk přehrát neumím: ", "This sound cannot be played: "},

        // Sonar, OBS, Discord, the pad
        {"hledám", "searching"}, {"připojuji se", "connecting"}, {"připojeno", "connected"}, {"neběží", "not running"}, {"nepřipojeno", "not connected"}, {"Sonar neběží", "Sonar is not running"}, {"neběží, zapni SteelSeries GG", "not running, start SteelSeries GG"}, {"je v režimu Streamer, ten apka neumí", "it is in Streamer mode, which KEYMIGO does not support"}, {"hlásí cizí adresu", "it reports a foreign address"},
        {"přepnuto jiným programem", "switched by another program"}, {"neodpovídá (", "not answering ("}, {"nepřepnula profil", "the profile did not switch"}, {"neuložila tlačítka", "the keys were not saved"}, {"bez odpovědi", "no answer"}, {"Připojuju klávesnici.", "Connecting the pad."},
        {"OBS neběží", "OBS is not running"}, {"Zapni OBS a zmáčkni to znovu.", "Start OBS and press it again."}, {"KEYMIGO se k OBS nemůže připojit.", "KEYMIGO cannot connect to OBS."}, {"V OBS na ni chybí scéna.", "OBS has no scene for it."}, {"zapni v něm WebSocket server", "turn on its WebSocket server"}, {"nejde připojit", "cannot connect"},
        {"Jednou v OBS zapni: Nástroje, Nastavení WebSocket serveru, Povolit WebSocketový server.", "Do this once in OBS: Tools, WebSocket Server Settings, Enable WebSocket server."}, {"OBS nestřihlo.", "OBS did not cut."}, {"OBS nahrávání nespustilo.", "OBS did not start recording."}, {"OBS nezapnulo studiový režim.", "OBS did not turn on studio mode."}, {"Tuhle scénu v OBS nevidím.", "OBS has no such scene."},
        {"Kdyby se Discord zeptal, jestli to KEYMIGO smí vědět, potvrď to v jeho okně.", "If Discord asks whether KEYMIGO may know this, confirm it in its window."}, {"Tlačítko Discordu už blikat nebude.", "The Discord key will not blink any more."}, {"Vlož Client ID svojí aplikace v Discordu. Jak ho získat, ukáže Návod.", "Paste the Client ID of your Discord application. The Guide shows how to get it."},
        {"Tohle není Client ID. Má 17 až 20 číslic a nic jiného.", "This is not a Client ID. It has 17 to 20 digits and nothing else."}, {"chybí Client ID", "Client ID is missing"}, {"čeká na povolení", "waiting for permission"}, {"nepovolil to (", "not allowed ("}, {"), zaškrtni to znovu", "), tick the option again"}, {"nejde připojit (", "cannot connect ("}, {"odmítl spojení: ", "connection refused: "},

        // settings and backups
        {"Poslední změna je vrácená.", "The last change is undone."}, {"Záloha se neuložila: ", "The backup was not saved: "}, {"Tohle není záloha KEYMIGO: ", "This is not a KEYMIGO backup: "}, {"Vrátit, jak to bylo ", "Go back to "}, {"Tlačítka a barvy jsou jako ", "Keys and colours are as on "}, {". Zpátky je dáš přes Vrátit změnu.", ". Undo brings the others back."},
        {"Poslední stav je zálohovaný, starší tu zatím není", "The present state is backed up, there is no older one yet"}, {"Uložit zálohu do souboru", "Save a backup to a file"}, {"Kam uložit zálohu", "Where to save the backup"}, {"KEYMIGO záloha ", "KEYMIGO backup "}, {"Záloha KEYMIGO|*.json", "KEYMIGO backup|*.json"}, {"Záloha je uložená: ", "The backup is saved: "},
        {"Načíst zálohu ze souboru", "Load a backup from a file"}, {"Vyber zálohu", "Choose a backup"}, {"Záloha je načtená. Zpátky to dáš přes Vrátit změnu.", "The backup is loaded. Undo takes it back."},
        {"Nastavení se neuložilo: ", "The settings were not saved: "}, {"Nastavení se nedalo přečíst, vrátil jsem zálohu z ", "The settings could not be read, so this is the backup from "}, {"Zvuky se nepodařilo připravit: ", "The sounds could not be prepared: "},
        {"KEYMIGO se zapne samo se startem Windows, schované u hodin.", "KEYMIGO will start with Windows, hidden by the clock."}, {"KEYMIGO se už samo zapínat nebude.", "KEYMIGO will no longer start by itself."}, {"KEYMIGO běží dál", "KEYMIGO is still running"}, {"Tlačítka fungují, dokud je tu ikona. Vypneš ji pravým tlačítkem a Ukončit.", "The keys work as long as this icon is here. Right-click it and choose Quit to close it."}, {"Otevřít", "Open"}, {"Ukončit", "Quit"}, {"KEYMIGO se zastavilo: ", "KEYMIGO stopped: "},

        // updates and the installer
        {"Aktualizovat", "Update"}, {"Aktualizovat na ", "Update to "}, {"Verze ", "Version "}, {"Dívám se na GitHub, jestli není nová verze.", "Looking on GitHub for a new version."}, {"Stahuju KEYMIGO ", "Downloading KEYMIGO "}, {" z GitHubu.", " from GitHub."}, {"Stažení se nepovedlo: ", "The download failed: "}, {"soubor z GitHubu není celý, zkus to znovu.", "the file from GitHub is not complete, try again."},
        {"Je tu nová verze ", "There is a new version, "}, {". Klikni na Aktualizovat, tlačítka ti zůstanou.", ". Click Update, your keys will stay."}, {"Aktualizuju, KEYMIGO se za chvilku samo zapne.", "Updating, KEYMIGO will start again in a moment."}, {"Aktualizace se nespustila: ", "The update did not start: "}, {"GitHub teď neodpovídá. Zkontroluj internet a zkus to znovu.", "GitHub is not answering now. Check the internet and try again."}, {"Máš nejnovější verzi ", "You have the newest version, "},
        {"Hotovo, máš KEYMIGO ", "Done, you have KEYMIGO "}, {"Aktualizace se nepovedla: ", "The update failed: "}, {"Instalace KEYMIGO", "KEYMIGO installation"},
        {"Nainstaluje KEYMIGO do tohohle počítače. Když už ho máš spuštěné, tvoje tlačítka se přenesou. Do Program Files se Windows zeptá na povolení, klikni na Ano.", "Installs KEYMIGO on this computer. If it is already running, your keys come along. For Program Files, Windows asks for permission, click Yes."},
        {"Složka", "Folder"}, {"Změnit", "Change"}, {"Spouštět s Windows (schované u hodin)", "Start with Windows (hidden by the clock)"}, {"Zástupce na ploše", "Desktop shortcut"}, {"Nainstalovat", "Install"}, {"Nainstalovat znovu", "Install again"}, {"Teď máš verzi ", "You have version "}, {". Tlačítka, barvy a profily zůstanou.", ". Your keys, colours and profiles will stay."},
        {"Kam KEYMIGO nainstalovat?", "Where should KEYMIGO be installed?"}, {"Vyber složku, kam se má KEYMIGO nainstalovat.", "Choose a folder for KEYMIGO."}, {"Do téhle složky nejde zapisovat. Vyber jinou.", "This folder cannot be written to. Choose another one."}, {"Nepovedlo se to: ", "It did not work: "}, {"Do Program Files se nepodařilo zapsat.", "Program Files could not be written to."}, {"Bez povolení od Windows to do Program Files nejde. Zkus to znovu a klikni na Ano.", "Program Files need the permission from Windows. Try again and click Yes."},
        {"KEYMIGO běží a nejde vypnout. Klikni na něj u hodin pravým tlačítkem, dej Ukončit a zkus to znovu.", "KEYMIGO is running and cannot be closed. Right-click it by the clock, choose Quit and try again."}, {"Odinstalovat KEYMIGO?\n\nNastavení tlačítek zůstane uložené v této složce, kdyby se ještě hodilo:\n", "Uninstall KEYMIGO?\n\nThe settings of your keys stay in this folder in case you need them again:\n"}, {"Odinstalování se nepovedlo: ", "Uninstalling failed: "},
    };
}
