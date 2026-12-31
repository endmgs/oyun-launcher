# Endmgs Launcher

endmgs oyunlarını indirip güncelleyen ve başlatan Windows uygulaması.

**İndir:** [EndmgsLauncher.exe](https://github.com/endmgs/oyun-launcher/releases/latest/download/EndmgsLauncher.exe) (Windows 10 ve 11, ek kurulum gerekmez)

Exe imzalı olmadığı için Windows "Bilgisayarınızı korudu" uyarısı gösterebilir: **Ek bilgi > Yine de çalıştır**.

## Nasıl çalışır

Launcher açılınca bu depodaki `katalog.json` dosyasını okur. Oyun zip'leri GitHub Releases'ta durur. İndirilen her dosya katalogdaki SHA-256 koduyla karşılaştırılır, tutmazsa kurulmaz. Katalogdaki sürüm kurulu olandan yeniyse oyuncu "Güncelle" düğmesini görür.

## Oyunun yeni sürümünü yayınlamak

```powershell
python araclar/yayinla.py oyun sessiz-konak 1.0.1 "C:\oyunun\klasoru" --yenilik "Kapı hatası düzeltildi" --yenilik "Yeni oda"
```

Klasörü zipler, GitHub'a yükler, kataloğu günceller ve gönderir. Launcher'ı yeniden yayınlamak gerekmez. Klasördeki her dosya pakete girer, bu yüzden içinde yalnız oyuncuya gidecek dosyalar olsun.

Sonuna `--hazirla` eklersen yalnız bilgisayarında hazırlar, hiçbir şey göndermez.

## Yeni oyun eklemek

1. Görselleri `gorseller/oyunun-kimligi/` klasörüne koy: geniş bir arka plan (1600x700 civarı), kare bir küçük resim, birkaç ekran görüntüsü.
2. `katalog.json` içindeki `sessiz-konak` bölümünü kopyalayıp yeni oyuna göre doldur. `id` yalnız küçük harf, rakam ve tire içerebilir. `url`, `sha256`, `boyut` ve `kuruluBoyut` alanlarını betik doldurur.
3. Yukarıdaki yayınlama komutunu yeni `id` ile çalıştır.

Yayındaki bir görseli değiştirirken dosya adını da değiştir (`1.jpg` yerine `1b.jpg` gibi). Launcher görselleri sakladığı için aynı adla değişen dosyayı yeniden indirmez.

## Launcher'ın kendisini güncellemek

`src/Program.cs` içindeki `Surum` değerini artırıp şunu çalıştır:

```powershell
python araclar/yayinla.py launcher
```

Oyuncular launcher'ı açtığında güncelleme şeridini görür.

## Arkadaşlık

Oyuncular Discord ile giriş yapıp birbirini ekleyebilir, kimin çevrimiçi olduğunu ve ne oynadığını görebilir. Giriş isteğe bağlıdır. Sunucu tarafı Supabase'dedir: kurulumu [sunucu/KURULUM.md](sunucu/KURULUM.md), kuralları `sunucu/kurulum.sql`, saklanan bilgiler [GIZLILIK.md](GIZLILIK.md) içinde. `katalog.json` içinde `sosyal` bölümü yoksa özellik tamamen gizlidir.

## Geliştirme

```powershell
powershell -ExecutionPolicy Bypass -File derle.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File testler\calistir.ps1
```

Görünüm `src/Ana.xaml` içindedir: çerçeve 2009 Steam'i, oyun sayfası 2019 Steam kütüphanesi gibi. Renklerin hepsi `src/Tema.cs` içinden gelir; hazır temalar oradaki listede birer satırdır (çerçeve rengi, vurgu rengi). Logo `src/Logo.cs` içinde çizilir, değiştirince `araclar\ikon.ps1` ile simgeyi yeniden üretip derle.

Derleme Windows'un içindeki C# derleyicisini kullanır. O derleyici C# 5'te kaldığı için `$"..."` ve `?.` gibi yeni yazımlar çalışmaz. Testler ve yayınlama betiği Python ister, yayınlama için ayrıca `gh` ile GitHub'a giriş yapılmış olmalı.

`testler/sahte_supabase.py` arkadaşlık sunucusunun yerine geçer. Yanına PostgreSQL verilirse (`supabase_taklidi.sql`, sonra `kurulum.sql` yüklenmiş) gerçek kurallarla çalışır.

Ayrı bir veri klasörü ve katalogla denemek için: `EndmgsLauncher.exe --veri C:\deneme --katalog http://127.0.0.1:8000/katalog.json`
