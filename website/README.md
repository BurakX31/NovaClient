# Nova Launcher sitesi

`index.html` dosyasını açarak siteyi ön izleyebilirsin. HTML, CSS, JavaScript
ve `assets` dosyaları birlikte tutulmalıdır.

## GitHub Pages

1. Projeyi GitHub deposuna gönder.
2. Settings → Pages → Build and deployment bölümünde GitHub Actions seç.
3. Actions → Nova Website → Run workflow ile yayınla.
4. Yayın adresini Settings → Pages bölümünden aç.

Site değişiklikleri main dalına gönderildiğinde iş akışı otomatik çalışır.
İndirme düğmeleri en son
GitHub sürümünü kullanır. `NovaLauncher.exe` mevcutsa bağlantı doğrudan
dosyaya, aksi halde sürüm sayfasına gider.

GitHub depo adresi değişirse `index.html` ve `site.js` içindeki adresleri
güncelle. `build-scene.mjs` özgün dünya çizimini Node.js ile yeniden üretir.
