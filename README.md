# Nova Client

Windows için Minecraft: Java Edition launcher'ı.

## Çalıştırma

Windows'ta .NET 8 SDK kurulu olmalı. `NovaClient.csproj` dosyasını Visual Studio ile açıp çalıştırabilir veya proje klasöründe `dotnet run` kullanabilirsin. İlk derleme NuGet paketlerini indirir; ilk oyun başlatma da Minecraft sürümüne ait dosyaları Mojang sunucularından indirir.

## Özellikler

- Resmî Minecraft Java sürümlerini Mojang sürüm listesinden yükler.
- Microsoft hesabı girişini Minecraft/Xbox oturum akışıyla yapar ve hesaba ait oturum bilgisini CmlLib'in hesap yöneticisinde saklar.
- İndirilen sürüme gerekli Java runtime, oyun kütüphaneleri ve varlıkları kurup oyunu başlatır.
- RAM miktarını seçtirir ve indirme ilerlemesini gösterir.
- Microsoft girişi olmadan çevrimdışı/tek oyunculu başlatmayı destekler.
- Birden fazla yerel çevrimdışı oyuncu profili ekleyip seçebilir. Bu profiller Microsoft hesabı değildir; yalnızca çevrimdışı oyun ve çevrimdışı moda izin veren sunucular içindir.
- Sol menüden sürüm seçimini, mod merkezini, görünüm ayarlarını ve Nova araçlarını açar.
- İsteğe bağlı Fabric modlarını ve çevrimdışı görünüm desteği için gereken bileşenleri kurar.
- Mod dosyalarını Modrinth üzerinden indirir ve SHA-512 ile doğrular.
- Yerel Profil Ekle penceresi, çevrimdışı profilleri cihazda saklar. Microsoft hesabı ile giriş ayrı düğmeden yapılır.
- Başlangıçta NovaClient GitHub Releases deposunda daha yeni sürüm olup olmadığını kontrol eder; yayınlanan tek dosyalık Windows paketi indirilir, SHA-256 ile doğrulanır ve uygulama yeniden açılarak güncellenir.

**Oyunu Başlat** düğmesine basman yeterli; ilk açılışta gerekli dosyalar indirilir.

## Nova araçları

Sol menüdeki Nova araçları seçili sürümün kurulum durumunu gösterir, oyun dosyalarının kurulumunu tamamlar, modları ZIP olarak yedekler ve son oyun kaydını açar. RAM profilleri seçilebilir ve bellek ayarı sonraki açılış için saklanır.

## Tanıtım sitesi

Statik site `website/` klasöründedir. GitHub Pages yayın adımları için [site rehberine](website/README.md) bak.

## Yeni sürüm yayınlama

Kaynak GitHub'a yüklendikten sonra yeni sürüm için proje sürümünü artırıp `v0.2.2` gibi bir Git etiketi gönder. `v*` etiketleri Windows için tek dosyalık `NovaClient.exe` oluşturup GitHub Release olarak yayımlar. İstersen **Actions → Nova Client Release → Run workflow** üzerinden de elle yayın başlatabilirsin. Uygulamadaki `GitHubOwner` değeri herkese açık deponun sahibinin kullanıcı adı olmalıdır. Arkadaşındaki uygulama açılışta bu sürümü kontrol eder, SHA-256 doğrulamasından sonra indirir, uygular ve yeniden açılır.

İlk Microsoft girişi için Windows WebView2 Runtime gereklidir. Nova Client, Mojang/Microsoft'a bağlı olmayan bağımsız bir topluluk launcher'ıdır.
