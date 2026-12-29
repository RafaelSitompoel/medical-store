"""Uji halaman Download (jalankan setelah npm run build && npm run preview).
File uji dan manifest uji disuntikkan lewat route interception, tidak ikut dirilis."""
import gzip, hashlib, json, sys
from playwright.sync_api import sync_playwright, expect
BASE = "http://localhost:4173"
failed, errors = [], []
def check(n, c):
    print(("LULUS " if c else "GAGAL ") + n); c or failed.append(n)
data = bytes(range(256)) * 4096
rel = {"url": "/downloads/uji.zip", "fileName": "uji.zip", "version": "0.0.1", "size": len(data),
       "sha256": hashlib.sha256(data).hexdigest(), "date": "2026-12-28"}
with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_page(viewport={"width": 1440, "height": 900}, accept_downloads=True)
    pg.on("pageerror", lambda e: errors.append(str(e)))
    pg.goto(BASE); pg.locator("[data-test=nav-download]").click(); pg.wait_for_url("**/download")
    expect(pg.locator("h1")).to_have_text("Download Medical Store Application")
    expect(pg.locator("[data-test=none]")).to_be_visible()
    check("tanpa file: tidak ada tombol download", pg.locator("[data-test=download]").count() == 0)
    pg.reload(); expect(pg.locator("[data-test=none]")).to_be_visible(); check("refresh /download", True)
    for w, h in [(1280, 720), (1024, 768), (768, 1024), (390, 844), (320, 640)]:
        pg.set_viewport_size({"width": w, "height": h}); pg.goto(BASE + "/download"); pg.wait_for_selector("[data-test=none]")
        check(f"tanpa overflow {w}px", not pg.evaluate("document.documentElement.scrollWidth > innerWidth"))
    pg.goto(BASE); pg.get_by_label("Menu").click(); pg.locator("[data-test=menu-download]").click(); pg.wait_for_url("**/download")
    check("tombol download di menu ponsel", True)
    pg.set_viewport_size({"width": 1440, "height": 900})

    mode = {"m": "missing"}
    def file(route):
        head = route.request.method == "HEAD"
        if mode["m"] == "missing": return route.fulfill(status=404, body="")
        if mode["m"] == "drop" and not head: return route.abort("connectionreset")
        if mode["m"] == "gzip":
            body = gzip.compress(data)
            return route.fulfill(status=200, body=b"" if head else body, content_type="application/zip",
                                 headers={"content-encoding": "gzip", "content-length": str(len(body))})
        body = data[:-10] + b"x" * 10 if mode["m"] == "corrupt" else data
        route.fulfill(status=200, body=body, content_type="application/zip")
    pg.route("**/downloads/manifest.json", lambda r: r.fulfill(json={"releases": {"win-portable": rel}}))
    pg.route("**/downloads/uji.zip*", file)
    pg.goto(BASE + "/download"); card = pg.locator("[data-test=dl-win-portable]")
    expect(card).to_contain_text("File tidak ditemukan"); check("file hilang terdeteksi", True)
    mode["m"] = "drop"; card.locator("[data-test=retry]").click(); card.locator("[data-test=download]").click()
    expect(card).to_contain_text("Koneksi terputus"); check("koneksi putus ditangani", True)
    mode["m"] = "corrupt"; card.locator("[data-test=retry]").click(); card.locator("[data-test=download]").click()
    expect(card).to_contain_text("checksum"); check("file rusak ditolak", True)
    mode["m"] = "ok"; card.locator("[data-test=retry]").click()
    check("info versi, ukuran, arsitektur, tanggal", all(t in card.inner_text() for t in ("0.0.1", "1.0 MB", "x64", "28 Desember 2026")))
    with pg.expect_download() as d: card.locator("[data-test=download]").click()
    check("unduhan sama persis dengan sumber", open(d.value.path(), "rb").read() == data and d.value.suggested_filename == "uji.zip")
    mode["m"] = "gzip"; pg.reload()
    expect(card.locator("[data-test=download]")).to_be_visible(); check("kiriman terkompresi tidak dianggap rusak", True)
    check(f"tanpa error JavaScript {errors}", not errors)
    b.close()
sys.exit(1 if failed else 0)
