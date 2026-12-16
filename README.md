# CMF Buds Control

Control your CMF Buds Pro 2 from a Windows PC or laptop, without the phone app. One click connects them, shows the battery and lets you change the settings.

<img src="card.png" width="368" alt="Card with the battery of each earbud and the settings you can change">

## Install

Pair your earbuds in Windows first. Then open PowerShell (press Start, type `powershell`, press Enter), paste this and press Enter:

```powershell
irm https://raw.githubusercontent.com/FizzyGS/cmf-buds-control/main/install.ps1 | iex
```

No admin rights needed. A **CMF Buds Pro 2** shortcut appears on your desktop and in the Start menu.

Prefer a download? Click **Code > Download ZIP**, extract it, and double-click `Install.bat`.

## Use it

- **Click the shortcut:** it connects, then shows the card. Sound can take up to 15 seconds to start.
- **X or Esc:** hides the card to a small icon next to the clock. If you don't see it, look under the **^** arrow.
- **The icon's ring** is the battery of whichever earbud is lower. It turns orange at 20% or less. Hover for the numbers, click to show the card.
- **Right-click the icon:** Connect or Disconnect, Start with Windows, Quit.

## What you can change

- **Noise control:** off, transparency, or cancelling at adaptive, high, mid or low
- **Sound:** every preset, plus your own bass, mid and treble
- **Ultra Bass:** off or level 1 to 5
- **Spatial audio, Low lag mode, In-ear detection**
- **Dual connection:** the earbuds restart to switch it
- **Touch controls:** the taps on each earbud, and the dial on the case
- **Find earbuds:** rings one earbud. Loud, so take it out of your ear first

The card shows what the earbuds report back after each change.

Not included: firmware updates, the ear tip fit test, the high-quality codec switch, and choosing which devices Dual connection uses. Use the phone app for those.

## Which earbuds work

Made for and tested on one pair of **CMF Buds Pro 2**, firmware 0.0.8.8. Ringing an earbud is built in but has not been tested yet. Other CMF and Nothing earbuds have not been tested, and some names and levels may not match them.

Have a different brand, or only want to connect? Use [Earbuds Shortcut](https://github.com/FizzyGS/earbuds-shortcut).

## Light on your PC

Measured on one laptop: about 10 MB of memory or less in the tray with no measurable CPU use over a minute, and about 40 MB with the card open. In the tray it checks the connection every 5 seconds and the battery every 5 minutes.

## Uninstall

Start menu > **CMF Buds Control** > **Uninstall**.

## Is it safe?

There is no ready-made program in here, only source you can read. The `.exe` is built on your own PC from the code in [`app`](app), with the compiler that comes with Windows. The app never goes online.

## Credit

The [ear-web](https://github.com/radiance-project/ear-web) project documents how Nothing and CMF earbuds report their info and take changes. This is an unofficial tool, not made by or connected to Nothing or CMF.

MIT license.
