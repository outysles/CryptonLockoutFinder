<p align="center">
  <img src="docs/readme-hero.png" alt="Crypton Lockout Finder" width="100%">
</p>

# Crypton Lockout Finder

> AD hesap kilidi (4740) araştırması

Crypton Lockout Finder, bir veya birden fazla domain controller'ın Security günlüğünden 4740 (hesap kilitlendi) olaylarını okur; hangi hesabın, ne zaman, hangi kaynak bilgisayar yüzünden ve hangi DC'de kilitlendiğini listeler.

## Öne çıkanlar

- **Event ID 4740:** hesap, etki alanı, **kaynak bilgisayar** (`CallerComputerName`), SID, zaman ve olayı tutan DC
- **Birden fazla DC:** kalıcı liste, etkin/pasif; bir DC hata verirse diğerleri taranmaya devam eder
- **Filtreler:** tek hesap veya tüm kilit olayları; geri dönük süre (saat + dakika) ya da yerel saat aralığı
- **Sonuç tablosu** zamana göre sıralı; özet kartları: olay · kaynak PC · DC
- **İptal edilebilir tarama** ve sunucu/aşama ilerlemesi
- **Dışa aktarma:** CSV (formül enjeksiyonu korumalı) ve Markdown

## Güvenlik ve sınırlar

- Yalnızca olay günlüğü okunur; AD'de değişiklik yapılmaz
- Yalnızca listelenen DC'lere bağlanır; telemetri yok
- İsteğe bağlı alternatif kimlik bilgisi DPAPI (CurrentUser + entropi) ile şifreli saklanır
- Gereken yetki: DC Security günlüğünü okuma (Event Log Readers veya Domain Admins)

## Hızlı başlangıç

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# → dist\CryptonLockoutFinder.exe
```

Derleme için .NET 10 SDK gerekir. Ayrıntılı kullanım: [docs/KULLANIM.md](docs/KULLANIM.md)

## Yetkili kullanım

Yalnızca size ait veya yazılı yetkiniz olan sistemlerde kullanın. Araç savunma, denetim ve farkındalık amaçlıdır; kötüye kullanım sorumluluğu kullanıcıya aittir.

---

<sub>.NET 10 · WPF · Türkçe arayüz · Crypton araç ailesinin bir parçasıdır.</sub>
