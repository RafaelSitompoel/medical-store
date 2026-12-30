"""Uji end-to-end. Jalankan: npm run build && npm run preview, lalu python tests/e2e.py
Butuh: pip install playwright && playwright install chromium"""
import sys, re
from playwright.sync_api import sync_playwright, expect

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:4173"
passed, failed, console, external = [], [], [], []

def check(name, cond):
    (passed if cond else failed).append(name)
    print(("LULUS " if cond else "GAGAL ") + name, flush=True)

with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_context(viewport={"width": 1440, "height": 900}).new_page()
    pg.set_default_timeout(8000)
    pg.on("console", lambda m: m.type in ("error", "warning") and console.append(m.text))
    pg.on("pageerror", lambda e: console.append(str(e)))
    pg.on("request", lambda r: not r.url.startswith((BASE, "data:")) and external.append(r.url))
    pg.on("dialog", lambda d: d.accept())
    go = lambda path: (pg.goto(BASE + path), pg.wait_for_selector("main h1, main h2"))
    toast = lambda text: expect(pg.locator('[data-test=toast]', has_text=text).first).to_be_visible()
    card = lambda name: pg.locator('[data-test=product]', has=pg.get_by_role("heading", name=name, exact=True)).first
    stock = lambda name: card(name).locator('[data-test=stock]').inner_text()

    go("/")
    y = lambda s: pg.locator(s).first.bounding_box()["y"]
    check("urutan layout: navbar, hero, featured, view all, footer",
          y("header") < y("[data-test=hero]") < y("[data-test=featured]") < y("[data-test=view-all]") < y("[data-test=footer]"))
    check("8 featured product", pg.locator('[data-test=featured] [data-test=product]').count() == 8)
    t = lambda: pg.locator('.marquee-track').evaluate("e=>getComputedStyle(e).transform")
    a = t(); pg.wait_for_timeout(500); check("marquee bergerak", a != t())
    layer = pg.locator('.layer').first
    a = layer.evaluate("e=>getComputedStyle(e).transform")
    pg.mouse.move(1300, 200); pg.mouse.move(900, 500); pg.wait_for_timeout(500)
    b1 = layer.evaluate("e=>getComputedStyle(e).transform"); check("parallax mouse", a != b1)
    pg.mouse.wheel(0, 500); pg.wait_for_timeout(600)
    check("parallax scroll", b1 != layer.evaluate("e=>getComputedStyle(e).transform"))

    for label, path in [("Shop", "/shop"), ("About", "/about"), ("Blog", "/blog"), ("Contact", "/contact"), ("Home", "/")]:
        pg.locator("header nav ul").get_by_role("link", name=label).click()
        pg.wait_for_url(BASE + path)
        expect(pg.locator("header nav ul [aria-current=page]")).to_have_text(label)
    check("menu navbar berpindah halaman + indikator aktif", True)
    pg.get_by_label("Account").click(); pg.wait_for_url("**/account")
    pg.locator("header a[href='/cart']").click(); pg.wait_for_url("**/cart")
    check("ikon account & cart", True)
    go("/"); pg.get_by_role("link", name="Learn More").click(); pg.wait_for_url("**/about"); check("Learn More", True)
    go("/"); pg.get_by_role("link", name="Shop Now").click(); pg.wait_for_url("**/shop"); check("Shop Now", True)
    go("/"); pg.locator("[data-test=view-all]").click(); pg.wait_for_url("**/shop"); check("View All Products", True)

    # pencarian, filter, sorting, load more
    cards = pg.locator('[data-test=product]')
    check("shop awal 8 produk", cards.count() == 8)
    pg.locator('[data-test=more]').click(); check("load more", cards.count() == 16)
    pg.fill("input[name=q]", "vitamin"); pg.wait_for_timeout(300)
    check("search shop", cards.count() >= 2 and all("itamin" in x for x in cards.all_inner_texts()))
    go("/shop?cat=Suplemen"); check("filter kategori", cards.count() == 3)
    go("/shop"); pg.fill("input[name=min]", "100000"); pg.fill("input[name=max]", "150000"); pg.wait_for_timeout(300)
    check("filter harga", cards.count() == 3)
    def prices(): return [int(re.sub(r"\D", "", x)) for x in cards.locator("p.text-lg").all_inner_texts()]
    go("/shop"); pg.select_option("select[name=sort]", "asc"); pg.wait_for_timeout(300); v = prices(); check("sorting naik", v == sorted(v))
    pg.select_option("select[name=sort]", "desc"); pg.wait_for_timeout(300); v = prices(); check("sorting turun", v == sorted(v, reverse=True))
    pg.reload(); pg.wait_for_selector("[data-test=product]"); check("filter bertahan setelah refresh", prices() == v)
    pg.get_by_role("button", name="Hapus filter").click()
    pg.get_by_label("Search").click(); pg.fill("[role=dialog] input", "oximeter")
    pg.locator("[role=dialog] a").first.click(); pg.wait_for_url("**/product/oximeter"); check("search navbar -> detail", True)
    pg.get_by_label("Search").click(); pg.fill("[role=dialog] input", "kasa"); pg.keyboard.press("Enter")
    pg.wait_for_url("**/shop?q=kasa"); expect(cards).to_have_count(1); check("submit search -> shop", True)

    # quick view, wishlist, resep, stok habis
    go("/shop"); card("Vitamin C 500 mg").locator("[data-test=quick]").click()
    check("quick view", pg.locator("[data-test=modal]").is_visible())
    pg.keyboard.press("Escape"); check("quick view ditutup (Esc)", pg.locator("[data-test=modal]").count() == 0)
    card("Vitamin C 500 mg").locator("[data-test=wish]").click(); toast("wishlist")
    go("/account"); check("wishlist tersimpan setelah refresh", cards.count() == 1)
    cards.locator("[data-test=wish]").click(); pg.wait_for_timeout(300); check("hapus wishlist", cards.count() == 0)
    pg.evaluate("""() => new Promise((ok) => { indexedDB.open('toko-obat').onsuccess = (e) => {
        const t = e.target.result.transaction('products', 'readwrite'), s = t.objectStore('products')
        s.get('zinc').onsuccess = (r) => s.put({ ...r.target.result, stock: 0 })
        t.oncomplete = () => { e.target.result.close(); ok() } } })""")
    go("/shop?q=zinc"); check("stok 0 tidak bisa dibeli", card("Zinc 10 mg").locator("[data-test=add]").is_disabled())
    go("/product/amoxicillin"); check("obat resep tanpa Add to Cart", pg.locator("main .grid").first.locator("[data-test=add]").count() == 0)
    pg.get_by_role("link", name="Tanya apoteker").first.click(); pg.wait_for_url("**/contact**")
    check("tanya apoteker mengisi pesan", "Amoxicillin" in pg.input_value("textarea[name=message]"))

    # detail + keranjang
    go("/product/tensimeter")
    for _ in range(2): pg.get_by_label("Tambah jumlah").first.click()
    pg.locator("main [data-test=add]").first.click(); toast("masuk keranjang")
    check("qty dari detail = 3", pg.locator("[data-test=badge]").inner_text() == "3")
    go("/shop"); card("Paracetamol 500 mg").locator("[data-test=add]").click(); toast("masuk keranjang")
    go("/cart"); pg.reload(); pg.wait_for_selector("[data-test=line]")
    lines = pg.locator("[data-test=line]")
    check("keranjang bertahan setelah refresh", lines.count() == 2)
    total = pg.locator("[data-test=total]")
    check("total benar", re.sub(r"\D", "", total.inner_text()) == str(3*325000 + 8000))
    par = lines.filter(has_text="Paracetamol")
    par.get_by_label("Tambah jumlah").click(); expect(total).to_contain_text("991.000"); check("update quantity", True)
    par.locator("[data-test=remove]").click(); expect(lines).to_have_count(1); check("remove cart", True)

    # checkout
    go("/checkout"); pg.get_by_role("button", name="Buat Pesanan").click()
    expect(pg.locator("[data-test=error]").first).to_be_visible()
    check("validasi form kosong", pg.locator("[data-test=error]").count() == 2 and "/checkout" in pg.url)
    pg.fill("input[name=name]", "Uji Pelanggan"); pg.fill("input[name=phone]", "abc")
    pg.check("input[value=antar]"); pg.get_by_role("button", name="Buat Pesanan").click(); pg.wait_for_timeout(300)
    check("validasi HP & alamat", pg.locator("[data-test=error]").count() == 2)
    pg.fill("input[name=phone]", "081200000000"); pg.fill("textarea[name=address]", "Alamat uji nomor satu")
    pg.get_by_role("button", name="Buat Pesanan").click(); pg.wait_for_url("**/orders?new=*")
    orders = pg.locator("[data-test=order]"); expect(orders).to_have_count(1)
    check("checkout membuat pesanan", "975.000" in orders.inner_text())
    check("keranjang kosong sesudah checkout", pg.locator("[data-test=badge]").count() == 0)
    pg.reload(); pg.wait_for_selector("[data-test=order]"); check("riwayat bertahan setelah refresh", orders.count() == 1)
    go("/shop"); check("stok berkurang 8 -> 5", "5" in stock("Tensimeter Digital"))
    go("/orders"); pg.locator("[data-test=cancel]").click(); expect(pg.locator("[data-test=status]")).to_have_text("Dibatalkan")
    go("/shop"); check("batal mengembalikan stok", "8" in stock("Tensimeter Digital"))
    go("/orders"); pg.locator("[data-test=delete]").click(); expect(orders).to_have_count(0); check("hapus riwayat", True)

    # gagal simpan tidak boleh tampil sukses
    go("/shop?q=oralit"); card("Oralit (3 sachet)").locator("[data-test=add]").click(); toast("masuk keranjang")
    go("/checkout"); pg.fill("input[name=name]", "Uji Pelanggan"); pg.fill("input[name=phone]", "081200000000")
    pg.evaluate("""()=>{const o=IDBObjectStore.prototype.put; IDBObjectStore.prototype.put=function(...a){
      if(this.name==='orders') throw new Error('Penyimpanan penuh'); return o.apply(this,a)}}""")
    pg.get_by_role("button", name="Buat Pesanan").click(); toast("Penyimpanan penuh")
    check("gagal simpan: tetap di checkout", "/checkout" in pg.url)
    go("/shop?q=oralit"); check("gagal simpan: stok tidak berubah (rollback)", "80" in stock("Oralit (3 sachet)"))
    check("gagal simpan: keranjang utuh", pg.locator("[data-test=badge]").inner_text() == "1")

    # newsletter, kontak, profil, info toko, blog
    go("/"); nl = pg.locator("[data-test=newsletter]")
    nl.locator("input").fill("salah"); nl.locator("button").click(); toast("tidak valid")
    nl.locator("input").fill("uji@example.com"); nl.locator("button").click(); toast("tersimpan")
    nl.locator("input").fill("uji@example.com"); nl.locator("button").click(); toast("sudah terdaftar")
    check("newsletter: validasi, simpan, tolak duplikat", True)
    go("/account"); check("newsletter bertahan", pg.get_by_text("uji@example.com").count() == 1)
    pg.fill("[data-test=profile] input[name=name]", "Uji Profil"); pg.get_by_role("button", name="Simpan profil").click(); toast("Profil disimpan")
    go("/account"); check("profil bertahan", pg.input_value("input[name=name]") == "Uji Profil")
    go("/contact"); pg.get_by_role("button", name="Simpan pesan").click()
    expect(pg.locator("[data-test=error]")).to_have_count(3); check("validasi kontak", True)
    pg.fill("input[name=name]", "Uji Kontak"); pg.fill("input[name=contact]", "uji@example.com"); pg.fill("textarea", "Pesan percobaan saja.")
    pg.get_by_role("button", name="Simpan pesan").click(); toast("tersimpan")
    go("/contact"); check("pesan bertahan", pg.locator("[data-test=message]").count() == 1)
    pg.locator("[data-test=message] button").click(); expect(pg.locator("[data-test=message]")).to_have_count(0); check("hapus pesan", True)
    pg.locator("[data-test=edit-info]").click(); pg.fill("[data-test=info-form] input[name=address]", "Alamat contoh uji")
    pg.locator("[data-test=info-form] button", has_text="Simpan").click(); toast("disimpan")
    pg.reload(); pg.wait_for_selector("main h1"); check("edit alamat bertahan", "Alamat contoh uji" in pg.locator("[data-test=footer]").inner_text())
    go("/blog"); pg.get_by_role("button", name="Alat Kesehatan").click(); check("filter blog", pg.locator("[data-test=post]").count() == 1)
    pg.locator("[data-test=post]").click(); pg.wait_for_url("**/blog/mengukur-tekanan-darah"); check("detail artikel", True)

    # semua route, gambar, teks terlarang, overflow
    routes = ["/", "/shop", "/product/p3k", "/about", "/blog", "/blog/menyimpan-obat", "/contact", "/cart", "/checkout", "/orders", "/account", "/tidak-ada"]
    for w, h in [(1440, 900), (1280, 720), (768, 1024), (390, 844), (360, 740), (320, 640)]:
        pg.set_viewport_size({"width": w, "height": h})
        bad = []
        for r in routes:
            go(r); pg.wait_for_timeout(250)
            pg.evaluate("async()=>{for(const i of document.images){i.loading='eager'; await i.decode().catch(()=>{})}}")
            if pg.evaluate("document.documentElement.scrollWidth > innerWidth"): bad.append(r + " overflow")
            if pg.evaluate("[...document.images].some(i=>!i.naturalWidth)"): bad.append(r + " gambar rusak")
            if "jakarta" in pg.content().lower(): bad.append(r + " teks terlarang")
            wide = pg.evaluate("""[...document.querySelectorAll('header a, header button, main button, main input, main select')]
              .some(e=>{const r=e.getBoundingClientRect(); return r.width && (r.right>innerWidth+1||r.left<-1)})""")
            if wide: bad.append(r + " elemen terpotong")
        check(f"{len(routes)} route di {w}x{h} {bad or ''}", not bad)
    pg.set_viewport_size({"width": 390, "height": 844}); go("/")
    pg.get_by_label("Menu").click(); pg.locator("header ul").last.get_by_role("link", name="Blog").click(); pg.wait_for_url("**/blog")
    check("menu mobile", True)

    check(f"console bersih {console[:5]}", not console)
    check(f"tanpa request keluar {external[:3]}", not external)
    b.close()
print(f"\n{len(passed)} lulus, {len(failed)} gagal")
sys.exit(1 if failed else 0)
