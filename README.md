# TetFan

Dell G16 7630 için fan kontrol uygulaması (Windows, WinForms). Fan hızlarını ve sıcaklıkları gösterir, fan profillerini değiştirmeni sağlar.

*English: A small fan-control app for the Dell G16 7630 only. It talks to the Alienware Command Center WMI interface (`root\WMI`, `AWCCWmiMethodFunction`). It refuses to run on any other device.*

## Önemli: yalnız Dell G16 7630

- Yalnız **Dell G16 7630** için yapıldı, **BIOS 1.35.0** üzerinde test edildi.
- Başka cihazda uygulama açılmaz; "Bu cihaz desteklenmiyor" penceresi gösterilir ve hiçbir fan ayarı yazılmaz.
- Başka Dell modellerinde denenmedi, çalışacağı garanti edilmez.

## Yönetici izni neden gerekli?

Fan ve sıcaklık arayüzü (`root\WMI` altındaki Dell/AWCC WMI sınıfı) yalnız yönetici yetkisiyle kullanılabilir. Uygulama açılırken Windows UAC onayı ister. Yalnız cihaz destekleniyorsa yükselir.

## İndirme

[Releases](../../releases) sayfasından `TetFan.exe` dosyasını indir ve çalıştır. Gereken: Windows 10/11, .NET Framework 4.x (Windows ile gelir).

Not: exe imzalı değilse Windows SmartScreen uyarı gösterebilir.

## Kaynaktan derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Çıktı: `dist\TetFan.exe` (Windows'un .NET Framework `csc.exe` derleyicisi kullanılır, başka araç gerekmez).

## Sorumluluk reddi

Fan ve termal ayarlarını kendi riskinle kullan. Yazılım olduğu gibi, hiçbir garanti olmadan sunulur; donanım, garanti veya veri kaybından yazar sorumlu değildir.

## Lisans

MIT, bkz. [LICENSE](LICENSE).