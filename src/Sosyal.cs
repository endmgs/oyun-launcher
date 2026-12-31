// Arkadaslik sunucusuyla (Supabase) konusan kisim; arayuzden bagimsizdir.
// Giris: tarayicida Discord, sonra 127.0.0.1'e donus (PKCE). Sunucudaki islevler sunucu/kurulum.sql'dedir.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EndmgsLauncher
{
    // katalog.json "sosyal" bolumu. Yoksa ya da bozuksa arkadaslik kapali kalir.
    public class SosyalAyar
    {
        public string url { get; set; }
        public string anahtar { get; set; }     // yayinlanabilir anahtar (sb_publishable_...), gizli degildir
        public string gizlilik { get; set; }    // gizlilik metninin adresi
    }

    public class Kisi
    {
        public string id { get; set; }
        public string ad { get; set; }
        public string avatar { get; set; }
        public bool cevrimici { get; set; }
        public string oyun { get; set; }
        public long once { get; set; }          // son haberden bu yana gecen saniye
    }

    public class Yoklama
    {
        public Kisi ben { get; set; }
        public List<Kisi> arkadaslar { get; set; }
        public List<Kisi> gelen { get; set; }
        public List<Kisi> giden { get; set; }
        public List<Kisi> engelli { get; set; }
    }

    // Sunucunun oyuncuya soyledigi hata ("Bu kullanici adi alinmis." gibi).
    public class SosyalHata : LauncherHatasi { public SosyalHata(string m) : base(m) { } }
    // Oturum bitti, yeniden giris gerekiyor.
    public class OturumBitti : LauncherHatasi { public OturumBitti() : base("Oturumun sona erdi, yeniden giriş yap.") { } }

    public class Sosyal
    {
        class Oturum
        {
            public string sunucu { get; set; }
            public string erisim { get; set; }
            public string yenileme { get; set; }
            public DateTime bitis { get; set; }
        }

        static readonly int[] Kapilar = { 47821, 47822, 47823 };

        readonly string dosya;
        readonly object kilit = new object();   // yenileme anahtari tek kullanimlik, ayni anda iki kez harcanmasin
        SosyalAyar ayar;
        Oturum oturum;

        public Sosyal(string veriKlasoru) { dosya = Path.Combine(veriKlasoru, "oturum.dat"); }

        public bool Hazir { get { return ayar != null; } }
        public bool GirisVar { get { return oturum != null; } }

        public static bool GecerliAyar(SosyalAyar a)
        {
            Uri u;
            return a != null && !string.IsNullOrEmpty(a.anahtar) && Uri.TryCreate(a.url, UriKind.Absolute, out u) &&
                ((u.Scheme == "https" && u.Host.EndsWith(".supabase.co", StringComparison.Ordinal)) || (u.Scheme == "http" && u.IsLoopback));
        }

        public void Ayarla(SosyalAyar a)
        {
            lock (kilit)
            {
                if (!GecerliAyar(a)) { ayar = null; oturum = null; return; }
                bool ayni = ayar != null && ayar.url == a.url;
                ayar = a;
                if (!ayni) oturum = OturumOku();
            }
        }

        // ---- oturum dosyasi: Windows hesabina bagli sifrelenir ----

        Oturum OturumOku()
        {
            try
            {
                if (!File.Exists(dosya)) return null;
                var o = Yardimci.JsonOku<Oturum>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(dosya), null, DataProtectionScope.CurrentUser)));
                // Anahtar yalniz alindigi sunucuya gonderilir.
                return o != null && o.sunucu == ayar.url && !string.IsNullOrEmpty(o.yenileme) ? o : null;
            }
            catch (Exception) { return null; }
        }

        void OturumYaz(Oturum o)
        {
            oturum = o;
            try
            {
                if (o == null) File.Delete(dosya);
                else File.WriteAllBytes(dosya, ProtectedData.Protect(Encoding.UTF8.GetBytes(Yardimci.JsonYaz(o)), null, DataProtectionScope.CurrentUser));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ---- istek ----

        static string S(object o, string ad)
        {
            var d = o as Dictionary<string, object>;
            object v;
            return d != null && d.TryGetValue(ad, out v) && v != null ? v.ToString() : null;
        }

        class Yanit
        {
            public int Kod;
            public string Metin;
            public object Json
            {
                get
                {
                    try { return Yardimci.JsonOku<object>(Metin); }
                    catch (Exception) { return null; }
                }
            }
        }

        // Ag hatasinda WebException atar; sunucunun hata yaniti Yanit olarak doner.
        Yanit Gonder(string yol, object govde, string erisim, int sure)
        {
            var r = (HttpWebRequest)WebRequest.Create(Yardimci.GuvenliUri(ayar.url.TrimEnd('/') + yol));
            r.Method = "POST";
            r.ContentType = "application/json";
            r.UserAgent = "EndmgsLauncher";
            r.Timeout = r.ReadWriteTimeout = sure;
            r.AllowAutoRedirect = false;
            r.Headers["apikey"] = ayar.anahtar;
            if (erisim != null) r.Headers["Authorization"] = "Bearer " + erisim;
            byte[] veri = Encoding.UTF8.GetBytes(Yardimci.JsonYaz(govde));
            HttpWebResponse y;
            try
            {
                using (var s = r.GetRequestStream()) s.Write(veri, 0, veri.Length);
                y = (HttpWebResponse)r.GetResponse();
            }
            catch (WebException e)
            {
                y = e.Response as HttpWebResponse;
                if (y == null) throw;
            }
            using (y)
            using (var o = new StreamReader(y.GetResponseStream(), Encoding.UTF8))
                return new Yanit { Kod = (int)y.StatusCode, Metin = o.ReadToEnd() };
        }

        void OturumAl(Yanit y)
        {
            var j = y.Json;
            int sn;
            string erisim = S(j, "access_token"), yenileme = S(j, "refresh_token");
            if (erisim == null || yenileme == null) throw new LauncherHatasi("Sunucudan beklenmeyen bir yanıt geldi.");
            if (!int.TryParse(S(j, "expires_in"), out sn)) sn = 3600;
            OturumYaz(new Oturum { sunucu = ayar.url, erisim = erisim, yenileme = yenileme, bitis = DateTime.UtcNow.AddSeconds(sn) });
        }

        // eski: reddedilen erisim anahtari. Baska bir istek bu arada yenilediyse yeniden harcamaz.
        string Erisim(string eski)
        {
            lock (kilit)
            {
                if (ayar == null || oturum == null) throw new OturumBitti();
                if (oturum.erisim != eski && oturum.bitis > DateTime.UtcNow.AddSeconds(60)) return oturum.erisim;
                var y = Gonder("/auth/v1/token?grant_type=refresh_token", new { refresh_token = oturum.yenileme }, null, 15000);
                if (y.Kod == 200) { OturumAl(y); return oturum.erisim; }
                // Giris servisi anahtari reddettiyse oturum bitmistir; yogunluk, sunucu ve ayar hatalarinda oturum kalir.
                var j = y.Json;
                if (y.Kod >= 400 && y.Kod <= 403 && (S(j, "error_code") ?? S(j, "error")) != null) { OturumYaz(null); throw new OturumBitti(); }
                throw new LauncherHatasi("Arkadaşlık sunucusu şu an yanıt vermiyor.");
            }
        }

        string CagirMetin(string islev, object govde)
        {
            if (ayar == null) throw new OturumBitti();
            string e = Erisim(null);
            var y = Gonder("/rest/v1/rpc/" + islev, govde, e, 15000);
            if (y.Kod == 401)
            {
                y = Gonder("/rest/v1/rpc/" + islev, govde, Erisim(e), 15000);
                if (y.Kod == 401 && (S(y.Json, "code") ?? "").StartsWith("PGRST3", StringComparison.Ordinal)) { lock (kilit) OturumYaz(null); throw new OturumBitti(); }
            }
            if (y.Kod >= 200 && y.Kod < 300) return y.Metin;
            var j = y.Json;
            if (S(j, "code") == "P0001") throw new SosyalHata(S(j, "message"));
            throw new LauncherHatasi("Arkadaşlık sunucusu şu an yanıt vermiyor (" + y.Kod + ").");
        }

        public Task<string> Cagir(string islev, object govde) { return Task.Run(() => CagirMetin(islev, govde)); }

        public Task<Yoklama> Yokla(string oyun)
        {
            return Task.Run(() =>
            {
                var y = Yardimci.JsonOku<Yoklama>(CagirMetin("yokla", new { p_oyun = oyun }));
                if (y == null) throw new LauncherHatasi("Sunucudan beklenmeyen bir yanıt geldi.");
                y.arkadaslar = y.arkadaslar ?? new List<Kisi>();
                y.gelen = y.gelen ?? new List<Kisi>();
                y.giden = y.giden ?? new List<Kisi>();
                y.engelli = y.engelli ?? new List<Kisi>();
                return y;
            });
        }

        // Kapanirken: olursa olur, pencereyi bekletmez.
        public void Cevrimdisi()
        {
            var o = oturum;
            if (ayar == null || o == null || o.bitis < DateTime.UtcNow) return;
            try { Task.Run(() => Gonder("/rest/v1/rpc/cevrimdisi", new { }, o.erisim, 1500)).Wait(1500); }
            catch (Exception) { }
        }

        public Task Cikis()
        {
            var o = oturum;
            lock (kilit) OturumYaz(null);
            return Task.Run(() =>
            {
                if (o == null) return;
                try { Gonder("/rest/v1/rpc/cevrimdisi", new { }, o.erisim, 5000); }
                catch (Exception) { }
                try { Gonder("/auth/v1/logout?scope=local", new { }, o.erisim, 5000); }
                catch (Exception) { }
            });
        }

        public async Task HesapSil()
        {
            await Cagir("hesap_sil", new { });
            lock (kilit) OturumYaz(null);
        }

        // ---- giris ----

        static string Kodla(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        // tarayici: verilen adresi acar (testte sahte tarayici).
        public Task Giris(Action<string> tarayici, CancellationToken iptal)
        {
            return Task.Run(() =>
            {
                if (ayar == null) throw new LauncherHatasi("Arkadaşlık sunucusu ayarlı değil.");
                var b = new byte[48];
                using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
                string sir = Kodla(b), ozet;
                using (var h = SHA256.Create()) ozet = Kodla(h.ComputeHash(Encoding.ASCII.GetBytes(sir)));

                int kapi;
                var dinleyici = Dinle(out kapi);
                try
                {
                    string donus = "http://127.0.0.1:" + kapi + "/giris";
                    tarayici(ayar.url.TrimEnd('/') + "/auth/v1/authorize?provider=discord&redirect_to=" + Uri.EscapeDataString(donus) +
                        "&code_challenge=" + ozet + "&code_challenge_method=s256");
                    string kod = KoduBekle(dinleyici, iptal);
                    var y = Gonder("/auth/v1/token?grant_type=pkce", new { auth_code = kod, code_verifier = sir }, null, 15000);
                    if (y.Kod != 200) throw new LauncherHatasi("Giriş tamamlanamadı, tekrar dene.");
                    lock (kilit) OturumAl(y);
                }
                finally { dinleyici.Stop(); }
            });
        }

        static TcpListener Dinle(out int kapi)
        {
            foreach (int k in Kapilar)
            {
                try
                {
                    var d = new TcpListener(IPAddress.Loopback, k) { ExclusiveAddressUse = true };
                    d.Start();
                    kapi = k;
                    return d;
                }
                catch (SocketException) { }
            }
            throw new LauncherHatasi("Giriş için gereken bağlantı noktaları başka bir programda açık. Bilgisayarı yeniden başlatıp tekrar dene.");
        }

        static string KoduBekle(TcpListener d, CancellationToken iptal)
        {
            var sonuc = new TaskCompletionSource<string>();
            var son = DateTime.UtcNow.AddMinutes(5);
            while (!sonuc.Task.IsCompleted)
            {
                iptal.ThrowIfCancellationRequested();
                if (DateTime.UtcNow > son) throw new LauncherHatasi("Giriş 5 dakika içinde tamamlanmadı, tekrar dene.");
                if (!d.Pending()) { sonuc.Task.Wait(100); continue; }
                var b = d.AcceptTcpClient();
                // Tarayici bos baglanti da acabilir; biri digerini bekletmesin.
                Task.Run(() => Karsila(b, sonuc));
            }
            string s = sonuc.Task.Result;
            if (s == null) throw new LauncherHatasi("Giriş yapılmadı. Discord'da izin vermen gerekiyor.");
            return s;
        }

        static void Karsila(TcpClient b, TaskCompletionSource<string> sonuc)
        {
            try
            {
                using (b)
                {
                    b.ReceiveTimeout = b.SendTimeout = 5000;
                    var akis = b.GetStream();
                    var ilk = new StringBuilder();
                    int c;
                    // Basliklarin tamami okunmali; okunmamis veriyle kapanan baglantida tarayici sayfayi gosteremez.
                    while (ilk.Length < 65536 && !(ilk.Length >= 4 && ilk.ToString(ilk.Length - 4, 4) == "\r\n\r\n") && (c = akis.ReadByte()) >= 0) ilk.Append((char)c);
                    var p = ilk.ToString().Split('\r')[0].Split(' ');
                    if (p.Length < 2 || p[0] != "GET") return;
                    string yol = p[1];
                    bool bizim = yol == "/giris" || yol.StartsWith("/giris?", StringComparison.Ordinal);
                    string kod = null;
                    if (bizim)
                        foreach (var x in yol.Substring(yol.IndexOf('?') + 1).Split('&'))
                            if (x.StartsWith("code=", StringComparison.Ordinal)) kod = Uri.UnescapeDataString(x.Substring(5));
                    string baslik = kod != null ? "Giriş tamam" : "Giriş yapılmadı";
                    string yazi = kod != null ? "Bu sekmeyi kapatıp Endmgs Launcher'a dönebilirsin." : "Endmgs Launcher'a dönüp tekrar deneyebilirsin.";
                    byte[] g = Encoding.UTF8.GetBytes(!bizim ? "" : "<!doctype html><html lang=tr><meta charset=utf-8><title>Endmgs Launcher</title>" +
                        "<body style=\"background:#1c1e18;color:#e6e8e2;font:17px 'Segoe UI',sans-serif;display:grid;place-content:center;height:90vh;text-align:center\">" +
                        "<h1 style=\"font-size:30px;margin:0\">" + baslik + "</h1><p>" + yazi + "</p></body></html>");
                    byte[] bas = Encoding.ASCII.GetBytes("HTTP/1.1 " + (bizim ? "200 OK" : "404 Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " +
                        g.Length + "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n");
                    akis.Write(bas, 0, bas.Length);
                    akis.Write(g, 0, g.Length);
                    akis.Flush();
                    b.Client.Shutdown(SocketShutdown.Send);
                    if (bizim) sonuc.TrySetResult(string.IsNullOrEmpty(kod) ? null : kod);
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
        }

        public static void TarayicidaAc(string url)
        {
            Process.Start(new ProcessStartInfo(Yardimci.GuvenliUri(url).AbsoluteUri) { UseShellExecute = true });
        }

        // Profil resmi yalniz Discord'dan; baska adres arkadasin IP'sini ogrenmeye yarayabilirdi.
        public static bool GecerliAvatar(string url)
        {
            return url != null && url.StartsWith("https://cdn.discordapp.com/", StringComparison.Ordinal);
        }
    }
}
