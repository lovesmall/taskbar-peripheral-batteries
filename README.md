# Taskbar Peripheral Batteries

Battery levels of your Logitech mouse, keyboard and headset, and of your Xbox controller, in the Windows 11 taskbar,
**without G HUB**.

A fork of [TaskbarLogiBattery](https://github.com/batuhanbecel/TaskbarLogiBattery) by Batuhan Becel, with Xbox
controllers, device outlines that fill up with the charge, and Simplified Chinese.

![Headset, keyboard and mouse battery in the taskbar](docs/taskbar.png)

![The flyout in dark and light mode](docs/flyout.png)

- Every device right in the taskbar, next to the tray: device icon and charge, in the clock's font
- Or a battery icon in the notification area that looks like the one Windows draws for your laptop battery
- Click either for a Windows 11 style flyout with every device, its charge and how it is connected
- Notifications when a device **connects**, **disconnects**, **runs low** or **finishes charging**
- Talks to the hardware directly (HID++ 2.0 and Logitech's Centurion protocol); nothing else to install
- Single ~130 KB exe, a few MB of RAM, no admin rights, no telemetry

[Türkçe açıklama aşağıda ↓](#türkçe)

## Install

Download `TaskbarPeripheralBatteries-Setup-x.y.z.exe` from [Releases](../../releases) and run it. It installs for your user
only (no UAC prompt) and can start the app when you sign in.

A portable `TaskbarPeripheralBatteries.exe` is attached to each release too; put it anywhere and run it.

Requires Windows 10 or 11 with .NET Framework 4.x (preinstalled).

Coming from TaskbarLogiBattery: this is a separate program and installs next to it. On its first run it takes over
the old settings, device names and remembered devices. Uninstall TaskbarLogiBattery afterwards, or both will sit in
the taskbar.

## Supported devices

Confirmed on real hardware:

| Device | Connection | Protocol |
| --- | --- | --- |
| PRO X 2 LIGHTSPEED headset | LIGHTSPEED dongle | Centurion, battery feature `0x0104` |
| PRO X SUPERLIGHT 2 mouse | LIGHTSPEED receiver, or USB-C cable | HID++ 2.0 `0x1004` Unified Battery |
| PRO X TKL LIGHTSPEED keyboard | LIGHTSPEED receiver, or USB-C cable | HID++ 2.0 `0x1004` Unified Battery |
| Xbox controller (rechargeable battery) | Xbox Wireless Adapter for Windows | XInput battery level |

Should work with (same protocols, not every model tested):

- **Mice and keyboards** on a LIGHTSPEED, Unifying or Bolt receiver, or plugged in with a cable: G502 / G703 / G903 /
  G305 / G309 / PRO / PRO X SUPERLIGHT, G915 / G715 / G515 / PRO X TKL, MX Master / MX Anywhere / MX Keys, and other
  HID++ 2.0 devices with a battery feature (`0x1004`, `0x1000`, `0x1001`)
- **Headsets** with HID++ battery reporting (`0x1F20` / `0x1004`): G533, G733, G933, G935, G535, PRO X Wireless and similar
- **Newer headsets** that use the Centurion protocol like the PRO X 2
- **Xbox controllers** on the Xbox Wireless Adapter for Windows. Windows only reports four levels for them, so the
  charge is approximate: full, about 55 %, about 25 % or about 5 %. A controller on Bluetooth or on a USB cable
  reports no battery and is not listed

If yours is missing, run `TaskbarPeripheralBatteries.exe --probe` in a terminal and paste the output in an
[issue](../../issues). `--probe --raw` adds the raw HID++ traffic.

For a device of another brand, `TaskbarPeripheralBatteries.exe --listen VID[:PID] [seconds]` (for example
`--listen 0A12:1004 90`) prints everything its HID collections send while you switch it off and on, plug in the
charger and so on. It only listens: nothing is sent to the device.

## Usage

| Action | What it does |
| --- | --- |
| **Click** the taskbar text or the icon | Opens the flyout. Right-click a device there to rename, hide or forget it |
| **Hover** | Tooltip with every device and its charge |
| **Right-click** | Windows 11 style menu (below) |
| **Drag** the taskbar text | Fine-tune its position along the taskbar (remembered) |

<img src="docs/menu.png" alt="Right-click menu" width="540">

**Menu**

- *Taskbar*: show the devices in the taskbar (on by default), show the tray icon as well, next to the clock or at
  the left edge. Connected devices are listed headset, keyboard, mouse; a low one turns red, a charging one gets a bolt.
  When the taskbar text is on, the tray icon is hidden but still delivers the notifications
- *Tray icon*: which device the icon shows (the lowest battery by default, or a fixed one), the icon style, and
  *One icon per device*
- *Notifications*: connect, disconnect, low battery, fully charged (each on/off), the low battery level (5–30 %), and a
  test notification
- *Check every*: 30 seconds to 5 minutes (devices also report changes on their own, see below)
- *Devices*: rename, hide, show on the tray icon, forget a device that is no longer used
- *Language / Dil* (English, Türkçe, 简体中文, or the Windows language), *Start with Windows*, *Refresh now*, *Updates*, diagnostic log

**Icon styles** (dark and light taskbar)

![Battery, low, charging, percentage, device and bar](docs/icons.png)

Battery (red when low, with a bolt while charging), percentage, or the device. Icons are drawn for the taskbar's size
and theme and redrawn when you change either.

In the device style a mouse, keyboard or gamepad is an outline that fills up with the charge, from the bottom up.
The fill turns red when the battery is low, and a device that is not connected is a dimmed outline. Other devices (headsets …) keep their glyph with a small bar underneath, as in the
picture above.

![Mouse, keyboard and gamepad at 100, 75, 50, 25, 15 and 3 %, and not connected](docs/device-icons.png)

**Notifications** are regular Windows notifications, so Do not disturb and the notification settings apply.

![Low battery notification](docs/toast.png)

Settings live in `HKCU\Software\TaskbarPeripheralBatteries`.

## How it works

Logitech devices expose a vendor HID interface next to the mouse / keyboard / audio interfaces. The app opens it with
shared access and tags its requests with its own software id, so it does not lock out G HUB, Logi Options+ or Solaar.

| Hardware | What the app does |
| --- | --- |
| Receiver (LIGHTSPEED / Unifying / Bolt) | Reads the pairing registers (`0xB5`) for the paired devices, then talks HID++ 2.0 to each one. The receiver's *device connected / disconnected* notifications (`0x41`) report connects and disconnects as they happen, not only at the next check |
| Device on a cable, headset on its own dongle | HID++ 2.0 at device index `0xFF` |
| Centurion headset (PRO X 2 …) | 64-byte frames (report `0x51`) on usage page `0xFFA0`; the battery feature is reached through the dongle's bridge feature (`0x0003`) |
| Xbox controller | Asks XInput (`XInputGetBatteryInformation`) for the battery level of each of its four controller slots |

For every device the battery feature is discovered once (Unified Battery `0x1004`, Battery Status `0x1000`, Battery
Voltage `0x1001`, ADC Measurement `0x1F20`), then read every *Check every* interval. Devices also push battery events
on their own, which update the icon immediately. Voltage-only devices are converted to a percentage with a Li-ion
discharge curve.

A device is identified by its wireless product id, so a mouse that moves from the receiver to a USB cable (to charge)
stays the same device and does not trigger a disconnect notification. Disconnects are confirmed after a few seconds,
which also hides short radio drop-outs.

Devices seen before are remembered with their last charge, so the flyout can show *Not connected · seen 3 h ago*.

## Updates

The app checks GitHub Releases shortly after it starts and then every 6 hours. A new version is downloaded in the
background, verified against the SHA-256 digest GitHub publishes for the release asset and installed silently; the app
restarts itself a few seconds later. Installs wait while a fullscreen app (a game) is in front. Turn this off under
*Updates → Install automatically in the background*; a found update then appears at the top of the menu.

## Troubleshooting

- **The icon is hidden behind the ^ arrow**: Settings → Personalization → Taskbar → Other system tray icons →
  turn on Taskbar Peripheral Batteries (the app does this once by itself on Windows 11).
- **A device is not listed**: turn it on and move it, then *Refresh now*. Run `TaskbarPeripheralBatteries.exe --probe` and
  open an issue with the output. For an Xbox controller the output has one line per XInput slot with what Windows
  reports for it.
- **Something looks wrong**: *Updates → Diagnostic log*, reproduce, then *Open log file* and attach it to an issue.

## Building

No .NET SDK needed; the C# compiler that ships with Windows is used.

```bat
build.bat            :: TaskbarPeripheralBatteries.exe
build-installer.bat  :: dist\TaskbarPeripheralBatteries-Setup-x.y.z.exe (needs Inno Setup 6)
test.bat             :: builds Tests.exe from src\*.cs and tests\*.cs and runs it
```

`Tests.exe --sheet icons.png` draws every device icon at every tray size, for a look at a change to `src/DeviceIcon.cs`.

`TaskbarPeripheralBatteries.exe --dev` runs a second copy next to the installed one, with its own settings
(`HKCU\Software\TaskbarPeripheralBatteries.Dev`) and no update checks.

The version comes from `src/AssemblyInfo.cs`. Pushing a tag like `v1.0.0` makes GitHub Actions build, sign (if
configured) and publish the release; installed copies pick it up on their own within about 6 hours.

| Source | |
| --- | --- |
| `src/Hid.cs` | HID enumeration and overlapped I/O |
| `src/Hidpp.cs` | HID++ request / reply matching over the short and long report collections |
| `src/Centurion.cs` | Centurion framing, bridge and feature discovery |
| `src/XInput.cs` | Battery level of Xbox controllers |
| `src/Devices.cs` | Device discovery, polling, notifications, connect / disconnect tracking |
| `src/App.cs`, `src/TaskbarWidget.cs`, `src/Flyout.cs`, `src/Icons.cs`, `src/DeviceIcon.cs`, `src/TrayIcon.cs`, `src/Win11Menu.cs` | The UI |

## Credits

- [TaskbarLogiBattery](https://github.com/batuhanbecel/TaskbarLogiBattery) by Batuhan Becel, the project this is a
  fork of.
- [Recopec/LogitechBatteryMonitor](https://github.com/Recopec/LogitechBatteryMonitor), the idea and the first look at
  the PRO X 2's Centurion battery request.
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) for documenting the Centurion protocol and its feature
  discovery, and [Solaar](https://github.com/pwr-Solaar/Solaar) for HID++ 2.0 details. No code from either is included.
- Logitech, LIGHTSPEED, Unifying, Bolt and G HUB are trademarks of Logitech. This project is not affiliated with Logitech.

## License

[MIT](LICENSE)

---

## Türkçe

Logitech mouse, klavye ve kulaklıklarının pil seviyesini **G HUB olmadan** Windows 11 görev çubuğunda gösterir.

![Görev çubuğunda kulaklık, klavye ve mouse pili](docs/taskbar-tr.png)

![Flyout, koyu ve açık tema](docs/flyout-tr.png)

- Tüm cihazlar doğrudan görev çubuğunda, tepsinin yanında: cihaz simgesi ve pil yüzdesi, saatle aynı yazı tipinde
- İstersen bildirim alanında, Windows'un dizüstü pil simgesine benzeyen bir pil simgesi
- Tıklayınca Windows 11 tarzı bir panel: tüm cihazlar, şarj seviyeleri ve bağlantı türleri
- Cihaz **bağlandığında**, **bağlantısı koptuğunda**, **pili azaldığında** ve **tamamen şarj olduğunda** bildirim
- Donanımla doğrudan konuşur (HID++ 2.0 ve Logitech'in Centurion protokolü); başka bir şey kurmaya gerek yok
- Tek bir ~130 KB exe, birkaç MB RAM, yönetici izni yok, telemetri yok

**Kurulum:** [Releases](../../releases) sayfasından `TaskbarPeripheralBatteries-Setup-x.y.z.exe` dosyasını indirip çalıştır.
Sadece senin kullanıcın için kurulur (UAC sormaz) ve istersen oturum açınca başlar. Taşınabilir
`TaskbarPeripheralBatteries.exe` de her sürümde var.

**Desteklenen cihazlar:** PRO X 2 LIGHTSPEED kulaklık, PRO X SUPERLIGHT 2 mouse ve PRO X TKL LIGHTSPEED klavye gerçek
cihazlarla denendi. LIGHTSPEED, Unifying ya da Bolt alıcısına bağlı veya kabloyla takılı HID++ 2.0 mouse ve klavyeler,
HID++ pil bildiren kulaklıklar (G533, G733, G933, G935, G535, PRO X Wireless…) ve PRO X 2 gibi Centurion kullanan yeni
kulaklıklar da çalışmalı. Cihazın görünmüyorsa terminalde `TaskbarPeripheralBatteries.exe --probe` çalıştırıp çıktıyı bir
[issue](../../issues) olarak gönder.

**Kullanım:** Görev çubuğundaki yazıya ya da simgeye tıkla, panel açılsın; yazıyı sürükleyerek konumunu ayarlayabilirsin; paneldeki bir cihaza sağ tıklayarak yeniden adlandır, gizle ya da unut.
Simgenin üzerine gelince tüm cihazlar ipucunda görünür. Sağ tık menüsünde (Windows 11 Fluent tarzı): görev çubuğu yazısı (açık/kapalı, bildirim alanı simgesini de göster, saatin yanında / solda), simgenin hangi
cihazı göstereceği (varsayılan: en düşük pil) ve stili (pil, yüzde, cihaz), her cihaz için ayrı simge,
bildirim ayarları ve düşük pil seviyesi (%5–30), denetleme sıklığı, cihazlar, dil, Windows ile başlat, güncellemeler ve
tanılama günlüğü.

<img src="docs/menu-tr.png" alt="Sağ tık menüsü" width="540">

![Düşük pil bildirimi](docs/toast-tr.png)

**Nasıl çalışır:** Alıcının eşleştirme kayıtlarından eşli cihazları bulur, her biriyle HID++ 2.0 konuşur ve alıcının
*bağlandı / koptu* bildirimleriyle bağlantı değişikliklerini anında yakalar. Kulaklıklarda Centurion
protokolünü kullanır. Cihazlar kablosuz ürün kimliğiyle tanındığı için, şarj için kabloya takılan mouse aynı cihaz
olarak kalır ve "bağlantı koptu" bildirimi gelmez. Cihazı kilitlemez; G HUB, Logi Options+ veya Solaar açıkken de çalışır.

**Güncellemeler:** Uygulama açıldıktan kısa süre sonra ve her 6 saatte bir GitHub'a bakar, yeni sürümü arka planda
indirip SHA-256 ile doğrular ve sessizce kurar. Tam ekran bir oyun açıksa kurulum bekler.

**Simge gizliyse:** Ayarlar → Kişiselleştirme → Görev çubuğu → Diğer sistem tepsisi simgeleri → Taskbar Peripheral Batteries'i aç.

**Derleme:** `build.bat` (exe) ve `build-installer.bat` (kurulum, Inno Setup 6 gerekir). Kurulu sürümün yanında test
için `TaskbarPeripheralBatteries.exe --dev`.
