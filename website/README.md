# Nova Client sitesi

Site statik HTML, CSS ve JavaScript kullanır. Ayrı bir sunucu veya paket kurulumu gerekmez.

## Ön izleme

`website/index.html` dosyasını tarayıcıda aç. İndirme düğmeleri GitHub Releases üzerindeki en son `NovaClient.exe` dosyasına gider. Sürüm etiketi internet bağlantısı varsa GitHub API üzerinden güncellenir.

## GitHub Pages ile yayınlama

1. Projeyi GitHub deposuna gönder.
2. Depoda **Settings → Pages → Build and deployment → Source** altında **GitHub Actions** seç.
3. **Actions → Nova Website → Run workflow** ile yayını başlat.
4. İşlem tamamlanınca Actions çalışmasının adresini veya **Settings → Pages** bölümündeki bağlantıyı aç.

Site yalnızca elle başlatılan iş akışıyla yayınlanır. Site değişikliklerinden sonra aynı iş akışını yeniden çalıştır.

## Dosyalar

- `index.html`, `style.css`, `site.js` siteyi oluşturur.
- `assets/mark.svg` Nova işaretidir.
- `assets/nova-world.svg` özgün blok dünyası çizimidir.
- `build-scene.mjs` çizimi yeniden üretir. Node.js ile `node website/build-scene.mjs` komutunu çalıştır.

İndirme adresi `BurakX31/NovaClient` deposuna bağlıdır. Depo değişirse HTML ve JavaScript içindeki GitHub adreslerini güncelle.
