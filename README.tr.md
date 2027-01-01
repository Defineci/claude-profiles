# Claude Profiles (Türkçe)

**Birden fazla Claude Desktop hesabını Windows'ta yan yana çalıştırır.**

Claude Profiles, görev çubuğunda duran küçük bir uygulamadır. Eklediğin her hesap kendi Claude penceresinde, kendi girişiyle açılır; kişisel ve iş hesabın (ya da daha fazlası) arasında çıkış yapmadan geçersin. Bir kez ayarladığın MCP sunucuları ve skill'ler tüm profillerle paylaşılır.

Varsayılan dil İngilizcedir. Uygulama Türkçe, İspanyolca, Almanca, Fransızca, Portekizce (Brezilya), İtalyanca, Rusça, Japonca, Çince (sadeleştirilmiş) ve Korece olarak da kullanılabilir; **Ayarlar → Dil** bölümünden seç. (Kurulum penceresi İngilizce, Türkçe, İspanyolca, Almanca, Fransızca, Portekizce, İtalyanca, Rusça ve Japoncadır.) English: [README.md](README.md).

> **Resmî olmayan proje.** Claude Profiles bir topluluk aracıdır; Anthropic tarafından yapılmamıştır, Anthropic ile bağlantısı yoktur ve onaylanmamıştır. "Claude", Anthropic'in ticari markasıdır. Resmî Claude masaüstü uygulamasının kurulu olması gerekir.

## Özellikler

- **Profiller** – her hesap kendi pencerede ve kendi veri klasöründe çalışır. Tepsi simgesine sol tık: hızlı panel, sağ tık: *Aç* / *Çıkış*.
- **Skill kütüphanesi** – bir skill'i (`.zip` ya da içinde `SKILL.md` olan klasör) bir kez ekle, tüm profiller küçük bir köprü (`claude-skills`) üzerinden kullanır.
- **MCP sunucuları** – bir MCP sunucusunun JSON kodunu (ya da tek satırlık komutunu) bir kez yapıştır; her profilin `claude_desktop_config.json` dosyasına yazılır. Ana Claude'da, profillerde ve eski yedeklerde olan sunucuları içe aktarabilirsin.
- **Senkron** – ana Claude'daki ayarları ve uzantıları diğer profillere kopyalar. Profillerin MCP sunucularına *ekleme* yapar, profilin kendi sunucularını silmez. Her değişiklikten önce config'in yedeği alınır. **Değişiklikleri önizle** düğmesi, senkronun neler yapacağını hiçbir şeyi değiştirmeden gösterir.
- **Profil bazlı seçim** (isteğe bağlı) – varsayılan olarak her MCP sunucusu ve her skill tüm profillerde kullanılır. *Ayarlar → MCP sunucularını ve skill'leri profil profil seç* seçeneğini açarsan her öğede bir *Profiller* etiketi çıkar; öğeyi yalnızca bazı profillerle sınırlayabilirsin. Ayarı kapatsan da seçimlerin hatırlanır.
- **Profil renkleri** – her profile bir renk seç (kartındaki renk düğmesi); hesaplar uygulamada ve tepsi panelinde kolay ayırt edilir.
- İsteğe bağlı **Windows ile başlat**, güncelleme bildirimi ve hata bildirimine ekleyebileceğin bir **Tanı** raporu (yalnızca yollar ve anahtar adları; hesap ya da sohbet bilgisi yok). **Sorun bildir** küçük bir form açar: neyin yanlış gittiğini yazarsın, uygulama bunu tanı raporuyla birlikte geliştiriciye gönderir (Windows kullanıcı adın yer tutucuyla değiştirilir). Kopyanda gönderim ayarlı değilse raporu kopyalar ve bunun yerine GitHub hata sayfasını açar.
- **Güncelleme** – açılışta bu projenin GitHub Releases sayfasına bakar (kapatılabilir) ve istersen yeni sürümü senin için kurar.

## Kurulum

1. Resmî Claude masaüstü uygulamasını kur ve ana hesabınla bir kez giriş yap.
2. [Son sürümden](https://github.com/Defineci/claude-profiles/releases/latest) **`ClaudeProfiles-Setup.exe`** dosyasını indirip çalıştır. Yönetici izni gerekmez.
   Kurulum istemiyorsan `ClaudeProfiles-Portable.exe` dosyasını indirip kalıcı bir klasöre koy (skill köprüsü exe'nin yolunu kullanır).
3. **Claude Profiles**'ı aç, **Yeni hesap ekle**'ye bas ve açılan pencerede yeni hesabına giriş yap.

Dosyalar kod imzalı olmadığı için Windows SmartScreen "bilinmeyen yayıncı" uyarısı verebilir: **Ek bilgi → Yine de çalıştır**. Sağlama toplamları dosyaların yanında (`SHA256SUMS.txt`), kaynak kodun tamamı bu depoda.

Gereksinimler: Windows 10/11 (x64) ve Claude masaüstü uygulaması. .NET çalışma zamanı uygulamanın içindedir.

## Kullanım

**Uygulamayı açma.** Tepsi simgesine sol tıklayınca hızlı panel açılır; buradan bir hesabı ya da uygulama penceresini açabilirsin. Sağ tıklayınca menü gelir: **Yeni hesap ekle**, **Skill kütüphanesi**, **Ayarları senkronla**, **Tüm profilleri kapat**, **Windows ile başlat**, **Aç** ve **Çıkış**. Pencereyi kapatınca uygulama tepside çalışmaya devam eder.

**Hesaplar (Profiller sayfası).**

1. **Yeni hesap ekle**'ye bas. Açılan Claude penceresinde giriş yap.
2. Bir hesabı açmak için kartına tıkla.
3. Her karttan profilin adını ve rengini değiştirebilir, kapatabilir ya da kaldırabilirsin. Kaldırmak o profilin oturumunu, ayarlarını ve yerel verilerini kalıcı olarak siler.

**Skill'ler (Skill kütüphanesi sayfası).**

1. **Zip ekle** ya da **Klasör ekle**'ye bas, ya da bir skill `.zip` dosyasını pencereye sürükle. İçinde `SKILL.md` olmalı.
2. Köprü her profile bağlı değilse **Tüm profillere bağla**'ya bas.
3. Claude pencerelerini kapatıp yeniden aç.

**MCP sunucuları (MCP sunucuları sayfası).**

1. Sunucunun JSON kodunu ya da `npx -y @playwright/mcp` gibi tek satırlık bir komutu (adıyla birlikte) yapıştır.
2. **Ekle ve tüm profillere uygula**'ya bas.
3. Claude pencerelerini yeniden aç. Zaten kurulu sunucuları almak için **Mevcut ayarlardan içe aktar**'ı kullan.

**Senkron (Senkron sayfası).** Önce **Değişiklikleri önizle** ile neler olacağına bak. **Şimdi senkronla** açık Claude pencerelerini kapatır; basmadan önce yazdıklarını tamamla.

**Ayarlar ve yardım.** **Ayarlar** sayfasından dili, profil klasörünü, `claude.exe` konumunu, Windows ile başlatmayı ve profil bazlı seçimi değiştirebilirsin. **Tanı** sayfasından raporu kopyalayabilir ya da **Sorun bildir**'i kullanabilirsin.

## Nasıl çalışır

- Profil, ayrı bir Claude veri klasörüdür: uygulama `claude.exe --user-data-dir=<klasör>\profilN` ile başlatır. Profil klasörleri varsayılan olarak `%LOCALAPPDATA%\ClaudeLauncher\Profiles` içindedir (`C:\ClaudeProfiles` zaten varsa orada). *Ayarlar*'dan değiştirebilirsin.
- Skill köprüsü, aynı exe'nin `ClaudeProfiles.exe --mcp` ile başlatılmış halidir. Her profilde `claude-skills` MCP sunucusu olarak kayıtlıdır ve kütüphanedeki skill'leri sunar. Skill'ler Claude'un *Customize → Skills* listesinde görünmez, ama Claude onları okuyup uygular.
- MCP sunucusu ya da köprü değişiklikleri Claude pencereleri yeniden açılınca geçerli olur.
- Ayarlar ve log: `%LOCALAPPDATA%\ClaudeLauncher`.

## Gizlilik

Telemetri, hesap ya da arka plan servisi yok. Uygulamanın yaptığı ağ istekleri: isteğe bağlı güncelleme denetimi (`api.github.com`; güncellemeyi seçersen `github.com`'dan indirme) ve *Sorun bildir* formunda **yalnızca Gönder'e bastığında** giden sorun raporu (yazdığın metin ve tanı raporu). Senin ya da hesapların hakkında başka hiçbir şey gönderilmez. Kaldırma işlemi profillerdeki skill köprüsü kaydını temizler; profillerin, hesapların ve skill'lerin silinmez.

## Kaynaktan derleme

Windows'ta .NET 8 SDK gerekir.

```bat
build.bat                 :: dist\ClaudeProfiles.exe (tek dosya)
build.bat installer       :: ayrıca installer-out\ClaudeProfiles-Setup.exe (Inno Setup 6 gerekir)
```

## Lisans

[MIT](LICENSE)
