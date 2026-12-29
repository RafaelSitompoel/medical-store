"""Buat application.png/.ico/.icns dari branding/application.svg (butuh pillow + playwright)."""
import io, pathlib
from PIL import Image
from playwright.sync_api import sync_playwright
d = pathlib.Path(__file__).resolve().parents[2] / "branding"
with sync_playwright() as p:
    b = p.chromium.launch(); pg = b.new_page(viewport={"width": 1024, "height": 1024})
    pg.set_content("<body style='margin:0'>" + (d / "application.svg").read_text())
    im = Image.open(io.BytesIO(pg.screenshot(omit_background=True))).convert("RGBA"); b.close()
im.resize((512, 512), Image.LANCZOS).save(d / "application.png")
im.save(d / "application.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
im.save(d / "application.icns")
