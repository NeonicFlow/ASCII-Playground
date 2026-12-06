# ASCII Playground v1.0.0

Monochrome ASCII graphics studio for Windows (.NET 8, WPF) with an authentic pseudo-graphical UI.

Author: **neonicflow** — [neonicflow.ru](https://neonicflow.ru) | [Boosty](https://boosty.to/neonicflow)

## Features
- **Image -> ASCII** — Convert PNG/JPG/BMP/GIF into monochrome or RGB ASCII with pixels-per-character detail, brightness/contrast/saturation/color filters, mouse-wheel zoom, middle-mouse pan, and `.txt` / `.html` / `.png` export.
- **Desktop Wallpaper** — Set photos as full-screen ASCII desktop wallpapers (`Stretch` or `Fit`) and play animated GIFs or videos (up to 60 FPS, optional audio) behind desktop icons.
- **ASCII Editor** — Multi-layer `64x32` (resizable) canvas with brush/eraser (`1x1..10x10`), flood fill, lines, rectangles, text stamp, eyedropper, horizontal/vertical mirrors, layer shift/flip, RGB color mixer + custom palette, mouse-wheel zoom, and middle-mouse pan.
- **QR Code -> ASCII** — Generate full-block (`██`) ASCII QR codes with error correction levels and scale control.
- **Settings** — RU / EN interface and Auto (Windows) / Dark / Light monochrome themes.

## Build & Package
```powershell
powershell -ExecutionPolicy Bypass -File installer\build-release.ps1
```
Outputs standalone `dist\portable\ASCIIPlayground.exe` and Windows installer `dist\setup\ASCIIPlayground-Setup.exe`.
