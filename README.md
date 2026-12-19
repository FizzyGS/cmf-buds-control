# CMF Buds Control

<p align="center"><img src="docs/hero.png" width="100%" alt="CMF Buds Control: the card with the battery of each earbud and every setting, next to the sound menu"></p>

<div align="center">

![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6) ![No admin needed](https://img.shields.io/badge/admin-not%20needed-6E56F8) ![Never goes online](https://img.shields.io/badge/online-never-6E56F8) ![MIT license](https://img.shields.io/badge/license-MIT-2ea44f)

</div>

Control your **CMF Buds Pro 2** from a Windows PC or laptop. One click connects them, shows the battery and lets you change the settings.

## Install

Pair your earbuds in Windows first. Then open PowerShell (press Start, type `powershell`, press Enter), paste this and press Enter:

```powershell
irm https://raw.githubusercontent.com/FizzyGS/cmf-buds-control/main/install.ps1 | iex
```

A **CMF Buds Pro 2** shortcut appears on your desktop and in the Start menu. Prefer a download? Click **Code > Download ZIP**, extract it, and double-click `Install.bat`.

## What you can do

<img src="docs/guide.png" width="100%" alt="Three steps: see every battery, change noise control, shape the sound">

## The tray icon tells you the battery

<img src="docs/tray.png" width="100%" alt="Tray icon states: full, half, low in red, disconnected in grey">

**X** or `Esc` hides the card to the tray. If you do not see the icon, look under the **^** arrow next to the clock. Right-click it for Connect, Disconnect, Start with Windows and Quit.

## Which earbuds tool do I want?

| | [CMF Buds Control](https://github.com/FizzyGS/cmf-buds-control) | [Earbuds Shortcut](https://github.com/FizzyGS/earbuds-shortcut) |
| --- | --- | --- |
| **Works with** | CMF Buds Pro 2 | Any Bluetooth earbuds, headphones or speaker |
| **Connects in one click** | Yes | Yes |
| **Battery, noise control, sound, touch** | Yes | No |
| **Stays running** | In the tray, about 10 MB or less | No, it closes itself |

You only need one of them.

## More

<details>
<summary><b>Every setting on the card</b></summary>

- **Noise control:** off, transparency, or cancelling at adaptive, high, mid or low
- **Sound:** every preset, plus your own bass, mid and treble
- **Ultra Bass:** off or level 1 to 5
- **Spatial audio, Low lag mode, In-ear detection**
- **Dual connection:** the earbuds restart to switch it
- **Touch controls:** the taps on each earbud, and the dial on the case
- **Find earbuds:** rings one earbud. Loud, so take it out of your ear first

The card shows what the earbuds report back after each change.

Not included: firmware updates, the ear tip fit test, the high-quality codec switch, and choosing which devices Dual connection uses. Use the phone app for those.

</details>

<details>
<summary><b>Which earbuds work</b></summary>

Made for and tested on one pair of **CMF Buds Pro 2**, firmware 0.0.8.8. Ringing an earbud is built in but has not been tested yet. Other CMF and Nothing earbuds have not been tested, and some names and levels may not match them.

</details>

<details>
<summary><b>Light on your PC</b></summary>

Measured on one laptop: about 10 MB of memory or less in the tray with no measurable CPU use over a minute, and about 40 MB with the card open. In the tray it checks the connection every 5 seconds and the battery every 5 minutes.

</details>

<details>
<summary><b>Is it safe?</b></summary>

There is no ready-made program in here, only source you can read. The `.exe` is built on your own PC from the code in [`app`](app), with the compiler that comes with Windows. The app never goes online.

</details>

<details>
<summary><b>Uninstall</b></summary>

Start menu > **CMF Buds Control** > **Uninstall**.

</details>

## Credit

The [ear-web](https://github.com/radiance-project/ear-web) project documents how Nothing and CMF earbuds report their info and take changes. This is an unofficial tool, not made by or connected to Nothing or CMF.

MIT license.
