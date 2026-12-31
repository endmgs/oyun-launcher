"""Oyun ya da launcher sürümü yayınlar.

  python araclar/yayinla.py oyun sessiz-konak 1.0.1 "C:\\...\\SessizKonak" --yenilik "Kapı hatası düzeltildi"
  python araclar/yayinla.py launcher

--hazirla eklenirse yalnız zip ve katalog hazırlanır, internete hiçbir şey gönderilmez.
"""
import argparse, datetime, hashlib, json, os, re, subprocess, sys, zipfile

REPO = "endmgs/oyun-launcher"
KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
KATALOG = os.path.join(KOK, "katalog.json")
CIKTI = os.path.join(KOK, "cikti")


def calistir(*komut):
    subprocess.run(komut, cwd=KOK, check=True)


def ozet(yol):
    h = hashlib.sha256()
    with open(yol, "rb") as d:
        while parca := d.read(1 << 20):
            h.update(parca)
    return h.hexdigest()


def katalog_oku():
    with open(KATALOG, encoding="utf-8") as d:
        return json.load(d)


def katalog_yaz(k):
    with open(KATALOG, "w", encoding="utf-8", newline="\n") as d:
        json.dump(k, d, ensure_ascii=False, indent=2)
        d.write("\n")


def yayinla(etiket, baslik, dosya, notlar, son):
    # Önce dosya, sonra katalog: oyuncular olmayan bir dosyaya hiç yönlenmez.
    calistir("gh", "release", "create", etiket, dosya, "-R", REPO, "--title", baslik,
             "--notes", notlar, "--latest=" + ("true" if son else "false"))
    calistir("git", "add", "katalog.json", "gorseller")
    if subprocess.run(["git", "diff", "--cached", "--quiet"], cwd=KOK).returncode:
        calistir("git", "commit", "-m", baslik)
    calistir("git", "push")


def surum_denetle(s):
    if not re.fullmatch(r"\d+\.\d+\.\d+", s):
        sys.exit("Sürüm 1.2.3 biçiminde olmalı.")


def oyun(a):
    surum_denetle(a.surum)
    k = katalog_oku()
    o = next((x for x in k["oyunlar"] if x["id"] == a.id), None)
    if o is None:
        sys.exit(f"katalog.json içinde '{a.id}' yok. Önce oyunun bilgilerini oraya ekle.")
    if not os.path.isfile(os.path.join(a.klasor, o["exe"])):
        sys.exit(f"Klasörde {o['exe']} bulunamadı: {a.klasor}")

    os.makedirs(CIKTI, exist_ok=True)
    zipyol = os.path.join(CIKTI, f"{a.id}-{a.surum}.zip")
    toplam = 0
    print("Paketleniyor...")
    with zipfile.ZipFile(zipyol, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for klasor, _, dosyalar in os.walk(a.klasor):
            for ad in dosyalar:
                tam = os.path.join(klasor, ad)
                toplam += os.path.getsize(tam)
                z.write(tam, os.path.relpath(tam, a.klasor))

    etiket = f"{a.id}-v{a.surum}"
    o.update(surum=a.surum, tarih=a.tarih or datetime.date.today().isoformat(),
             url=f"https://github.com/{REPO}/releases/download/{etiket}/{os.path.basename(zipyol)}",
             sha256=ozet(zipyol), boyut=os.path.getsize(zipyol), kuruluBoyut=toplam, yenilikler=a.yenilik)
    katalog_yaz(k)
    print(f"Hazır: {zipyol} ({o['boyut'] // 1048576} MB)")
    if not a.hazirla:
        yayinla(etiket, f"{o['ad']} {a.surum}", zipyol, "\n".join("- " + y for y in a.yenilik) or o["slogan"], False)


def launcher(a):
    with open(os.path.join(KOK, "src", "Program.cs"), encoding="utf-8") as d:
        surum = re.search(r'Surum = "([^"]+)"', d.read()).group(1)
    calistir("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(KOK, "derle.ps1"))
    exe = os.path.join(CIKTI, "EndmgsLauncher.exe")
    k = katalog_oku()
    k["launcher"] = dict(surum=surum, sha256=ozet(exe), boyut=os.path.getsize(exe),
                         url=f"https://github.com/{REPO}/releases/download/launcher-v{surum}/EndmgsLauncher.exe")
    katalog_yaz(k)
    print(f"Hazır: {exe} (sürüm {surum})")
    if not a.hazirla:
        yayinla(f"launcher-v{surum}", f"Endmgs Launcher {surum}", exe,
                "EndmgsLauncher.exe dosyasını indirip çalıştır.", True)


p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
alt = p.add_subparsers(required=True)
po = alt.add_parser("oyun")
po.add_argument("id"); po.add_argument("surum"); po.add_argument("klasor")
po.add_argument("--yenilik", action="append", default=[], help="birden çok kez yazılabilir")
po.add_argument("--tarih", help="YYYY-AA-GG, yazılmazsa bugün")
po.add_argument("--hazirla", action="store_true")
po.set_defaults(f=oyun)
pl = alt.add_parser("launcher")
pl.add_argument("--hazirla", action="store_true")
pl.set_defaults(f=launcher)
a = p.parse_args()
a.f(a)
