#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]
// Versi uji: hanya katalog dan pencarian, belum ada keranjang, pesanan, atau Admin Panel.
use eframe::egui;

#[derive(serde::Deserialize)]
struct Product {
    name: String,
    category: String,
    price: u64,
    stock: u64,
    description: String,
    #[serde(rename = "requiresPrescription")]
    requires_prescription: bool,
}

fn catalog() -> Vec<Product> {
    let text = include_str!("../../desktop/MedicalStore.Core/products.json");
    serde_json::from_str(text.trim_start_matches('\u{feff}')).expect("katalog bawaan rusak")
}

fn rupiah(n: u64) -> String {
    let digits = n.to_string();
    let mut out = String::new();
    for (i, c) in digits.chars().enumerate() {
        if i > 0 && (digits.len() - i) % 3 == 0 {
            out.push('.');
        }
        out.push(c);
    }
    format!("Rp{out}")
}

struct App {
    products: Vec<Product>,
    search: String,
}

impl eframe::App for App {
    fn update(&mut self, ctx: &egui::Context, _: &mut eframe::Frame) {
        egui::CentralPanel::default().show(ctx, |ui| {
            ui.heading("Medical Store — Siantar, Sumatera Utara");
            ui.label("Versi uji Rust. Harga dan stok adalah contoh.");
            ui.add(egui::TextEdit::singleline(&mut self.search).hint_text("Cari produk..."));
            ui.separator();
            let query = self.search.to_lowercase();
            egui::ScrollArea::vertical().auto_shrink(false).show(ui, |ui| {
                for p in self.products.iter().filter(|p| p.name.to_lowercase().contains(&query)) {
                    ui.strong(&p.name);
                    let stock = if p.stock == 0 { "stok habis".to_string() } else { format!("stok {}", p.stock) };
                    let rx = if p.requires_prescription { " • wajib resep" } else { "" };
                    ui.label(format!("{} • {} • {stock}{rx}", p.category, rupiah(p.price)));
                    ui.label(&p.description);
                    ui.separator();
                }
            });
        });
    }
}

fn main() -> eframe::Result {
    let options = eframe::NativeOptions {
        viewport: egui::ViewportBuilder::default().with_inner_size([900.0, 650.0]),
        ..Default::default()
    };
    eframe::run_native("Medical Store (uji)", options, Box::new(|_| Ok(Box::new(App { products: catalog(), search: String::new() }))))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn katalog_terbaca() {
        assert_eq!(catalog().len(), 22);
    }

    #[test]
    fn format_rupiah() {
        assert_eq!(rupiah(5000), "Rp5.000");
        assert_eq!(rupiah(1325000), "Rp1.325.000");
    }
}
