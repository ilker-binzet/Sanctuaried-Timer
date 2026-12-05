<img align="right" src="docs/readme/icon-crimson-stopwatch.png" width="72" height="72" alt="Sanctuaried Timer uygulama simgesi">

# Sanctuaried Timer

[English](README.md) · [Türkçe](README.tr.md)

Diablo IV için topluluk yapımı Windows paneli. Oyun içinde Helltide, Dünya Bosu ve Legion sayaçlarını, veri bulunduğunda da ana oyundaki mevcut ve sıradaki Helltide bölgesini gösterir.

<p>
  <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest"><img src="docs/readme/badge-windows.png" height="26" alt="En güncel Windows x64 ZIP paketini indir"></a>
  <a href="#panel-önizlemesi"><img src="docs/readme/badge-overlay-tr.png" height="26" alt="Diablo IV panelini gör"></a>
  <a href="#geliştirme-ve-katkı"><img src="docs/readme/badge-dotnet.png" height="26" alt=".NET 10 ve WPF ile kaynak koddan derle"></a>
</p>

## Panel önizlemesi

![Obsidyen panelinde Kehjistan’daki canlı Helltide, sıradaki bölge Hawezar, Dünya Bosu ve Legion sayaçları](docs/readme/overlay-tr.png)

*Örnek etkinlik verileriyle Obsidyen düzeni ve Standart yoğunluk.*

## Hızlı başlangıç

1. [En güncel Windows x64 ZIP paketini](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest) indirip çıkarın ve `SanctuaryTimers.exe` dosyasını çalıştırın. Paket .NET çalışma zamanını içerir.
2. Diablo IV’ü pencereli tam ekran modunda açın. `Diablo IV.exe` ilk kez öne geldiğinde kısayol ipucu görünür. Başka bir pencereye geçince panel gizlenir.

| İşlem | Kontrol |
| --- | --- |
| Sayaçları aç veya kapat | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F8</kbd> |
| Oyun içi ayarları aç | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| Paneli taşı | Ayarlar açıkken sayaç panelini veya ayar başlığını sürükleyin. Ayarlar kapanınca sayaç paneli konumunu korur. |

Bir kısayol kullanımda olduğunda uygulama **Ctrl + Alt + F8/F9** tuşlarını dener. Bildirim alanından **Oyun öne gelince ayarları aç** seçeneğini seçip oyuna da dönebilirsiniz. Varsayılan dil İngilizcedir. Türkçe için aynı menüde **Language → Türkçe** yolunu izleyin.

Panel ayarlarından **Klasik** veya **Obsidyen** düzenini ve **Standart**, **Kompakt** veya **Minimal** yoğunluğu seçin. Ölçeği **%70 ile %125** arasında ayarlayın. Arka plan saydamlığını **%30 ile %100** arasında ayarlayabilirsiniz. **Kömür** ve **Cehennem** temalarında her etkinliğin ayrı bir rengi vardır. **Düzene göre** seçeneği, düzenin kendi renklerini kullanır.

## Veri ve doğruluk

- Uygulama Helltides.com’un herkese açık [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json), [Dünya Bosu](https://helltides-7e530-r1.firebaseio.com/world_boss.json) ve [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) JSON akışlarını ayrı ayrı okur. Panel, eksiksiz veriyi beş dakikaya kadar kullanır ve etkinlik geçişinde yeniden sorgular. Eksik bilgiyi bir dakika içinde tekrar kontrol eder. Yeniden açıldığında güncel disk kaydını kullanır. Aynı yanıt gelirse dosyayı tekrar yazmadan bellekteki süreyi uzatır. Hata veren kaynak 2, 4, 8 ve ardından 10 dakika aralıkla yeniden denenir. Gizli panel yeni veri isteği başlatmaz.
- Sayaçlar UTC üzerinden hesaplanır. Paneldeki saatler Windows’un yerel saat dilimini kullanır. Akış ve önbellekte geleceğe ait saat yoksa uygulama Dünya Bosu ve Legion için 210 ve 25 dakikalık döngüleri kullanır. Dünya Bosu adı ve bölgesi, yayımlanan başlangıçla eşleştiğinde gösterilir. Legion akışı saat bilgisi sağlar.
- Mevcut Helltide bölgesi, başlangıç saati eşleşen kaynak kaydından gelir. **Sıradaki** satırı eşleşen kaydı veya ana oyun bölge sırasını kullanır. Panel, akışta yayımlanan kapanış saatini gösterir. Kapanış saati yayımlanmamışsa sayaç 55 dakikalık etkinlik aralığını kullanır.
- Helltide tahminleri ana oyun bölgelerini kapsar. Nahantu ve Skovos’un genişleme etkinlikleri ayrı bir takvim izler.

[Helltides.com](https://helltides.com/) · [Topluluk rotasyon araştırması](https://github.com/RadMageIRL/d4-tracker/blob/main/data/rotations.json) · [Blizzard 3.3.0 notları](https://news.blizzard.com/en-us/article/24316980/diablo-iv-patch-notes)

## Geliştirme ve katkı

.NET 10 SDK kullanın. Windows paneli WPF ile yazılmıştır. Sayaç kodu ve doğrulama programı Linux ve macOS’ta da çalışabilir.

```sh
dotnet run --project Verification
dotnet run --project Verification -- --live
dotnet build Windows/SanctuaryTimers.csproj -c Release
```

Tekrarlanabilen hataları ve özellik önerilerini GitHub Issues üzerinden paylaşabilirsiniz. Sayaç uyuşmazlıklarında tarih, saat dilimi, oyun yaması, etkinlik, paneldeki bölge ve oyun haritasında görünen bilgiyi ekleyin. Bir değişiklik gönderirken ilgili doğrulama örneğini ve kullanıcıya görünen metnin iki dilini güncelleyin.

[Windows sürüm iş akışı](.github/workflows/windows-release.yml) sürüm etiketleri için çalıştırılabilir dosyayı paketleyip ZIP’i GitHub Releases’e ekler.
