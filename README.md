# Crypton Lockout Finder

Active Directory hesap kilidi (lockout) araştırması — hangi DC, hangi kaynak bilgisayar, ne zaman.
DC Security günlüğünde **4740** olaylarını ve LDAP `lockoutTime` durumunu okur. **Salt okunur**; AD'de değişiklik yapmaz.

## Özellikler

- Bir veya birden fazla DC / AD sunucusu (kalıcı liste)
- İsteğe bağlı kimlik bilgisi: Windows DPAPI (CurrentUser + entropi) ile şifreli saklama; yalnızca aynı Windows kullanıcısı çözer
- Hesap filtresi veya penceredeki tüm kilit olayları (1–720 saat)
- Sonuç: hesap, kaynak bilgisayar (`CallerComputerName`), DC, zaman çizelgesi; LDAP kilit özeti
- CSV / Markdown dışa aktarma

## Derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

.NET 10 SDK gerekir. Çıktı: `dist/CryptonLockoutFinder.exe`. Ayrıntılar: [docs/KULLANIM.md](docs/KULLANIM.md).

## Veri

`%APPDATA%\Crypton\LockoutFinder\` — `settings.json` (sunucular), `credential.bin` (DPAPI). Ortam değişkeni: `CRYPTON_LF_DATA_DIR`.
