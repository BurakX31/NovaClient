# Nova Launcher

Minecraft Java Edition için bağımsız Windows başlatıcısı.

## Çalıştırma

Windows x64 ve geliştirme için .NET 8 SDK gerekir. Proje klasöründe
`dotnet run --project NovaLauncher.csproj` komutunu çalıştır.
Tek dosyalık Windows paketi için
`dotnet publish NovaLauncher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish`
komutunu kullan.

İlk oyun kurulumunda Minecraft dosyaları internetten indirilir. Microsoft
girişi için Windows WebView2 Runtime gerekebilir.

## Özellikler

- Minecraft sürümü, RAM ve oyun profili seçimi
- Microsoft hesabı ve yerel çevrimdışı profiller
- Modrinth üzerinden uyumlu Fabric modlarını bulma ve yönetme
- Skin ve pelerin dosyalarını yönetme
- Temalar, oyun araçları ve GitHub üzerinden uygulama güncellemeleri
- `website` klasöründe statik tanıtım sitesi

NovaGameplay ve ona ait HUD düzenleyicisi kaldırıldı. Eski kurulumun
mod klasöründeki NovaGameplay dosyaları oyun başlatılırken silinmeden
`game/nova-disabled` klasörüne taşınır. Diğer modlara dokunulmaz.
Eski NovaClient uygulama verileri mevcutsa korunur.

Başlatıcı artık Nova HUD veya menü modlarını kendiliğinden kurmaz.
Çevrimdışı skin ve pelerinin oyunda görünmesi için seçilen sürümle uyumlu
OfflineSkins Reloaded ve gerekli Fabric bağımlılıklarını Modlar bölümünden
kurmak gerekir. Görünürlük kullanılan mod ve sunucuya bağlıdır.

## Yayınlama

Proje sürümünü `NovaLauncher.csproj` içinde artır ve kaynakları depoya gönder.
`Nova Launcher Release` iş akışı Windows paketini oluşturur ve yeni sürümü
GitHub Releases bölümünde yayımlar. Elle çalıştırmak için Actions bölümünde
aynı iş akışını seçip sürüm numarasını gir. Eski kurulumların geçişi için
yayına aynı içeriğin `NovaClient.exe` adlı uyumluluk kopyası da eklenir.

Güncelleyici ve site şu anda `BurakX31/NovaClient` deposunu kullanır.
Depoyu yeniden adlandırırsan `App.xaml.cs` içindeki depo ayarını ve
`website` içindeki GitHub adreslerini de güncelle.
Siteyi yayınlamak için `website/README.md` dosyasına bak.

Nova Launcher, Mojang veya Microsoft ile bağlantılı değildir.
