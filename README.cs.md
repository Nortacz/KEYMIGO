<div align="center">

[English](README.md) · **Čeština**

![KEYMIGO](docs/uvod.png)

**[⬇ Stáhnout KEYMIGO](../../releases/latest)** (Windows)

by **Jakub Linart**

</div>

# KEYMIGO

Aplikace pro Windows, která z levného makro padu **HCY-K006** (6 tlačítek a kolečko) udělá pořádný ovládací panel. Příkazy si na tlačítka přetáhneš myší, každé svítí svou barvou a vypnutý mikrofon poznáš podle červené.

**KEYMIGO umí česky i anglicky.** Na českých a slovenských Windows se zapne česky, jinde anglicky, a jazyk kdykoli přepneš tlačítkem dole.

[![Přehrát video o KEYMIGO, 48 sekund se zvukem](docs/video-cs.gif)](video/KEYMIGO-cs.mp4)

![Hlavní okno, vypnutý mikrofon svítí červeně](docs/hlavni.png)

## Co umí

- **Příkazy na tlačítka.** Spustí program, hru, složku nebo web a pošle libovolnou klávesovou zkratku. Přetáhneš je ze seznamu, nebo na tlačítko pustíš soubor z plochy.
- **Profily.** Jedním tlačítkem přepneš celou sadu a s ní i barvy.
- **Světla.** Každé tlačítko má vlastní barvu a umí ji po zmáčknutí změnit. Jas světel si nastavíš posuvníkem.
- **Světelné efekty.** Místo barev tlačítek může v profilu běžet jeden z deseti efektů přes celý pad: vlna, duha, hvězdy, déšť, meteor a další. Vybereš si efekt i jeho rychlost.
- **Mikrofon.** Zapíná se a vypíná jedním tlačítkem. Když je vypnutý, svítí červeně.
- **Ztlumení jednoho kanálu.** Tlačítko ztlumí v Sonaru jen hru, Discord, hudbu nebo Aux a svítí červeně, dokud zvuk zase nezapneš.
- **Kolečko.** Mění hlasitost MASTER v SteelSeries Sonar, nebo jen hry, Discordu či hudby. V každém profilu mu můžeš dát jiné příkazy: na otočení doleva, doprava a na zmáčknutí.
- **Zvuky.** Smích, potlesk, badumtsss, víření bubnů, píšťala, klakson a tvoje vlastní soubory. Přes Sonar je uslyší i ostatní v hovoru nebo ve streamu.
- **OBS Studio.** Spustí a zastaví nahrávání a přepíná scény. Tlačítko svítí červeně, jen když se opravdu nahrává.
- **Kamery v OBS.** Tlačítka jako na malém střihačském pultu: jedním dáš kameru do předstřihu (zelená), druhým na ni hned střihneš (červená ve vysílání). Kamery 1 až 3 jsou první tři scény v seznamu OBS.
- **Zprávy na Discordu.** Když ti někdo napíše přímo, tlačítko Discordu pomalu bliká, dokud se na něj nepodíváš. Kanály ho nerozblikají. Nejdřív je potřeba [krátké nastavení](#propojení-s-discordem).
- **Tahák.** Na obrazovce ukáže, co které tlačítko dělá.
- **Zálohy.** Nastavení se zálohuje samo a poslední změnu vrátíš přes Ctrl + Z.

![Profil se zvuky a nahráváním v OBS](docs/zvuky.png)

![Profil se světelným efektem a nabídka efektů](docs/svetla.png)

![Tahák, který se ukáže přes ostatní okna](docs/tahak.png)

## Co potřebuješ

- **Makro pad HCY-K006** připojený kabelem. KEYMIGO zná verzi s označením USB `36ae:246f`, jiné pady nepozná.
- **Windows 10 nebo 11.** Vyzkoušené je to jen na Windows 11.
- **SteelSeries GG se Sonarem** pro hlasitost, mikrofon a zvuky do hovoru. Ostatní věci fungují i bez něj.

## Instalace

1. Stáhni `KEYMIGO-Setup.exe` z [Releases](../../releases/latest) a spusť ho.
2. Program nemá placený podpis, takže Windows nejspíš ukážou modré okno „Systém Windows ochránil váš počítač“. Klikni na **Další informace** a **Přesto spustit**.
3. KEYMIGO se nainstaluje do Program Files a Windows se zeptá na povolení. Když nejsi správce počítače, vyber jinou složku, třeba v dokumentech.

Když vyjde nová verze, ukáže KEYMIGO vlevo dole tlačítko **Aktualizovat**. Klikni na něj, verze se stáhne odsud a nainstaluje. Tlačítka a barvy zůstanou. Verze do 1.8.2 to ještě neumí, u nich stáhni novou instalačku a spusť ji.

## Zvuky do Discordu a OBS

V Discordu i v OBS nastav jako mikrofon **SteelSeries Sonar - Microphone**. Když máš mikrofon vypnutý, zvuky slyšíš jen ty.

## Propojení s OBS

V OBS otevři **Nástroje → Nastavení WebSocket serveru** a zaškrtni **Povolit WebSocketový server**. Heslo nikam nepřepisuješ, KEYMIGO si ho přečte z nastavení OBS v tomhle počítači a nikam ho neukládá.

## Propojení s Discordem

Tlačítko, které spouští Discord, umí upozornit na přímou zprávu. Deset vteřin pomalu bliká svojí barvou, pak půl minuty svítí červeně, a tak pořád dokola, dokud Discord neotevřeš. Funguje to, i když je Discord jen schovaný u hodin. Zprávy v kanálech a ve skupinách nechává být.

Discord k tomu pustí jen aplikaci, kterou si u něj sám založíš. Stačí to udělat jednou:

1. Otevři [Discord Developer Portal](https://discord.com/developers/applications) a přihlas se. Kdyby ti ukázal dotazník, můžeš ho přeskočit.
2. Klikni na **New Application**, pojmenuj ji třeba KEYMIGO a potvrď.
3. Vlevo otevři **OAuth2**, zapni **Public Client**, do **Redirects** přidej `http://localhost` a ulož změny.
4. Na stejné stránce zkopíruj **Client ID**. **Client Secret** KEYMIGO nepotřebuje, nikomu ho nedávej.
5. V KEYMIGO klikni na tlačítko Discordu, dole zaškrtni **Zablikat, když přijde přímá zpráva** a vlož Client ID do políčka.
6. Discord se zeptá, jestli to povoluješ. Potvrď to v jeho okně a vpravo dole v KEYMIGO se objeví **Discord: připojeno**.

Připojení může trvat i půl minuty. Když se to nepřipojí ani potom, zkontroluj krok 3 a pak volbu v KEYMIGO odškrtni a znovu zaškrtni.

Discord posílá s oznámením i text zprávy. KEYMIGO ho nikam neukládá ani neposílá, zajímá ho jen to, že přišla přímá zpráva. Povolení leží zašifrované v tvém počítači a smaže se, když volbu odškrtneš.

## Co dělá s padem a s počítačem

- Pad má vlastní paměť na profily. KEYMIGO používá jen poslední, šestý, a prvních pět nechá být.
- Když aplikaci ukončíš, vrátí padu původní světla i profil.
- Když otevřeš jeho okno, zeptá se GitHubu, jestli je novější verze. Když zapneš upozornění na zprávy, obnovuje si na internetu povolení od Discordu. Jinak se na internet nepřipojuje a nic o tobě nikam neposílá. Mluví jen se Sonarem, OBS a Discordem přímo v počítači.
- Nastavení leží v souboru `nastaveni.json` ve složce `%LOCALAPPDATA%\KEYMIGO`, nebo vedle aplikace, když ji nainstaluješ mimo Program Files. Odinstalace ho tam nechá.

## Co ještě není vyzkoušené

Střih mezi dvěma kamerami funguje v opravdovém OBS, zbytek ovládání OBS prošel jen zkouškou s náhradním programem, který se jako OBS chová. Zvuky nebyly vyzkoušené v opravdovém hovoru na Discordu. Když něco zlobí, napiš to do [Issues](../../issues).

## Sestavení ze zdrojového kódu

Nic se neinstaluje, stačí překladač, který už ve Windows je:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Skript sestaví `KEYMIGO.exe`, spustí jeho vlastní kontrolu a připraví `instalacka\KEYMIGO-Setup.exe`.

## Autor a poděkování

Vytvořil **Jakub Linart**. Kód vznikal s pomocí Claude Code.

Zvuky jsou vystřižené z volně použitelných nahrávek z Freesoundu. Pod licencí [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/): smích [Laugh Track 1](https://freesound.org/s/395410/) (LittleRainySeasons), potlesk [applause big crowd](https://freesound.org/s/124023/) (Kyster) a klakson [Bike Horn double toot](https://freesound.org/s/27882/) (Stickinthemud), všechny zkrácené a hlasitostně srovnané. Pod CC0 1.0: bubny [1](https://freesound.org/s/201211/), [2](https://freesound.org/s/165523/) a [3](https://freesound.org/s/431813/). [Píšťala](https://archive.org/details/Red_Library_Bells_Horns_Whistles) je z archive.org, taky pod CC0 1.0.

KEYMIGO není produkt výrobce padu ani firem SteelSeries, OBS, Discord nebo Mozilla. Jejich názvy a loga patří jim.
