# Arkadaşlık sunucusunu kurmak

Bir kez yapılır. Ücretsiz planlar yeterlidir.

## 1. Supabase projesi

1. [supabase.com](https://supabase.com) adresinde hesap aç, **New project** de.
2. Bölge olarak Avrupa'yı (Frankfurt) seç. Veritabanı şifresini üret ve kendine sakla; launcher'da kullanılmaz.
3. Proje hazır olunca **SQL Editor**'ü aç, `sunucu/kurulum.sql` dosyasının tamamını yapıştırıp **Run** de.
4. İstersen aynı yere `sunucu/deneme.sql` dosyasını yapıştırıp çalıştır. Kuralları dener ve her şeyi geri alır. Sonuç kırmızı bir hata gibi görünür; `HEPSI GECTI` yazıyorsa sorun yoktur.

## 2. Discord uygulaması

1. [discord.com/developers/applications](https://discord.com/developers/applications) sayfasında **New Application** de, adını `Endmgs Launcher` yap. Oyuncular izin ekranında bu adı görür.
2. **OAuth2** sayfasında **Redirects** altına şunu ekleyip kaydet (`PROJE` yerine Supabase adresindeki proje kodu):
   `https://PROJE.supabase.co/auth/v1/callback`
3. Aynı sayfadaki **Client ID** ve **Client Secret** bir sonraki adımda gerekecek.

## 3. İkisini bağlamak (Supabase > Authentication)

1. **Sign In / Providers > Discord**: aç, Client ID ve Client Secret'ı yapıştır, kaydet.
2. **Sign In / Providers > Email**: kapat. Açık kalırsa launcher dışından sahte hesap açılabilir.
3. **URL Configuration > Site URL**: `http://127.0.0.1:47821/giris`
4. **URL Configuration > Redirect URLs**: şu üçünü ekle:
   - `http://127.0.0.1:47821/giris`
   - `http://127.0.0.1:47822/giris`
   - `http://127.0.0.1:47823/giris`

## 4. Launcher'a tanıtmak

`katalog.json` içine, `oyunlar` ile aynı düzeye eklenir. Bu bölüm yoksa launcher arkadaşlıkla ilgili hiçbir şey göstermez; silmek özelliği herkeste kapatır.

```json
"sosyal": {
  "url": "https://PROJE.supabase.co",
  "anahtar": "sb_publishable_...",
  "gizlilik": "https://github.com/endmgs/oyun-launcher/blob/main/GIZLILIK.md"
}
```

İki değer de projenin **Connect** penceresinde ya da **Settings > API Keys** sayfasındadır.

**Gizli kalması gerekenler:** `sb_secret_...` anahtarı, veritabanı şifresi ve Discord Client Secret. Bunlar kataloğa, koda ya da sohbete yazılmaz. `sb_publishable_...` herkese açık olmak üzere yapılmıştır.

## Bilinmesi gerekenler

- Ücretsiz Supabase projesi yaklaşık bir hafta hiç kullanılmazsa durur. Panelden yeniden başlatılır; bu sürede launcher ve oyunlar çalışmaya devam eder, yalnız arkadaş listesi gelmez.
- Launcher sunucuya 20 saniyede bir haber verir. 60 saniye haber gelmeyen oyuncu çevrimdışı görünür.
