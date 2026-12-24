# Hayen

A Windows app for setting up keyboards and mice in one place. One exe, nothing to install. Available in Korean, English, Japanese, Simplified Chinese, Spanish, German, French and Portuguese.

[한국어](README.md)

![Home](docs/home-light.png)

![Rapid trigger](docs/rapid-light.png)

> **Unofficial.** Not affiliated with CIDOO, Ninjutso, Logitech, Attack Shark, ATK, VXE, Razer, LAMZU, SteelSeries, Pulsar, Wooting, Wallhack, Akko, AULA, MCHOSE, VIA or any other company. Product names only describe compatibility.
>
> **Beta.** This app changes settings stored in your devices. Back up anything important with the official software first.

## Download

Get `Hayen.exe` from [Releases](../../releases). It is built for Windows 10 and 11, and has been tested on Windows 11 only.

To update, replace your `Hayen.exe` with the new one. If Settings shows "Check for Updates", it tells you when there is a new version. Settings and profiles are kept.

The exe is not signed, so Windows may show "Windows protected your PC". You can read the source and [build it yourself](#build).

## Devices

| Device | Settings | Checked on real hardware |
|---|---|---|
| CIDOO QK61 V2 | Keys, lighting, keymap backup and restore | Reading (lighting too), key change, undo, backlight brightness |
| CIDOO QK61 (first version) | Keys, lighting, keymap backup and restore | Not yet |
| Ninjutso Ten Air | DPI, polling rate, lift-off, Motion Sync, HyperClick | Reading, battery, changing settings (confirmed by a user) |
| Logitech G304 | DPI, polling rate | Reading, DPI |
| Other Logitech HID++ 2.0 mice | DPI, polling rate, lift-off, depending on model | Not yet |
| Keyboards in VIA's public list | Keys, lighting, keymap backup and restore | Not yet |
| Keyboards with a maker's VIA JSON | Keys, lighting, keymap backup and restore | Not yet |
| Magnetic keyboards using FGG HUB, such as MAD 60 V2 | Keys, actuation, rapid trigger, dead zone, SOCD, lighting, polling rate | Not yet (simulated only) |
| Keychron HE, where the firmware allows it | Keys, actuation, rapid trigger, SOCD, lighting, polling rate | Not yet (simulated only) |
| Some DrunkDeer A75, G75, G65 and G60 models | Actuation, rapid trigger, SOCD (last input wins) | Not yet (simulated only) |
| Magnetic keyboards from Wallhack, Wooting, SteelSeries (Apex Pro), MCHOSE, AULA, Akko, MonsGeek, Attack Shark, ATK, Redragon and more: [full list](docs/KEYBOARDS.md) | Actuation, rapid trigger, SOCD, dead zones, lighting, polling rate, depending on model | Not yet (simulated only) |
| Attack Shark X3 | DPI, polling rate, lift-off, sensor options | Not yet |
| ATK and VXE mice, confirmed models: MAD R+, A9 Ultimate, A9 Ultra Max 2.0, A9 Plus 3.0, VXE R1 Pro, R1 NK, R1 SE+ HyperCore | DPI, polling rate (up to 8000 Hz, depending on the receiver), lift-off, Motion Sync, Ripple, Angle Snap | Not yet (simulated only) |
| Other ATK and VXE mice with the older protocol: the A9, F1, X1, Z1, U2 and Y9 families, VXE R1, V3, X3 and more | Same, after you press "Allow Changes" | Not yet (simulated only) |
| 64 ATK and VXE variants with the newer protocol | View current values only (change them on the official site) | Not yet (simulated only) |
| 117 Razer mice, counted by connection id: Viper V2 Pro, V3 Pro, V3 HyperSpeed, DeathAdder V2, V3, V3 Pro, V4 Pro, Basilisk V3, Naga V2 Pro, Cobra Pro and more | DPI, polling rate (up to 8000 Hz where supported) | Not yet (simulated only) |
| LAMZU Atlantis family, Scyrox V8, V6 and V8S, VGN Dragonfly F2 Master+ | DPI, polling rate, lift-off, Motion Sync, Ripple, Angle Snap | Not yet (simulated only) |
| Mice from about 50 more brands, including SteelSeries, Pulsar, G-Wolves, Endgame Gear, Glorious, HyperX, Corsair, ASUS ROG and Keychron: [full list](docs/MICE.md) | DPI, polling rate and more, depending on model | DPI change and saving on Beast X and Fenrir only (reported by a user); the rest not yet |

Products Hayen cannot change, such as Razer keyboards, Venom 60 HE, Glorious GMMK 3 HE and DURGOD K100, are recognised and get a button to their official settings page.

## Good to know

- **Battery level:** wireless mice show it on their card and on the mouse page, refreshed every minute. Only the Ninjutso Ten Air has been checked on real hardware. Models that report a voltage or steps of 5 to 10 % may differ a little from the official software. Nothing is shown where the reading is not well understood. [Models](docs/MICE.md#배터리--battery)
- **Logitech:** changes are temporary and never written to the onboard profiles. Reconnect the mouse to return to them. G HUB is not needed, and may change values back while it runs.
- **Attack Shark X3:** this mouse cannot report its settings. The first Apply replaces all DPI stages, colours and sensor options and cannot be undone automatically. Do not use it on other models that share the receiver.
- **ATK and VXE mice** are supported from the notes of the public project [atk-control](https://github.com/NasirA1991/atk-control). "Confirmed" means confirmed by that project's users; Hayen itself has not been checked on a real one. The model comes from the number the mouse reports, so a mouse with the same name but another sensor may show as experimental. For most models that ask for "Allow Changes" just the name and sensor are known, so compare the values shown first. Hayen never writes to view-only models; the button on the first screen opens ATK HUB for them. While saving, the mouse may switch to another profile and back. Close ATK HUB first.
- **Razer mice:** quit Razer Synapse completely first. Viper Mini, Viper V4 Pro, Cobra and Basilisk V4 Pro work differently and are not supported yet.
- **Brands added in 0.21** are based on published protocol notes. A user confirmed changing and keeping DPI on a real WLMouse Beast X and G-Wolves Fenrir; the rest are simulated only. Back up your settings with the official software first, then close it.
- **SteelSeries mice** cannot report their settings, so the app cannot tell whether a change took effect. On many models Apply reduces the stored DPI stages to one, which cannot be undone automatically.
- **Corsair mice** return to their old DPI when switched off.
- **Mice that ask you to "Allow Changes"** are models whose changes no public project has confirmed. Check that the name, DPI and polling rate on screen match first.
- **New VIA keyboards** are view only until you confirm that the layout on screen matches yours.
- **Magnetic keyboards** are supported from published protocol notes and have not been checked on real hardware. Back up your settings with the official software first. Most DrunkDeer models cannot report their settings, so the first Apply replaces the values of every key.
- **Magnetic keyboards added in 0.22** have not been checked on real hardware with Hayen. Only models whose changes another public project confirmed can be changed right away; the rest ask you to "Allow Changes". If the app says a change is not confirmed to survive unplugging, please unplug the keyboard and check. Key remapping is not offered for them; use the official page button.
- **Wallhack K-001A** is recognised only if it uses the K-001's USB number, and is then shown as K-001.
- **AULA HERO:** the sources disagree about the distance unit, so the mm values shown may be wrong. Try small changes first.
- **SOCD:** some games ban SOCD and similar features. Check the rules first.
- **Polling rate** appears at the top left of the keyboard page only if the keyboard supports it.

## Privacy

- No ads, analytics or log uploads.
- The app contacts `usevia.app` only when an unknown VIA keyboard is connected, to get the layout for its product ID. For Keychron keyboards missing from VIA's list it asks `launcher.keychron.com`. Turn this off in Settings under "Look Up Keyboards Online".
- The app contacts GitHub for a new version only when you press "Check for Updates".
- Settings and profiles stay in `%LOCALAPPDATA%\Hayen`. To remove the app, delete the exe and that folder.

## Build

Uses the compiler that ships with Windows; nothing to install.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

`-Test` uses simulated devices. Real devices are only listed, never sent commands. Run the exe with `--demo` to look around without any device.

## Problems

Open an [issue](../../issues) with the device name and the text from Settings → Diagnostics → Copy Diagnostics.

## License

[MIT](LICENSE). Projects that documented the protocols are listed in [THIRD-PARTY.txt](THIRD-PARTY.txt).
