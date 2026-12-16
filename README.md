<p align="center">
  <img src="https://raw.githubusercontent.com/bymayfe/myf-damx/main/DivAcerManagerMax/iconTransparent.png" alt="myf-damx icon" width="100" style="vertical-align: middle;">
</p>

<h1 align="center">myf-damx (Div Acer Manager Max) 🎮❄️</h1>

<p align="center">
  <b>Acer Nitro & Predator Serisi için Güç Modları, Otomatik Fan, Tuş Desteği ve KDE Widget'ı</b><br>
  <i>Acer Nitro 16 (AN16-42) üzerinde geliştirilip denenmiştir</i>
</p>

<p align="center">
  <a href="https://github.com/bymayfe/myf-damx/releases"><img src="https://img.shields.io/github/v/release/bymayfe/myf-damx?style=for-the-badge&color=blue" alt="Release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-green.svg?style=for-the-badge" alt="License"></a>
  <a href="https://github.com/PXDiv/Div-Acer-Manager-Max"><img src="https://img.shields.io/badge/Forked%20From-PXDiv%2FDiv--Acer--Manager--Max-orange.svg?style=for-the-badge" alt="Upstream"></a>
  <a href="https://github.com/bymayfe/myf-linuwu"><img src="https://img.shields.io/badge/Kernel%20Driver-myf--linuwu-cyan.svg?style=for-the-badge" alt="Driver"></a>
</p>

---

## 📌 Proje Hakkında & Orijinal Kaynak

Bu proje, Acer Nitro ve Predator laptoplar için geliştirilen modern Avalonia C# kontrol paneli **[PXDiv / Div-Acer-Manager-Max (DAMX)](https://github.com/PXDiv/Div-Acer-Manager-Max)** projesinden çatallanmış (fork) ve **[@bymayfe](https://github.com/bymayfe)** tarafından fiziksel mod tuşu, fiş geçişi, klavye tuşları ve KDE widget'ı desteğiyle genişletilmiştir.

### 🌟 Orijinal Geliştiricilere Atıf & Teşekkür:
- **DAMX GUI & Daemon Yaratıcısı:** [@PXDiv](https://github.com/PXDiv) ([Div-Acer-Manager-Max Deposu](https://github.com/PXDiv/Div-Acer-Manager-Max))
- **Kernel Sürücü Temeli:** [@0x7375646F](https://github.com/0x7375646F) ([Linuwu-Sense Deposu](https://github.com/0x7375646F/Linuwu-Sense))

---

## 🚀 Orijinal DAMX'e Göre Yapılan Farklılıklar & Yeni Özellikler

> 📖 **Detaylı teknik değişiklik günlüğü için [CHANGELOG.md](CHANGELOG.md) dosyasına göz atabilirsiniz.**

| Özellik | Orijinal `DAMX` | `myf-damx` (Bu Gelişmiş Sürüm) |
| :--- | :--- | :--- |
| **⚡ Canlı UI Senkronizasyonu (Live Sync)** | ❌ Buton basılınca GUI güncellenmez | ✅ **Tam Canlı:** Fiziksel tuşa basıldığı an GUI'deki butonlar ve açıklamalar **anlık olarak canlı değişir** |
| **🔄 Uygulama Açılışındaki Mod Yenilemesi** | ⚠️ Yanlış/varsayılan profile atlayabilir | ✅ **Düzeltildi:** Uygulama açıldığı an donanımın ve daemon'un gerçek durumu hatasız okunur |
| **🔁 Event Loop & Kilitlenme Düzeltmesi** | ⚠️ `IsCheckedChanged` ile programmatic loop riski | ✅ **Düzeltildi:** `Click` bazlı tetikleme ile UI kilitlenmeleri tamamen engellendi |
| **Fiziksel Mod Tuşu** | Sadece arayüz veya temel yakalama | ✅ Program kapalıyken de 4 mod arasında geçer ve bildirim gösterir |
| **🌡️ Fan Eğrisi** | Yalnızca sabit yüzde | ✅ Her güç modunun kendi sıcaklık-fan eğrisi; noktaları sürükleyerek veya hazır ayarla. Uygulama kapalıyken de çalışır |
| **📈 Sıcaklık Geçmişi** | Son 2 dakika, uygulama açıkken | ✅ Bilgisayar açıldığından beri; 15 dakika, 1 saat veya tümü |
| **🚀 Otomatik Başlatma** | ❌ Yok | ✅ İsteğe bağlı; oturum açılınca sistem tepsisinde başlar |
| **🔌 Fiş / Pil Geçişi** | Pilde dengeli moda geçer | ✅ Pilde ECO'ya geçer, fiş takılınca `amd-pmf` ve `power-profiles-daemon`'u Acer'ın moduyla eşitler |
| **🎛️ NitroDial (KDE Plasma 6)** | ❌ Yok | ✅ Tepsiden mod değiştirme, pil bilgisi ve uykuyu engelleme |
| **⌨️ Fn Tuşları** | ❌ Yok | ✅ `Fn+F8` mikrofon ve ışığı, `Fn+F10` touchpad bildirimi, `Fn+F11/F12` klavye ışığı, NitroSense tuşu (`myf-linuwu` ile gelir) |
| **🖥️ Arayüz** | Sabit genişlikte pencere | ✅ Yeniden tasarlandı: mod seçimi her sayfada üstte, fiziksel tuşun ışık rengiyle; dar pencereye uyar |
| **🔁 Servis Bağlantısı** | Servis durursa uygulama kapanabilir | ✅ Bekler ve kendiliğinden yeniden bağlanır |
| **⬆️ Güncelleme** | Release sayfasını açan düğme | ✅ Yeni sürüm çıkınca uygulama haber verir |
| **Kurulum** | Script menüsü | ✅ Arch için tek paket (`PKGBUILD`), diğerleri için `install.sh` |

---

## 🎮 Güç Modları

Fiziksel mod tuşu fişteyken modları şu sırayla değiştirir:

```mermaid
graph LR
    A["⚪ SESSİZ<br>quiet"] --> B["🟠 DENGELİ<br>balanced"]
    B --> C["🔴 PERFORMANS<br>balanced-performance"]
    C --> D["🟣 TURBO<br>performance"]
    D --> A
```

Modlar güç sınırını belirler. Fanlar başlangıçta her modda otomatiktir; arayüzün **Fans** sayfasından değiştirebilirsiniz:

- **Automatic:** Hızı laptopun kendi eğrisi belirler.
- **Custom curve:** Hızı sizin eğriniz belirler. Her mod kendi eğrisini hatırlar. Eğriyi servis uygular, uygulamanın açık olması gerekmez. Fanlar %20'nin altında düzgün dönmediği için alt sınır %20'dir; 95 °C'den itibaren iki fan da tam hızda çalışır.
- **Fixed speed / Maximum:** Mod değişene kadar geçerlidir.

Sessiz modda fanlar her zaman otomatiktir.

### 🔋 Pildeyken:
- 🟢 **ECO Modu (`low-power`)** ⮀ 🟠 **Dengeli Mod (`balanced`)**

---

## 🛠️ Kurulum Rehberi

### Arch Linux, CachyOS ve türevleri (önerilen)

Sürücü, tuş ayarları, servis, uygulama ve NitroDial tek pakette gelir. Önce kullandığınız çekirdeğin `headers` paketini kurun (ör. `linux-headers` veya `linux-cachyos-headers`).

```bash
git clone https://github.com/bymayfe/myf-damx.git
cd myf-damx/packaging
makepkg -si
```

Kurulumdan sonra bilgisayarı yeniden başlatın. Paket, AUR'daki `div-acer-manager-max`'ın yerine geçer; `pacman` onu kaldırmak için onay ister. Daha önce `install.sh` ile kurduysanız önce `sudo ./uninstall.sh` çalıştırın.

**İsteğe bağlı:** NitroDial'da kablosuz oyuncu kulaklığının ve Razer mouse/klavyenin pilini görmek için:

```bash
sudo pacman -S --needed headsetcontrol      # kulaklık
sudo pacman -S --needed openrazer-daemon    # Razer mouse ve klavye
sudo gpasswd -a "$USER" openrazer           # OpenRazer için; sonra yeniden başlatın
```

**Güncelleme:** Uygulama açılırken GitHub'a yeni sürüm olup olmadığını sorar ve varsa haber verir. Güncellemek için:

```bash
cd myf-damx && git pull && cd packaging && makepkg -si
```

**Kaldırma:** `sudo pacman -R myf-damx`

### Diğer dağıtımlar

Gereksinimler: [.NET 9.0 SDK](https://dotnet.microsoft.com/download), `python3`, `python-evdev`, `systemd`, `libnotify`, [myf-linuwu](https://github.com/bymayfe/myf-linuwu) çekirdek sürücüsü ve NitroDial için KDE Plasma 6.

```bash
git clone https://github.com/bymayfe/myf-damx.git
cd myf-damx
chmod +x install.sh uninstall.sh
sudo ./install.sh
```

Fn tuş eşlemeleri ve mikrofon ışığı `myf-linuwu` ile kurulur. Kurulum betiği sürücü yüklü değilse onu indirip kurmayı önerir. Kulaklık pili için `headsetcontrol`, bağlı bir Razer cihazı varsa OpenRazer kurulsun mu diye de sorar. Sürücünün eski bir sürümü zaten yüklüyse `myf-linuwu`'yu ayrıca güncelleyin. Kaldırmak için `sudo ./uninstall.sh` çalıştırın.

### Programı Çalıştırma:
```bash
damx
```

---

## 📸 Ekran Görüntüleri

<p align="center">
  <img src="assets/screenshots/overview.png" alt="Overview page" width="85%">
</p>
<p align="center">
  <img src="assets/screenshots/fans.png" alt="Fans page" width="85%">
</p>
<p align="center">
  <img src="assets/screenshots/nitrodial.png" alt="NitroDial widget (sample data)" width="45%">
</p>

---

## 🤝 Katkıda Bulunma & Destek

Hata bildirimleri, öneriler ve katkılar için GitHub üzerinden Issue veya Pull Request açabilirsiniz.

---

## 📜 Lisans

Bu proje **GNU General Public License v3.0 (GPL-3.0)** altında lisanslanmıştır.  
Detaylar için [LICENSE](LICENSE) dosyasına bakabilirsiniz.
