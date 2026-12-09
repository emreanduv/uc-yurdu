# Uç Yurdu — Claude notları
Ortak kuralların tek kaynağı: emreanduv/kervan-yolu `CLAUDE.md` (işe başlamadan oku). Proje kontrol listesi: "Tüm Oyunlar ve Uygulamalar" projesi `claude/yayin-oncesi-kontrol-listesi.md`. Evren: emreanduv/emreanduv-tamga-yolu `evren/EVREN.md`, `evren/GELISIM.md`.

### Mola ve ana menüye dönüş (Emre'nin kuralı, 9 Aralık 2026; bütün oyun ve uygulamalar, mevcut ve yeni)
Emre: "pause düğmesiz, ana sayfaya dön düğmesiz piyasaya çıkmayalım." Bu evrenin pazarlık edilmeyen kurallarındandır; eksik olan derleme mağazaya gitmez. Gelişim Defteri G128, evren kitabı 11. bölüm.
- **Mola düğmesi:** oyun sırasında ekranda her zaman görünür (iki dik çubuk CSS ile ya da `❚❚`; iOS emojiye çevirmesin). Klavyede Esc / P, oyun kolunda Start, klasik kumandada MENÜ aynı molayı açar.
- **Molada her şey durur:** oyun zamanı, sayaçlar, düşmanlar, misafir sabrı, bant, araç; dokunuşlar oyuna geçmez. Duvar saatiyle (`performance.now()`) işleyen sayaçlar molada kaydırılır, dönüşte kalan süre eksilmemiş olur.
- **Mola ekranı:** Devam et (öne çıkan), Ana menü (önce kaydedilir; kayıp olacaksa iki dokunuşla onay), Nasıl Oynanır ve Ayarlar, ses düğmeleri (Müzik / Efektler / Konuşmalar). Ana menüde "Kaldığın yerden devam et".
- **Arka plana gidince kendiliğinden mola:** bildirim, arama, kilit ekranı, başka uygulama (`visibilitychange`; Godot'ta `NOTIFICATION_APPLICATION_FOCUS_OUT/PAUSED`). Oyuncu döndüğünde oyunu mola ekranında bulur, kaybetmiş olmaz.
- **Uygulamalarda karşılığı:** her ekrandan tek dokunuşla ana sayfaya dönüş (alt sekme ya da geri düğmesi); ses ya da okuma oynatan ekranda durdur düğmesi.
- **Denetim:** telefon ölçüsünde (390×844 ve 844×390) mola düğmesi görünüyor mu; molada 10 sn bekle, hiçbir sayaç ilerlemiyor mu; `document.hidden` taklidi + `visibilitychange` ile mola ekranı açılıyor mu; Ana menü kaydedip dönüyor mu. Cihazda: oyna, bildirime bak, dön.
- Örnekler: Dönen Sofra `www/index.html` (`mola`, `molaYaz`, `#pau`), Kurt Yolu `src/rehber.js` `mola` + `src/kumanda.js`, Tamga Yolu `src/menuler.js` START → ANA MENÜ.

