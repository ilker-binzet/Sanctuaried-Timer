<!-- panel:header -->

<p align="right"><a href="README.md" lang="en">English</a>　/　<strong>Türkçe</strong></p>

<h1><img src="docs/readme/cover-tr.svg" width="1080" alt="Sanctuaried Timer — Windows için Diablo IV etkinlik paneli"/></h1>

<p>Diablo IV oynarken Helltide, Dünya Bosu ve Legion sayaçlarını takip edin. Panel, doğrulandığında mevcut Helltide bölgesini ve sıradaki ana oyun bölgesini başlangıç saatiyle birlikte gösterir.</p>

<p><a href="https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest"><img src="docs/readme/download-tr.svg" height="32" alt="Windows için indir"/></a></p>

<p><a href="#hızlı-başlangıç"><img src="docs/readme/nav-keyboard.svg" width="16" height="16" alt=""/> Hızlı başlangıç</a>　·　<a href="#panel-önizlemesi"><img src="docs/readme/nav-overlay.svg" width="16" height="16" alt=""/> Panel önizlemesi</a>　·　<a href="#veri-ve-doğruluk"><img src="docs/readme/nav-data.svg" width="16" height="16" alt=""/> Veri ve doğruluk</a>　·　<a href="#geliştirme-ve-katkı"><img src="docs/readme/nav-code.svg" width="16" height="16" alt=""/> Geliştirme ve katkı</a></p>

<!-- /panel:header -->

## Panel önizlemesi

[v0.8.1](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/tag/v0.8.1) sürümünün Windows ekranları. Oyun içi panelde örnek etkinlik verileri gösteriliyor. Görselleri tam boyutta açmak için üzerlerine tıklayabilirsiniz.

| Oyun içi panel | Açılış ekranı |
| --- | --- |
| <a href="docs/readme/overlay-tr.png"><img src="docs/readme/overlay-tr.png" width="360" alt="Kırık Tepeler’deki Helltide, sıradaki bölge Kurak Bozkırlar ve üç etkinliğin ilerleme çubukları."></a> | <a href="docs/readme/launch-tr.png"><img src="docs/readme/launch-tr.png" width="360" alt="Diablo IV’ü bekleyen açılış ekranı ve oyun içi kısayollar."></a> |

| Açılış ekranındaki ayarlar | Simge rehberi |
| --- | --- |
| <a href="docs/readme/launch-settings-tr.png"><img src="docs/readme/launch-settings-tr.png" width="360" alt="Dil, yoğunluk, düzen, tema, ölçek ve saydamlık seçenekleri."></a> | <a href="docs/readme/tray-guide-tr.png"><img src="docs/readme/tray-guide-tr.png" width="360" alt="Windows bildirim alanı ve gizli simgeler okunun üzerinde gösterilen sayaç simgesi."></a> |

| Bildirimler | Hakkında ve güvenlik |
| --- | --- |
| <a href="docs/readme/alerts-tr.png"><img src="docs/readme/alerts-tr.png" width="360" alt="Bildirimler"></a> | <a href="docs/readme/about-tr.png"><img src="docs/readme/about-tr.png" width="360" alt="Hakkında ve güvenlik"></a> |

## Hızlı başlangıç

1. [En güncel Windows x64 ZIP paketini](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest) indirip çıkarın ve `SanctuaryTimers.exe` dosyasını çalıştırın. Paket .NET çalışma zamanını içerir.
2. Açılış ekranından Diablo IV’ün hazır olup olmadığını görebilirsiniz. Oyun çalışırken **Sayaçları aç** ile oyuna dönün. Dil ve görünümü **Ayarlar** bölümünden değiştirebilirsiniz.
3. **Simge rehberi** bildirim simgesinin yerini gösterir. **Bildirim alanına küçült** ile deneyin. Ekranı tekrar açmak için Windows saatinin yanındaki sayaç simgesine çift tıklayın veya uygulamayı yeniden çalıştırın. Pencereli tam ekranda panel Diablo IV’ü takip eder ve başka pencereye geçince gizlenir.

| İşlem | Kontrol |
| --- | --- |
| Sayaçları aç veya kapat | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F8</kbd> |
| Oyun içi ayarları aç | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| Paneli taşı | Ayarlar açıkken sayaç panelini veya ayar başlığını sürükleyin. Ayarlar kapanınca sayaç paneli konumunu korur. |

Bir kısayol kullanımda olduğunda uygulama **Ctrl + Alt + F8/F9** tuşlarını dener. Bildirim alanından **Oyun öne gelince ayarları aç** seçeneğini seçip oyuna da dönebilirsiniz. Varsayılan dil İngilizcedir. Oyunu açmadan Türkçeye geçmek için açılış ekranında **Settings → Language → Türkçe** yolunu izleyin.

Panel ayarlarından **Klasik** veya **Obsidyen** düzenini ve **Standart**, **Kompakt** veya **Minimal** yoğunluğu seçin. Ölçeği **%70 ile %125** arasında ayarlayın. Arka plan saydamlığını **%30 ile %100** arasında ayarlayabilirsiniz. **Kömür** ve **Cehennem** temalarında her etkinliğin ayrı bir rengi vardır. **Düzene göre** seçeneği, düzenin kendi renklerini kullanır.

**Ayarlar → İzlenen etkinlikler** bölümünde görmek istediğiniz bir, iki veya üç etkinliği işaretleyin. **Sabitle** düğmesi etkinliği üstte tutar. Oklarla sabitlenenleri veya diğer etkinlikleri kendi aralarında sıralayabilirsiniz. Panel seçtiğiniz satırlara göre küçülür ve tercihlerinizi sonraki açılışta hatırlar.

Sayaçlarda noktasız sıfırı ve eşit genişlikte rakamları olan Inter yazı tipi kullanılır. Her etkinliğin altındaki ince çubuk zaman geçtikçe soldan sağa dolar. Etkin Helltide için kapanışa, bekleyen etkinlikler için sıradaki başlangıca kadar ilerler.

## Bildirimler

Bildirimler ve etkinlik sesleri başlangıçta **kapalıdır**. Oyundayken **Ctrl + Shift + F9 → Bildirimler** yolunu izleyin veya açılış ekranından **Bildirimler** sekmesine girin. İki ekran aynı ayarları kullanır. **Bildirimleri etkinleştir** kutusunu işaretleyin ve bildirim kanalını seçin.

[Oyun içi bildirim ayarlarını göster](docs/readme/in-game-alerts-tr.png)

Etkinliğin yanındaki oka tıklayarak birden çok hatırlatıcı ekleyin. Başlangıçtan önce veya sonra hazır süre seçebilir, 1–1440 dakika arasında değer girebilirsiniz. Helltide için bitiş hatırlatıcılarını, son dakika vurgusunu ve kapanış efektini de ayarlayabilirsiniz. Etkinliğin yanındaki onay kutusuyla hatırlatıcılarını duraklatabilirsiniz.

**Akıllı** mod oyundayken panelde, başka pencereye geçtiğinizde Windows’ta bildirim gösterir. **Oyun içi panel**, **Windows** ve **Her ikisi** seçenekleri de vardır. Oyun kapalıyken Windows bildirimi almak için ilgili seçeneği açın ve uygulamayı bildirim alanında çalışır durumda bırakın. Windows kendi bildirimlerinin görünümünü, süresini ve sistem sesini yönetir. F8 ile paneli veya bir satırı gizlediğinizde hatırlatıcılar çalışmaya devam eder.

Mini, Kompakt veya Standart boyutta Minimal ya da Gotik kartı seçin. Konumu, ölçeği ve süreyi ayarlayın. Geçmişte son 20 gerçek bildirim saklanır.

**Etkinlik sesleri** seçeneğini açın ve ses seviyesini ayarlayın. Listeden bir örnek seçip **Bildirimi dene** düğmesine basın. Helltide başlangıcında yükselen, bitişinde alçalan bir ses duyulur. Dünya Bosu için iki notalı bir boru, Legion için iki metalik vuruş çalar. Sesler 1,35–1,82 saniye sürer ve uygulamaya dahildir.

Panel, ilerleme çubuklarını ve Helltide’ın son dakika vurgusunu sayaçla birlikte günceller. Oyun penceresini taşırsanız panel bir sonraki saniyede konumunu ayarlar.

Dünya Bosu kaydı eşleştiğinde Standart kartta arena ve yakın bir ışınlanma noktası gösterilir. Uygulama hangi noktaların kilidini açtığınızı bilmez. Skovos için yalnızca arena bilgisi vardır. Legion kaynağı şu anda yalnızca saat sağlıyor.

## Güvenlik ve sorumluluk

**Ilker Binzet** tarafından geliştirilen Sanctuaried Timer bağımsız bir topluluk uygulamasıdır. Windows üzerinden ön plandaki pencereyi ve çalıştırılabilir dosyanın adını kontrol eder. Paneli ayrı bir WPF penceresinde gösterir. Oyun dosyalarını değiştirmez, oyun belleğini okumaz veya belleğe yazmaz, kod enjekte etmez ve oynanışı otomatikleştirmez.

Blizzard Entertainment bu uygulamayı onaylamamıştır. Üçüncü taraf yazılım kuralları değişebilir. Hesap güvenliği ve yaptırım uygulanmayacağı konusunda garanti verilemez. Uygulamayı kullanma kararı ve kullanımından doğabilecek riskler size aittir. İlk açılışta ve metin değiştiğinde bilgilendirmeyi okuyup onaylayın. Metne **Hakkında** sekmesinden dönebilirsiniz. Onay, ayarlar, etkinlik önbelleği ve bildirim geçmişi `%LOCALAPPDATA%\SanctuaryTimers` altında saklanır. [Blizzard koşulları](https://www.blizzard.com/legal) · [Pencere algılama](Windows/NativeWindow.cs) · [Etkinlik istekleri](Core/HelltidesFeed.cs)

## Veri ve doğruluk

| Etkinlik | Bölge ve zamanlama |
| --- | --- |
| <img src="docs/readme/event-helltide.svg" width="24" height="24" alt=""> [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json) | Mevcut bölge, başlangıç saati eşleşen kayıttan gelir. Sıradaki bölge için yayımlanan kayıt veya ana oyundaki bölge sırası kullanılır. Kapanış saati yayımlanmamışsa sayaç 55 dakikalık süreyi kullanır. |
| <img src="docs/readme/event-boss.svg" width="24" height="24" alt=""> [Dünya Bosu](https://helltides-7e530-r1.firebaseio.com/world_boss.json) | Başlangıçla eşleşen kayıtta bosun adı ve bölgesi gösterilir. Kaynakta ve önbellekte gelecek etkinliğin saati yoksa sayaç 210 dakikalık döngüyü kullanır. |
| <img src="docs/readme/event-legion.svg" width="24" height="24" alt=""> [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) | Kaynak, etkinliğin başlangıç saatlerini sağlar. Kaynakta ve önbellekte gelecek etkinliğin saati yoksa sayaç 25 dakikalık döngüyü kullanır. |

Sayaçlar UTC üzerinden hesaplanır. Paneldeki saatler Windows’un yerel saat dilimine göre gösterilir. Helltide bölge tahmini ana oyunu kapsar. Nahantu ve Skovos ayrı genişleme takvimlerini kullanır.

Mevcut ve sıradaki Helltide bölgesiyle Dünya Bosu bölgesi arayüz dilinde gösterilir. Türkçe haritada Fractured Peaks, **Kırık Tepeler** olarak, Dry Steppes ise **Kurak Bozkırlar** olarak geçer. [Diablo IV Türkçe harita verileri](https://diablo4.th.gl/tr/db/waypoints_list)

Panel açıkken seçili etkinliklerin Helltides.com kaynakları bağımsız yenilenir. Eksiksiz kayıtlar beş dakikaya kadar saklanır ve etkinlik geçişinde yenilenir. Eksik kayıtlar bir dakika içinde tekrar sorgulanır. Uygulama açılışta güncel disk kaydını kullanır. Aynı yanıt gelirse dosyayı tekrar yazmaz. Hata veren kaynak 2, 4, 8 ve ardından 10 dakika arayla yeniden denenir. Panel gizlendiğinde yalnızca bildirim kanalı kullanılabilen ve hatırlatıcısı açık etkinliklerin verileri yenilenir.

[Arena ve ışınlanma noktaları](https://blizzardwatch.com/2023/06/21/diablo-4-world-bosses) · [Helltides.com](https://helltides.com/) · [Topluluk rotasyon araştırması](https://github.com/RadMageIRL/d4-tracker/blob/main/data/rotations.json) · [Blizzard 3.3.0 notları](https://news.blizzard.com/en-us/article/24316980/diablo-iv-patch-notes)

## Geliştirme ve katkı

<!-- panel:stack -->

<p><a href="https://github.com/ilker-binzet/Sanctuaried-Timer/tree/main/Core"><img src="docs/readme/stack-csharp.svg" height="32" alt="C#"/></a> <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/blob/main/Windows/SanctuaryTimers.csproj"><img src="docs/readme/stack-dotnet.svg" height="32" alt=".NET 10"/></a> <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/blob/main/Windows/OverlayWindow.xaml"><img src="docs/readme/stack-wpf.svg" height="32" alt="WPF"/></a> </p>

<!-- /panel:stack -->

.NET 10 SDK kullanın. Windows paneli WPF ile yazılmıştır. Sayaç kodu ve doğrulama programı Linux ve macOS’ta da çalışabilir.

```sh
dotnet run --project Verification
dotnet run --project Verification -- --live
dotnet build Windows/SanctuaryTimers.csproj -c Release
```

Tekrarlanabilen hataları ve özellik önerilerini [GitHub Issues](https://github.com/ilker-binzet/Sanctuaried-Timer/issues) üzerinden paylaşabilirsiniz. Sayaç uyuşmazlıklarında tarih, saat dilimi, oyun yaması, etkinlik, paneldeki bölge ve oyun haritasında görünen bilgiyi ekleyin. Bir değişiklik gönderirken ilgili doğrulama örneğini ve kullanıcıya görünen metnin iki dilini güncelleyin.

[Windows sürüm iş akışı](.github/workflows/windows-release.yml) sürüm etiketleri için çalıştırılabilir dosyayı paketleyip ZIP’i GitHub Releases’e ekler.

GitHub panelinin iki dildeki sürümlerini yeniden üretmek için [docs/panel](docs/panel) klasöründe `npm ci` ve `npm run build` komutlarını çalıştırın.
