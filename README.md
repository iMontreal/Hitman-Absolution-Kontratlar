# Hitman: Absolution Kontratlar

Hitman: Absolution'un kapanan Kontratlar sunucularını yerel bilgisayarda taklit eden basit bir sunucu ve `dinput8.dll` kancası. Steam'deki `HMA.exe` (`1.0.447.0`) sürümü için hazırlandı.

İki parçadan oluşuyor:
- `src/Hook`: Oyun açılırken `dinput8.dll` ile araya girip `https://hm5.os.eidos.com/hm5` isteklerini `http://127.0.0.1:40147/hm5` adresine çeviriyor. `hook.ini` içinden başlangıç launcher ekranını kapatmak da mümkün.
- `src/Server`: .NET 8 ile yazılmış yerel sunucu. Kontrat kaydetme, arama, skor ve para kazanma, silah/kıyafet açma isteklerini cevaplayıp verileri `Data/` klasöründe JSON olarak saklıyor. `http://127.0.0.1:40147` üzerinde ufak bir kontrol sayfası da açıyor.

## Gerekenler

- Windows 10 / 11 (x64)
- .NET 8 ASP.NET Core Runtime (derlemek için .NET SDK, CMake ve Visual Studio C++ x86 araçları)

## Derleme ve Kurulum

Derleyip testleri çalıştırmak için:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build_all.ps1
```

Kancayı (`dinput8.dll` ve `hook.ini`) Steam klasörüne atmak için:

```powershell
powershell -ExecutionPolicy Bypass -File .\dist\install_hook.ps1
```

Oyun farklı bir klasördeyse `-GameDir "D:\...\Hitman Absolution"` ekleyebilirsin. Kaldırmak için `-Uninstall` kullanman yeterli, oyunun kendi dosyalarına dokunmuyor.

Oynamak için `dist\Start-Contracts.bat` dosyasını aç, sunucuyu başlatıp oyunu Steam'den açıyor.

## Kaynaklar

Protokol detayları için [Hitman-5-Server](https://github.com/LennardF1989/Hitman-5-Server) ve [Cobra](https://github.com/thepeacockproject/Cobra) projelerinden faydalandım, topluluk kontratı içe aktarma kısmı da [Hitman-Absolution-Contracts-Launcher](https://github.com/dadmehr47/Hitman-Absolution-Contracts-Launcher) hub yapısıyla uyumlu çalışıyor.
