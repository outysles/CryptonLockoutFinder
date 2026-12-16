# Crypton Lockout Finder — Kullanım

Yetkili iç güvenlik / yardım masası araştırmaları için. Security günlüğü okuma ve LDAP arama hakkı gerekir (genelde Domain Admins veya delege edilmiş Event Log Readers + hesap okuma).

## İlk kurulum

1. **Ayarlar → Sunucular** — DC FQDN veya IP ekleyin (birden fazla olabilir). Etkin kutusu işaretli olanlar taranır.
2. **Ayarlar → Kimlik Bilgisi** — Gerekirse `ETKİALANI\kullanici` veya UPN + parola kaydedin. Parola DPAPI ile şifrelenir; boş parola ile düzenlemede mevcut parola korunur.
3. **Ara** — Hesap adı (isteğe bağlı), **Geri dönük** (saat + dakika) veya **Saat aralığı** (başlangıç–bitiş, yerel saat), **Tara**.

## Sonuçlar

| Bölüm | Kaynak |
|---|---|
| Olaylar (4740) | Uzak Security olay günlüğü — kilit anı, kaynak bilgisayar, kaydı tutan DC |

Erişim hataları durum çubuğunda gösterilir.

Rapor: alttaki **CSV** veya **Markdown**.

## Notlar

- 4740 olayı genellikle **PDC emülatöründe** veya kilidi işleyen DC'de bulunur; birden fazla DC eklemek kaynak yakalamayı kolaylaştırır.
- Kaynak bilgisayar (`CallerComputerName`) yanlış parola denemesinin geldiği makinedir; her zaman son kullanıcı oturumu değildir.
- Uygulama telemetri göndermez; parola günlüğe veya dışa aktarıma yazılmaz.
