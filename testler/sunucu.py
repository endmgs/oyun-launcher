"""Deneme sunucusu: Range destekli dosya sunucusu. /yavas/ yolu hizi sinirlar, /kopuk/ yarida keser."""
import http.server, os, sys, time
KOK = os.path.abspath(sys.argv[2])
class S(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def do_GET(self):
        yol = self.path.split("?")[0].lstrip("/")
        mod = yol.split("/")[0] if yol.split("/")[0] in ("yavas", "kopuk") else ""
        if mod: yol = yol[len(mod) + 1:]
        tam = os.path.abspath(os.path.join(KOK, yol))
        if not tam.startswith(KOK) or not os.path.isfile(tam):
            self.send_response(404); self.send_header("Content-Length", "0"); self.end_headers(); return
        boy, bas = os.path.getsize(tam), 0
        aralik = self.headers.get("Range")
        if aralik:
            bas = int(aralik.split("=")[1].split("-")[0])
            self.send_response(206); self.send_header("Content-Range", f"bytes {bas}-{boy-1}/{boy}")
        else: self.send_response(200)
        with open(os.path.join(KOK, "istekler.log"), "a") as l: l.write(f"{self.path} {bas}\n")
        self.send_header("Content-Length", str(boy - bas)); self.end_headers()
        kalan = (boy - bas) // 2 if mod == "kopuk" and not aralik else boy - bas
        with open(tam, "rb") as d:
            d.seek(bas)
            while kalan > 0:
                p = d.read(min(262144, kalan))
                try: self.wfile.write(p)
                except OSError: return
                kalan -= len(p)
                if mod == "yavas": time.sleep(0.03)
        if mod == "kopuk" and not aralik: self.close_connection = True; self.connection.close()
    def log_message(self, *a): pass
http.server.ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), S).serve_forever()
