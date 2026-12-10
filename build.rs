#[cfg(feature = "ffi")]
extern crate cbindgen;

fn main() {
    #[cfg(feature = "ffi")]
    {
        use std::env;
        let crate_dir = env::var("CARGO_MANIFEST_DIR").unwrap();
        unsafe {
            // This is required for cbindgen to run `cargo expand` on bs-mapping-data
            // so it can read the NoodleEasing enum which is defined via macro.
            //
            // # Safety
            // safe since this is a single-thread environment.
            env::set_var("RUSTC_BOOTSTRAP", "1");
        }

        println!("crate_dir: {crate_dir}");

        let config = cbindgen::Config::from_root_or_default(&crate_dir);

        cbindgen::Builder::new()
            .with_crate(crate_dir)
            .with_config(config)
            .with_language(cbindgen::Language::C)
            .with_namespaces(&["Tracks", "ffi"])
            .with_cpp_compat(true)
            .with_pragma_once(true)
            .generate()
            .expect("Unable to generate bindings")
            .write_to_file("./shared/bindings.h");
    }
}
