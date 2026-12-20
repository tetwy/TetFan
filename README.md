# TetFan

Dell G16 7630 icin fan kontrol uygulamasi (Windows, WinForms). Fan hizlarini ve sicakliklari gosterir, fan profillerini degistirmeni saglar.

*English: A small fan-control app for the Dell G16 7630 only. It talks to the Alienware Command Center WMI interface (`root\WMI`, `AWCCWmiMethodFunction`). It refuses to run on any other device.*

## Onemli: yalniz Dell G16 7630

- Yalniz **Dell G16 7630** icin yapildi, **BIOS 1.35.0** uzerinde test edildi.
- Baska cihazda uygulama acilmaz; "Bu cihaz desteklenmiyor" penceresi gosterilir ve hicbir fan ayari yazilmaz.
- Baska Dell modellerinde denenmedi, calisacagi garanti edilmez.

## Yonetici izni neden gerekli?

Fan ve sicaklik arayuzu (`root\WMI` altindaki Dell/AWCC WMI sinifi) yalniz yonetici yetkisiyle kullanilabilir. Uygulama acilirken Windows UAC onayi ister. Yalniz cihaz destekleniyorsa yukselir.

## Indirme

[Releases](../../releases) sayfasindan `TetFan.exe` dosyasini indir ve calistir. Gereken: Windows 10/11, .NET Framework 4.x (Windows ile gelir).

Not: exe imzali degilse Windows SmartScreen uyari gosterebilir.

## Kaynaktan derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Cikti: `dist\TetFan.exe` (Windows'un .NET Framework `csc.exe` derleyicisi kullanilir, baska arac gerekmez).

## Sorumluluk reddi

Fan ve termal ayarlarini kendi riskinle kullan. Yazilim oldugu gibi, hicbir garanti olmadan sunulur; donanim, garanti veya veri kaybindan yazar sorumlu degildir.

## Lisans

MIT, bkz. [LICENSE](LICENSE).