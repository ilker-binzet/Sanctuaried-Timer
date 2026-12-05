# Sanctuaried Timer

<img src="Windows/Assets/SanctuariedTimer.png" width="64" height="64" alt="Sanctuaried Timer uygulama simgesi">

[English](README.md) · [Türkçe](README.tr.md)

Diablo IV için topluluk yapımı Windows paneli. Oyun içinde Helltide, Dünya Bosu ve Legion sayaçlarını, veri bulunduğunda da ana oyundaki mevcut ve sıradaki Helltide bölgesini gösterir.

## İndirme

[GitHub Releases](https://github.com/ilker-binzet/Sanctuaried-Timer/releases) sayfasındaki **Windows x64 ZIP** dosyasını çıkarıp `SanctuaryTimers.exe` dosyasını çalıştırın. Paket .NET çalışma zamanını içerir.

1. Diablo IV’ü pencereli tam ekran modunda açın. `Diablo IV.exe` ilk kez öne geldiğinde kısa bir kısayol ipucu görünür. Başka bir pencereye geçince panel gizlenir.
2. **Ctrl + Shift + F8** ile sayaçları açıp kapatın. **Ctrl + Shift + F9** ile oyun içi ayarları açın. Paneli taşımak ve konumunu kaydetmek için ayar başlığından sürükleyin. Kısayollar kullanımda olduğunda uygulama **Ctrl + Alt + F8/F9** tuşlarını dener. Bildirim alanından **Oyun öne gelince ayarları aç** seçeneğini seçip oyuna da dönebilirsiniz.
3. Panel ayarlarından **Klasik** veya **Patlıcan / Eggplant** düzenini ve **Standart**, **Kompakt** veya **Minimal** yoğunluğu seçin. Ölçeği **%70 ile %125** arasında ayarlayabilir, renk temasını ve arka plan saydamlığını değiştirebilirsiniz. **Düzene göre** renk teması seçili düzenin renklerini kullanır.

Varsayılan dil İngilizcedir. Türkçe için bildirim alanı menüsünde **Language → Türkçe** yolunu izleyin.

## Veri ve doğruluk

- Uygulama Helltides.com’un herkese açık [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json), [Dünya Bosu](https://helltides-7e530-r1.firebaseio.com/world_boss.json) ve [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) JSON akışlarını ayrı ayrı okur. Sayaç paneli açıkken başarılı akışlar arka planda dakikada bir güncellenir. Bir akış kesildiğinde diğerleri çalışmaya devam eder.
- Sayaçlar UTC üzerinden hesaplanır. Uygulama yayımlanan başlangıç saatlerine öncelik verir. Akış ve önbellekte geleceğe ait saat yoksa Dünya Bosu ve Legion için doğrulanmış 210 ve 25 dakikalık döngüleri kullanır. Hesaplanan saatleri işaretler. Boss adını yalnızca gösterilen başlangıçla eşleştiğinde yazar.
- Mevcut Helltide bölgesi, başlangıç saati eşleşen kaynak kaydından gelir. Sıradaki bölge için eşleşen kayıt varsa o kullanılır. Yoksa bölge **tahmin** etiketiyle gösterilir. Bitiş saati yayımlanmamışsa 55 dakika tahmin edilir. Etkinlik sona erdiğinde sayaç sonraki başlangıca geçer.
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
