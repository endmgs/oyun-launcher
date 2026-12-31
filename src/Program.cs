// Giris noktasi, launcher'in bilgisayara kurulmasi, guncellenmesi ve kaldirilmasi.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

[assembly: AssemblyTitle("Endmgs Launcher")]
[assembly: AssemblyProduct("Endmgs Launcher")]
[assembly: AssemblyCompany("endmgs")]
[assembly: AssemblyVersion(EndmgsLauncher.Program.Surum + ".0")]
[assembly: AssemblyFileVersion(EndmgsLauncher.Program.Surum + ".0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace EndmgsLauncher
{
    public static class Program
    {
        public const string Surum = "1.2.0";
        public const string VarsayilanKatalog = "https://raw.githubusercontent.com/endmgs/oyun-launcher/main/katalog.json";

        static Mutex tekKopya;

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);

        static string Parametre(string[] a, string ad, string yoksa)
        {
            int i = Array.IndexOf(a, ad);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : yoksa;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            string veri = Parametre(args, "--veri", Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EndmgsLauncher"));
            string katalog = Parametre(args, "--katalog", VarsayilanKatalog);

            if (args.Contains("--kaldir")) return Kurulum.Kaldir(veri);

            bool ilk;
            // --veri ile acilan deneme kopyasi asil launcher'la cakismasin.
            string ad = "EndmgsLauncher-" + Path.GetFullPath(veri).ToLowerInvariant().Replace('\\', '/');
            tekKopya = new Mutex(false, ad);
            try { ilk = tekKopya.WaitOne(args.Contains("--yeniden") ? 8000 : 0); }
            catch (AbandonedMutexException) { ilk = true; }
            if (!ilk) { AcikOlaniOneGetir(); return 0; }

            Kurulum.EskiyiTemizle();
            var uyg = new Application();
            uyg.DispatcherUnhandledException += (s, e) =>
            {
                try { File.AppendAllText(Path.Combine(veri, "hata.log"), DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n"); }
                catch (Exception) { }
                MessageBox.Show("Beklenmeyen bir hata oldu: " + e.Exception.Message, "Endmgs Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };
            try { uyg.Run(new Pencere(new Cekirdek(veri, katalog)).W); }
            finally { tekKopya.ReleaseMutex(); }
            return 0;
        }

        static void AcikOlaniOneGetir()
        {
            int ben = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Kurulum.BuExe)))
            {
                if (p.Id == ben || p.MainWindowHandle == IntPtr.Zero) continue;
                ShowWindow(p.MainWindowHandle, 9);
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
        }

        public static void YenidenBaslat(string exe)
        {
            // Kullanicinin verdigi parametreler (varsa) korunur.
            var a = Environment.GetCommandLineArgs().Skip(1).Where(x => x != "--yeniden")
                .Select(x => "\"" + x.TrimEnd('\\') + "\"");
            Process.Start(new ProcessStartInfo(exe, string.Join(" ", a) + " --yeniden") { UseShellExecute = false });
            Application.Current.Shutdown();
        }
    }

    public static class Kurulum
    {
        const string Ad = "Endmgs Launcher";
        const string KayitYolu = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\EndmgsLauncher";

        public static string BuExe { get { return Assembly.GetExecutingAssembly().Location; } }

        static string Klasor
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EndmgsLauncher"); }
        }

        static string KuruluExe { get { return Path.Combine(Klasor, "EndmgsLauncher.exe"); } }
        static string BaslatKisayolu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Ad + ".lnk"); } }

        public static bool KuruluYerdenCalisiyor
        {
            get { return string.Equals(BuExe, KuruluExe, StringComparison.OrdinalIgnoreCase); }
        }

        static string MasaustuYolu(string ad)
        {
            string temiz = string.Concat(ad.Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), temiz + ".lnk");
        }

        static void KisayolYaz(string lnk, string exe, string parametreler)
        {
            dynamic kabuk = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic k = kabuk.CreateShortcut(lnk);
            k.TargetPath = exe;
            k.Arguments = parametreler ?? "";
            k.WorkingDirectory = Path.GetDirectoryName(exe);
            k.Save();
        }

        public static void MasaustuKisayolu(string ad, string exe, string parametreler)
        {
            KisayolYaz(MasaustuYolu(ad), exe, parametreler);
        }

        public static void KisayolSil(string ad)
        {
            try { File.Delete(MasaustuYolu(ad)); } catch (Exception) { }
        }

        public static string Kur()
        {
            Directory.CreateDirectory(Klasor);
            if (File.Exists(KuruluExe)) KenaraAl(KuruluExe);
            File.Copy(BuExe, KuruluExe, true);
            KisayolYaz(BaslatKisayolu, KuruluExe, "");
            KisayolYaz(MasaustuYolu(Ad), KuruluExe, "");
            using (var k = Registry.CurrentUser.CreateSubKey(KayitYolu))
            {
                k.SetValue("DisplayName", Ad);
                k.SetValue("DisplayVersion", Program.Surum);
                k.SetValue("Publisher", "endmgs");
                k.SetValue("DisplayIcon", KuruluExe);
                k.SetValue("InstallLocation", Klasor);
                k.SetValue("UninstallString", "\"" + KuruluExe + "\" --kaldir");
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
            return KuruluExe;
        }

        // Calisan exe silinemez ama adi degistirilebilir; eskisi sonraki acilista silinir.
        static string KenaraAl(string exe)
        {
            string eski = exe + ".eski";
            if (File.Exists(eski)) File.Delete(eski);
            File.Move(exe, eski);
            return eski;
        }

        public static string KendiniDegistir(string yeni)
        {
            string exe = BuExe;
            string eski = KenaraAl(exe);
            try { File.Move(yeni, exe); }
            catch (Exception) { File.Move(eski, exe); throw; }
            return exe;
        }

        public static void EskiyiTemizle()
        {
            try { File.Delete(BuExe + ".eski"); } catch (Exception) { }
            if (!KuruluYerdenCalisiyor) return;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(KayitYolu, true))
                    if (k != null) k.SetValue("DisplayVersion", Program.Surum);
            }
            catch (Exception) { }
        }

        // Windows "Yuklu uygulamalar"dan cagrilir. Yalniz launcher'i siler, oyunlara dokunmaz.
        public static int Kaldir(string veri)
        {
            if (!KuruluYerdenCalisiyor) return 1;
            if (MessageBox.Show("Endmgs Launcher kaldırılsın mı?\n\nİndirdiğin oyunlar silinmez, şu klasörde kalır:\n" + veri,
                Ad, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 1;
            try
            {
                File.Delete(BaslatKisayolu);
                KisayolSil(Ad);
                Registry.CurrentUser.DeleteSubKeyTree(KayitYolu, false);
            }
            catch (Exception e) { MessageBox.Show("Kaldırılamadı: " + e.Message, Ad); return 1; }
            // Exe kendini silemedigi icin cikistan sonra cmd siler; rd /s kullanilmaz, klasor yalniz bossa gider.
            Process.Start(new ProcessStartInfo("cmd.exe",
                "/c ping -n 4 127.0.0.1 >nul & del /q \"" + KuruluExe + "\" \"" + KuruluExe + ".eski\" & rd \"" + Klasor + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
    }
}
