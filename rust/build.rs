fn main() {
    // informasi versi dan ikon pada file .exe
    if std::env::var("CARGO_CFG_TARGET_OS").as_deref() == Ok("windows") {
        winresource::WindowsResource::new()
            .set_icon("../branding/application.ico")
            .set("ProductName", "MedicalStore")
            .set("FileDescription", "Medical Store (versi uji Rust)")
            .compile()
            .expect("gagal menulis resource Windows");
    }
}
