# Sanctuary Sayaçları

Diablo IV için Türkçe Windows x64 oyun üstü etkinlik paneli.

1. `SanctuaryTimers.exe` dosyasını çalıştırın.
2. Diablo IV'ü pencereli tam ekran modunda açın. Oyun öndeyken panel varsayılan olarak sağ altta görünür.
3. Konumu değiştirmek için **Ctrl + Shift + F8** tuşlarına basın veya bildirim alanında **Paneli taşı** seçeneğini kullanın. Panelin herhangi bir yerinden sürükleyin. Bıraktığınızda konum kaydedilir ve fare tıklamaları yeniden oyuna geçer.
4. Görev çubuğunun bildirim alanındaki menüden masaüstü görünümünü açabilir, konumu sıfırlayabilir, veriyi yenileyebilir veya uygulamadan çıkabilirsiniz.

Bildirim alanındaki menüden **Kömür**, **Kor** veya **Gece** temasını seçebilirsiniz. **Arka plan** ayarı yalnızca panelin zemininin saydamlığını değiştirir. **Kompakt görünüm** paneli küçültür ve Helltide bölgelerini görünür tutar. Görünüm ayarları sonraki açılışta geri yüklenir.

## Sayaçlar ve Helltide bölgesi

- Dünya Bosu ve Legion başlangıç zamanları Helltides.com'un herkese açık takviminden alınır. Sayaçlar bilgisayarın UTC saatiyle yerel olarak ilerler. Takvim beş dakikada bir yenilenir. Hizmet geçici olarak yanıt vermezse son geçerli takvim kullanılır ve geçmiş kayıtlar geri sayımda gösterilmez.
- Helltide'ın canlı bölgesi, Helltides.com sitesinin tarayıcıda kullandığı herkese açık akıştan dakikada bir okunur. Bölge adı, kaydın başlangıç saati ilgili Helltide ile eşleştiğinde kullanılır. Akış sonraki bölgeyi henüz yayımlamadıysa topluluk rotasyonu kullanılır. Bu adın yanında **tahmin** yazar.
- Helltide sayacı akışta yayımlanan bitişi kullanır. Eşleşen bitiş kaydı yoksa 55 dakika tahmin edilir. Bitiş ile sonraki başlangıç arasında sayaç yeni etkinliği bekler.
- Panel, 3.3.0 yamasındaki ana oyun Helltide'ını izler. Nahantu ve Skovos'un ayrı genişleme etkinlikleri bu sürümde gösterilmez.

[Etkinlik takvimi](https://helltides.com/schedule) · [Canlı bölge akışı](https://helltides-7e530-r1.firebaseio.com/helltide.json) · [Topluluk rotasyonu](https://radmagelabs.com/d4/) · [Blizzard 3.3.0 yama notları](https://news.blizzard.com/en-us/article/24316980/diablo-iv-patch-notes)

## Derleme

Geliştirme için .NET 10 SDK gerekir. Windows paketi kendi .NET çalışma zamanını içerir.

```sh
dotnet publish Windows/SanctuaryTimers.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
dotnet run --project Verification -- --live
```
