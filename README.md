<img src="docs/icon.png" width="72" align="left" alt="">

# Zack

Make your Windows terminal look good without touching a config file.<br clear="left">

![Zack with a theme list, a live preview and a few sliders](docs/screenshot.png)

## Get it

1. Download **ZackSetup.exe** from the [latest release](../../releases/latest) and run it.
2. Pick a theme, a font, whatever you like. The preview shows it right away.
3. Hit **Apply**. Done.

Works on Windows 10 (1903 or newer) and Windows 11. The installer is about 150 KB, needs no admin rights and no extra downloads.

The exe isn't signed, so Windows may show "Windows protected your PC". Click *More info*, then *Run anyway*, or [build it yourself](#build-it).

## What you can change

|                               | Windows Terminal | Classic console |
| ----------------------------- | :--------------: | :-------------: |
| Theme and every single color  |       yes        |       yes       |
| Font and size                 |       yes        |       yes       |
| Opacity                       |       yes        |       yes       |
| Cursor shape                  |       yes        |       yes       |
| Padding, blur, old CRT screen |       yes        |                 |
| Background image              |       yes        |                 |
| Separate look per profile     |       yes        |                 |

"Classic console" is the old window that cmd and PowerShell use when Windows Terminal isn't installed.

## What it does to your PC

Zack only writes when you click **Apply** or **Undo last apply**, and only here:

- **Windows Terminal:** its `settings.json`. Comments, formatting and everything Zack doesn't know stay as they are.
- **Classic console:** `HKEY_CURRENT_USER\Console` in the registry.
- **Backups:** `%APPDATA%\Zack\backups`, one per apply. *Undo last apply* goes back one step at a time.

It never goes online. If you uninstall it, your terminal keeps its look and the backups stay.

Good to know:

- With **All profiles** selected, a changed setting also replaces the one a single profile had for itself.
- The PowerShell shortcut in the start menu of Windows 10 has its own colors that win over the classic console settings. Starting `powershell` with Win+R uses yours.
- For a portable Windows Terminal, start `Zack.exe --settings path\to\settings.json`.

## Build it

Clone the repo and run `build.cmd`. You don't need Visual Studio or an SDK, it uses the compiler that comes with Windows. The results land in `dist`.

That compiler only knows C# 5, so no `$"..."` or `?.` in the code.

## Add a theme

Themes live in [`src/Zack/themes.json`](src/Zack/themes.json) and use the same format as Windows Terminal. Paste yours at the end, run `build.cmd` and open a pull request.

## Release a version

Change the number in `src/Version.cs` and push to `main`. GitHub builds the installer, runs the tests and puts it on the releases page.

## License

[MIT](LICENSE)
