# Hitman: Absolution Kontratlar

Hitman: Absolution'un kapanan Kontratlar modunu tekrar oynayabilmek için yaptığım bi yerel sunucu bağlantısı ve `dinput8.dll` hooku.. Sadece Steam sürümünde çalışıyor, o da `1.0.447.0` sürümü yani, diğer sürümleri bilmiyorum.

Kısaca ne yaptım:
- Oyun açılırken ufacık bi tersine mühendislik işiyle `dinput8.dll` ile araya girip kapanan sunucu adresini (`https://hm5.os.eidos.com/hm5`) `http://127.0.0.1:40147/hm5` adresine yönlendirdim, açılıştaki launcher penceresini de `hook.ini` üzerinden kapatılabilir yaptım `src/Hook` konumunu incelerseniz görürsünüz.

- .NET 8 ile oyunun beklediği Kontratlar API'sini yerel sunucu olarak yazdım;
- kontrat kurma, arama, skor/para kazanma, silah ve kıyafet açma yerel olarak çalışıyor (`src/Server`). Kayıtlar `Data/` altında JSON tutuluyor, `http://127.0.0.1:40147` adresinde de basit bir yönetim ekranı var.

Çalıştırmak için Windows ve .NET 8 ASP.NET Core Runtime yeterli (kendin derleyeceksen Visual Studio C++ x86 araçları ve CMake gerekir). `scripts\build_all.ps1` ile derleyip `dist\install_hook.ps1` ile oyunun klasörüne atabilirsin, `dist\Start-Contracts.bat` da sunucuyu açıp oyunu Steam'den otomatik başlatıyor.

Protokol ve endpoint yapısını çıkarırken [Hitman-5-Server](https://github.com/LennardF1989/Hitman-5-Server) ve [Cobra](https://github.com/thepeacockproject/Cobra) projelerinden faydalandım, topluluk kontratı uyumluluğu için de [Hitman-Absolution-Contracts-Launcher](https://github.com/dadmehr47/Hitman-Absolution-Contracts-Launcher) hub formatını baz aldım.
