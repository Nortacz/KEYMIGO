<div align="center">

**English** · [Čeština](README.cs.md)

![KEYMIGO](docs/uvod.png)

**[⬇ Download KEYMIGO](../../releases/latest)** (Windows)

by **Jakub Linart**

</div>

# KEYMIGO

A Windows app that turns the inexpensive **HCY-K006** macro pad (6 keys and a knob) into a proper control deck. Drag commands onto the keys, give each one its own colour, and see at a glance that your microphone is off, because its key turns red.

**KEYMIGO is in Czech by default**, so you will see Czech inside the program in the video and pictures below too. There is no other language for now.

[![Play the KEYMIGO video, 48 seconds with sound](docs/video-en.gif)](video/KEYMIGO-en.mp4)

![Main window, a muted microphone glows red](docs/hlavni.png)

## What it does

- **Commands on keys.** Start a program, a game, a folder or a website, or send any keyboard shortcut. Drag them from the list, or drop a file from your desktop onto a key.
- **Profiles.** One key switches the whole set, colours included.
- **Lights.** Every key has its own colour and can change it when pressed. A slider sets how bright the lights are.
- **Light effects.** Instead of the colours of the keys, a profile can play one of ten effects across the whole pad: a wave, a rainbow, stars, rain, a meteor and more. You choose the effect and its speed.
- **Microphone.** One key turns it on and off. When it is off, the key is red.
- **Mute one channel.** A key silences only the game, Discord, music or Aux in Sonar and stays red until you turn the sound back on.
- **Knob.** Changes the MASTER volume in SteelSeries Sonar, or only the game, Discord or music. In every profile you can give it other commands: one for turning left, one for turning right and one for pressing it.
- **Sounds.** Laughter, applause, badumtsss, drum roll, slide whistle, horn and your own files. Through Sonar, others hear them in a call or on a stream too.
- **OBS Studio.** Starts and stops recording and switches scenes. The key turns red only when OBS is really recording.
- **Cameras in OBS.** Keys for a small vision mixer: one press puts a camera in preview (green), another cuts to it at once (red on air). Cameras 1 to 3 are the first three scenes in the OBS list.
- **Cheat sheet.** Shows on screen what each key does.
- **Backups.** Settings are backed up automatically and Ctrl + Z takes back the last change.

![Profile with sounds and OBS recording](docs/zvuky.png)

![A profile with a light effect and the menu of effects](docs/svetla.png)

![Cheat sheet shown over other windows](docs/tahak.png)

## What you need

- **The HCY-K006 macro pad** connected by cable. KEYMIGO knows the version with USB id `36ae:246f` and does not recognise other pads.
- **Windows 10 or 11.** It has only been tried on Windows 11.
- **SteelSeries GG with Sonar** for volume, microphone and sounds in calls. Everything else works without it.

## Installation

1. Download `KEYMIGO-Setup.exe` from [Releases](../../releases/latest) and run it.
2. The program has no paid signature, so Windows will probably show a blue "Windows protected your PC" window. Click **More info** and **Run anyway**.
3. KEYMIGO installs into Program Files and Windows asks for permission. If you are not an administrator, choose another folder, for example in your documents.

When a new version is out, KEYMIGO shows an **Aktualizovat** button at the bottom left. Click it and it downloads the version from here and installs it. Your keys and colours stay. Versions up to 1.8.2 cannot do this yet: download the new installer and run it.

## Sounds in Discord and OBS

In Discord and in OBS, choose **SteelSeries Sonar - Microphone** as the microphone. While your microphone is muted, only you hear the sounds.

## Connecting OBS

In OBS open **Tools → WebSocket Server Settings** and tick **Enable WebSocket server**. You don't copy the password anywhere: KEYMIGO reads it from the OBS settings on the same computer and never stores it.

## What it does to the pad and your computer

- The pad has its own memory for profiles. KEYMIGO uses only the last one, the sixth, and leaves the first five alone.
- When you quit the app, it gives the pad its original lights and profile back.
- When you open its window, it asks GitHub whether there is a newer version. Otherwise it does not connect to the internet, and it sends nothing about you anywhere. It talks only to Sonar and OBS on the same computer.
- Settings are in `nastaveni.json` in `%LOCALAPPDATA%\KEYMIGO`, or next to the app if you installed it outside Program Files. Uninstalling leaves the file there.

## Not tried yet

Cutting between two cameras works in the real OBS, the rest of the OBS control has only been tested against a stand-in program that behaves like it. Muting single channels has only been tested against a stand-in for Sonar. The sounds have not been tried in a real Discord call. If something misbehaves, write it in [Issues](../../issues).

## Building from source

There is nothing to install, the compiler is already part of Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The script builds `KEYMIGO.exe`, runs its self-check and prepares `instalacka\KEYMIGO-Setup.exe`.

## Author and thanks

Made by **Jakub Linart**. The code was written with the help of Claude Code.

The sounds are cut from free recordings on Freesound. Under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/): laughter [Laugh Track 1](https://freesound.org/s/395410/) by LittleRainySeasons, applause [applause big crowd](https://freesound.org/s/124023/) by Kyster and the horn [Bike Horn double toot](https://freesound.org/s/27882/) by Stickinthemud, all shortened and levelled. Under CC0 1.0: drums [1](https://freesound.org/s/201211/), [2](https://freesound.org/s/165523/) and [3](https://freesound.org/s/431813/). The [whistle](https://archive.org/details/Red_Library_Bells_Horns_Whistles) is from archive.org, also CC0 1.0.

KEYMIGO is not a product of the pad's maker, SteelSeries, OBS, Discord or Mozilla. Their names and logos belong to them.
