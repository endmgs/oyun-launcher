"""Deneme icin sahte Supabase: Discord girisi (PKCE), tek kullanimlik yenileme anahtari, islev cagirma.

  python sahte_supabase.py KAPI                       islevler hazir yanit verir
  python sahte_supabase.py KAPI psql.exe PGKAPI       islevler gercek PostgreSQL'de calisir (supabase_taklidi.sql + kurulum.sql)

/test/... adresleri davranisi degistirir: kullanici?id=UUID, reddet, sure?sn=N, oturumlari-iptal, bozuk?n=N, cagri
"""
import base64, hashlib, http.server, json, re, subprocess, sys, threading, urllib.parse as up, uuid

PSQL, PGKAPI = (sys.argv[2], sys.argv[3]) if len(sys.argv) > 3 else (None, None)
KILIT = threading.Lock()
D = dict(kullanici=str(uuid.UUID(int=1)), reddet=False, sure=3600, bozuk=0, cagri=[])
KODLAR, YENILEME, ERISIM = {}, {}, {}


def oturum(kim):
    e, y = "e-" + uuid.uuid4().hex, "y-" + uuid.uuid4().hex
    ERISIM[e], YENILEME[y] = kim, kim
    return dict(access_token=e, refresh_token=y, token_type="bearer", expires_in=D["sure"], user=dict(id=kim))


def pg(islev, govde, kim):
    if not re.fullmatch(r"[a-z_]+", islev) or not all(re.fullmatch(r"[a-z_]+", k) for k in govde):
        return 404, dict(code="PGRST202", message="yok")
    metin = lambda v: "null" if v is None else "'" + str(v).replace("'", "''") + "'"
    arg = ", ".join(f"{k} => {metin(v)}" for k, v in govde.items())
    iddia = metin(json.dumps(dict(sub=kim, role="authenticated")))
    sql = (f"\\set VERBOSITY verbose\nbegin; set local role authenticated; select set_config('request.jwt.claims', {iddia}, true) \\g /dev/null\n"
           f"select coalesce(to_json(public.{islev}({arg})), 'null'); commit;\n").replace("/dev/null", "NUL")
    r = subprocess.run([PSQL, "-h", "127.0.0.1", "-p", PGKAPI, "-U", "postgres", "-v", "ON_ERROR_STOP=1", "-qAtX"],
                       input=sql.encode(), capture_output=True, env={**__import__("os").environ, "PGCLIENTENCODING": "UTF8"})
    h = re.search(r"^(?:psql:[^:]*:\d+: )?(?:ERROR|HATA):\s+(\w{5}): (.*)$", r.stderr.decode(errors="replace"), re.M)
    if h: return 403 if h[1] == "42501" else 400, dict(code=h[1], message=h[2].strip())
    if r.returncode: return 500, dict(message=r.stderr.decode(errors="replace"))
    return 200, json.loads(r.stdout.decode().strip() or "null")


def hazir(islev, govde, kim):
    if islev == "yokla":
        return 200, dict(ben=dict(id=kim, ad="deneme", avatar=None), gelen=[], giden=[], engelli=[],
                         arkadaslar=[dict(id=str(uuid.UUID(int=2)), ad="ayşe", avatar=None, cevrimici=True, oyun=govde.get("p_oyun"), once=3)])
    if islev == "istek_gonder": return 400, dict(code="P0001", message="Bu adda bir oyuncu bulunamadı.")
    return 204, None


class S(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def yaz(self, kod, nesne=None, **basliklar):
        g = b"" if nesne is None else json.dumps(nesne, ensure_ascii=False).encode()
        self.send_response(kod)
        for k, v in basliklar.items(): self.send_header(k, v)
        self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(g)))
        self.end_headers(); self.wfile.write(g)

    def do_GET(self):
        u = up.urlparse(self.path); s = dict(up.parse_qsl(u.query))
        with KILIT:
            if u.path == "/auth/v1/authorize":
                if s.get("provider") != "discord" or s.get("code_challenge_method") != "s256" or not re.fullmatch(r"[\w-]{43}", s.get("code_challenge", "")) \
                        or not re.fullmatch(r"http://127\.0\.0\.1:[^./]*/giris", s.get("redirect_to", "")):
                    return self.yaz(400, dict(error_code="validation_failed"))
                if D["reddet"]:
                    D["reddet"] = False
                    return self.yaz(302, Location=s["redirect_to"] + "?error=access_denied&error_description=x#error=access_denied")
                kod = str(uuid.uuid4()); KODLAR[kod] = (s["code_challenge"], D["kullanici"])
                return self.yaz(302, Location=s["redirect_to"] + "?code=" + kod)
            if u.path == "/test/kullanici": D["kullanici"] = s["id"]
            elif u.path == "/test/reddet": D["reddet"] = True
            elif u.path == "/test/sure": D["sure"] = int(s["sn"])
            elif u.path == "/test/bozuk": D["bozuk"] = int(s["n"])
            elif u.path == "/test/oturumlari-iptal": YENILEME.clear(); ERISIM.clear()
            elif u.path == "/test/oturum": return self.yaz(200, oturum(s["id"]))
            elif u.path == "/test/cagri": return self.yaz(200, D["cagri"])
            else: return self.yaz(404)
        self.yaz(200, {})

    def do_POST(self):
        u = up.urlparse(self.path); s = dict(up.parse_qsl(u.query))
        govde = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}")
        if self.headers.get("apikey") != "sb_publishable_deneme": return self.yaz(401, dict(message="Invalid API key"))
        kim = ERISIM.get(self.headers.get("Authorization", "")[7:])
        with KILIT:
            D["cagri"].append(self.path)
            if D["bozuk"] > 0: D["bozuk"] -= 1; return self.yaz(503, dict(message="bakim"))
            if u.path == "/auth/v1/token" and s.get("grant_type") == "pkce":
                ozet, kisi = KODLAR.pop(govde.get("auth_code"), (None, None))
                gelen = base64.urlsafe_b64encode(hashlib.sha256(govde.get("code_verifier", "").encode()).digest()).rstrip(b"=").decode()
                return self.yaz(200, oturum(kisi)) if ozet == gelen else self.yaz(400, dict(code=400, error_code="bad_code_verifier", msg="x"))
            if u.path == "/auth/v1/token" and s.get("grant_type") == "refresh_token":
                kisi = YENILEME.pop(govde.get("refresh_token"), None)
                return self.yaz(200, oturum(kisi)) if kisi else self.yaz(400, dict(code=400, error_code="refresh_token_not_found", msg="x"))
            if u.path == "/auth/v1/logout":
                ERISIM.pop(self.headers.get("Authorization", "")[7:], None); return self.yaz(204)
        if u.path.startswith("/rest/v1/rpc/"):
            if not kim: return self.yaz(401, dict(code="PGRST303", message="JWT expired"))
            return self.yaz(*(pg if PSQL else hazir)(u.path[13:], govde, kim))
        self.yaz(404)

    def log_message(self, *a): pass


http.server.ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), S).serve_forever()
