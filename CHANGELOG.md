# 📋 Değişiklik Günlüğü (CHANGELOG) - myf-damx vs Orijinal DAMX

Bu belge, **[myf-damx](https://github.com/bymayfe/myf-damx)** ile orijinal **[PXDiv / Div-Acer-Manager-Max](https://github.com/PXDiv/Div-Acer-Manager-Max)** arasındaki tüm mimari, kod, performans ve özellik farklarını detaylandırmaktadır.

---

## 🚀 Sürüm 2.9.0

### Eklenenler
- **NitroDial'da cihaz pilleri:** Linux'un kendiliğinden göstermediği kablosuz oyuncu kulaklıklarının pili `headsetcontrol`, Razer mouse ve klavyelerin pili OpenRazer üzerinden listelenir. İkisi de isteğe bağlıdır. Piller 2 dakikada bir ve pencere açılınca okunur.
- **Kurulum betiği:** `install.sh` bu araçları kurmayı önerir. OpenRazer'ı yalnızca Razer cihaz bağlıysa sorar.

---

## 🚀 Sürüm 2.8.0

### Eklenenler
- **Fan eğrisi:** Fans sayfasında noktaları sürüklenen sıcaklık-fan grafiği, üç hazır ayar ve istenirse her fan için ayrı eğri. Her güç modu kendi eğrisini hatırlar. Eğriyi servis uygular; sensör okunamazsa veya servis durursa fanları laptopa geri bırakır.
- **Sıcaklık geçmişi:** Servis sıcaklıkları bilgisayar açıldığından beri kaydeder. Grafik 15 dakikayı, 1 saati veya tümünü gösterir; uyku süresi boşluk olarak görünür.
- **Bilgisayarla başlatma:** System sayfasındaki ayar, uygulamayı oturum açılınca sistem tepsisinde başlatır. Pencere kapalıyken uygulama sensör okumaz.
- **Tek pencere:** Uygulama çalışırken yeniden açmak veya NitroSense tuşuna basmak var olan pencereyi getirir.

### Değişenler
- Mod değişince fanlar o mod için kayıtlı seçime geçer: otomatik veya özel eğri. Önceden her zaman otomatiğe dönerdi.
- Uyuyan NVIDIA ekran kartı artık sıcaklık okumak için uyandırılmaz.

---

## 🚀 Sürüm 2.7.0

### Eklenenler
- **Arch paketi:** `packaging/PKGBUILD` sürücüyü, tuş ayarlarını, servisi, uygulamayı ve NitroDial'ı tek pakette kurar.
- **Güncelleme bildirimi:** Uygulama açılırken bu projenin GitHub release'lerine bakar ve yeni sürümü haber verir.
- **Pil sağlığı ve bellek kullanımı** genel bakış sayfasında görünür.

### Değişenler
- **Arayüz yeniden tasarlandı:** Mod seçimi her sayfada üstte durur ve fiziksel tuşun ışık rengini taşır. Fanlar kendi sayfasında canlı devirle gösterilir. Pencere 860 piksele kadar daralabilir.
- **Fan:** Uygulamadan mod değiştirmek de fanları otomatiğe alır; mod tuşu ve NitroDial zaten böyleydi.
- **Bağlantılar:** Güncelleme, proje ve hata bildirme düğmeleri bu projeye gider.

### Düzeltmeler
- Servis durduğunda uygulamanın hata verip kapanabilmesi. Artık bekler ve yeniden bağlanır.
- İşlemci sıcaklığının, çekirdeğin sensör sırasına göre yanlış sensörden okunabilmesi.
- Uygulama açılırken USB şarj ayarının donanıma gereksiz yere yeniden yazılması.
- Mod tuşuyla değişen fan ayarının arayüzde görünmemesi.

---

## 🚀 Sürüm 2.6.0-myf

### Eklenenler
- **NitroDial:** KDE Plasma 6 sistem tepsisi widget'ı. Tekerlekle veya kadranla mod değiştirir; pil, sıcaklık ve fan bilgisini gösterir; uykuyu engelleyebilir.
- **Fn+F8:** Mikrofonu açıp kapatır. AN16-42'de tuşun ışığı da duruma uyar (yeniden başlatma gerekir). `myf-linuwu` ile kurulur.

### Değişenler
- **Otomatik fan:** Mod tuşu artık sabit fan yüzdesi ayarlamaz, fanları laptopun kendi eğrisine bırakır.
- **AI Smart modu kaldırıldı:** `SmartFanWorker`, sabit fan kademeleri ve mavi klavye animasyonu da kaldırıldı. Aşağıdaki 2.5.0 notlarında anlatılan bu özellikler artık yok.
- **Touchpad:** `toggle-touchpad.sh` kaldırıldı. Touchpad'i donanım açıp kapatır, daemon yalnızca KDE bildirimini gösterir. Doğru durum için `myf-linuwu`'nun güncel sürümü gerekir.
- **Tuş eşlemesi:** hwdb dosyası ve kurulum adımı `myf-linuwu`'ya taşındı.

### Düzeltmeler
- Fiş takılınca güç profilinin ECO'da kalması.
- `balanced-performance` modunda KDE'nin önceki güç profilini göstermeye devam etmesi.
- `install.sh`'ın `PowerSourceDetection.py` dosyasını kopyalamaması. Bu dosya olmadan servis başlamıyordu.
- Klavye aygıtı kaybolunca daemon'un günlüğü hatayla doldurması.

---

## 🚀 Sürüm 2.5.0-myf (Özel Acer Nitro 16 Geliştirme Sürümü)

### 1. 🌡️ Termal Yönetim & 5 Modlu Döngü
- **[YENİ] 5'li Termal Profil Döngüsü (AC Şarjda):** Orijinal projede 4 mod varken (`quiet`, `balanced`, `performance`, `turbo`), araya **🔵 AI Akıllı Fan Modu** eklenerek 5'li tam döngü oluşturuldu:
  - ⚪ **Sessiz (Beyaz):** 0 RPM / Fısıltı devir.
  - 🟡 **Dengeli (Turuncu):** Acer standart fabrika eğrisi.
  - 🔵 **AI Akıllı Fan Modu (Mavi):** Sıcaklığa duyarlı dinamik kademeli akıllı fan motoru (Buz Eğrisi).
  - 🔴 **Performans (Kırmızı):** %75 Sabit Fan.
  - 🟣 **Turbo (Mor):** %100 Maksimum Devir Fan (5900 RPM).
- **[YENİ] `SmartFanWorker` Thread Motoru:** Arka planda CPU sıcaklığını `k10temp` / `hwmon` sensörlerinden 2.5 saniyede bir okuyarak fan hızlarını otomatik kademelendirir:
  - `< 55°C`: %0 Fan (~1800 RPM Fısıltı)
  - `55°C – 68°C`: %45 Fan (~2800 RPM)
  - `68°C – 78°C`: %65 Fan (~3800 RPM)
  - `78°C – 85°C`: %80 Fan (~4800 RPM)
  - `> 85°C`: %100 Fan (5900 RPM Acil Tepe Soğutma)
- **[DÜZELTME] Fan Titremesi & Hunting Önleme (Hysteresis):** Fanların sınır sıcaklıklarda sürekli hızlanıp yavaşlamasını ve EC ile aynı anda fan yönetmeye çalışıp çakışmasını (fighting) engelleyen histeresis koruması eklendi.

---

### 2. ⚡ Klavye Aydınlatması & RGB Animasyonları
- **[YENİ] 2'li Neon Mavi Yanıp Sönme Animasyonu (Pulse/Blink):**
  - AI Akıllı Fan Moduna geçildiğinde klavyenin 4 bölgesi anında **2 kez parlak Neon Mavi (Buz Mavisi)** olarak yanıp söner.
  - Animasyon bittiğinde klavye **kullanıcının kendi ayarladığı önceki renk döngüsüne / efektine otomatik olarak geri döner**.
- **[DÜZELTME] Donanımsal Turuncu Flaş Baskılama:** ACPI seviyesinde `balanced` moduna geçerken Acer BIOS/EC'nin zorla basmaya çalıştığı 1 saniyelik Turuncu donanım flaşı filtrelendi; mavi animasyonun kesintisiz ve net görünmesi sağlandı.

---

### 3. ⌨️ Donanım Tuşları, Wayland & Masaüstü Entegrasyonu
- **[YENİ] OSD Masaüstü Bildirimleri (`notify-send`):**
  - Fiziksel mod tuşuna veya NitroSense tuşuna basıldığında GUI kapalı olsa dahi masaüstünde şık OSD bildirimleri (`Termal Mod: 🔵 AI Akıllı Fan Modu (Mavi)` vb.) gösterilir.
- **[YENİ] Udev HWDB Tuş Eşlemesi (`90-acer-nitro-an16.hwdb`):**
  - `Fn + F11`: Klavye ışığı kısma (`kbdillumdown`)
  - `Fn + F12`: Klavye ışığı artırma (`kbdillumup`)
  - `0xf5`: NitroSense özel tuşu doğrudan `prog1` (`148`/`425`) olarak bağlandı.
- **[YENİ] Wayland & KDE Plasma 6 Uyumlu Touchpad Geçişi (`toggle-touchpad.sh`):**
  - `kcminputrc` ve KWin D-Bus arayüzünü aynı anda senkronize ederek touchpad'i anında devre dışı bırakan veya aktif eden akıllı betik eklendi.

---

### 4. 🖥️ GUI Arayüz Geliştirmeleri (Avalonia C# / .NET 9)
- **[YENİ] Canlı ve Anlık UI Senkronizasyonu (Real-time Live Sync):**
  - Fiziksel mod tuşuna basıldığında DAMX açık olsun veya olmasın, GUI'deki seçili buton (`Quiet`, `Balanced`, `AI Smart`, `Performance`, `Turbo`) ve altındaki bilgilendirme metni anlık olarak canlı güncellenir.
- **[YENİ] `AI Smart` Butonu:**
  - `MainWindow.axaml` içine Neon Cyan `#00D4FF` ve `Brain` ikonu ile **AI Smart** seçeneği eklendi.
  - `MainWindow.axaml.cs` ve `DAMXClient.cs` içindeki termal profil sözlüklerine `"smart"` anahtarı bağlanarak Release modunda derlendi.

---

### 5. 📦 Kurulum & Servis Otomasyonu
- **[YENİ] Tek Komutla Kurucu (`install.sh`):**
  - Daemon dosyalarını `/opt/damx/daemon/` dizinine yükler.
  - Systemd servisini (`damx-daemon.service`) otomatik kurar ve başlatır.
  - HWDB tuş eşlemelerini `/etc/udev/hwdb.d/` altına kopyalayıp `systemd-hwdb update` çalıştırır.
  - `.NET 9` GUI projesini derleyip `/opt/damx/gui/` altına kurar ve `/usr/bin/damx` kısayolunu oluşturur.
- **[YENİ] Temiz Kaldırıcı (`uninstall.sh`):**
  - Servisleri durdurur, devre dışı bırakır ve `/opt/damx` dosyalarını sistemden tamamen temizler.
