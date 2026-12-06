//! Helpers for FFI functions that take JSON text.

use std::ffi::{CStr, c_char};

/// Borrow a NUL-terminated UTF-8 C string argument named `what`.
///
/// # Safety
/// - `ptr` must be null or point to a valid NUL-terminated C string that outlives `'a`.
pub(crate) unsafe fn str_arg<'a>(ptr: *const c_char, what: &str) -> Result<&'a str, String> {
    if ptr.is_null() {
        return Err(format!("{what} must not be null"));
    }
    unsafe { CStr::from_ptr(ptr) }
        .to_str()
        .map_err(|error| format!("{what} is not valid UTF-8: {error}"))
}

/// Deserialize the beatmap's named point definitions (`{ "name": [[...], ...], ... }`)
/// straight from a NUL-terminated JSON object. Null yields an empty map.
///
/// # Safety
/// - `json` must be null or point to a valid NUL-terminated C string.
#[cfg(feature = "json")]
pub(crate) unsafe fn named_point_defs(
    json: *const c_char,
) -> Result<ahash::HashMap<String, serde_json::Value>, String> {
    if json.is_null() {
        return Ok(Default::default());
    }
    let text = unsafe { str_arg(json, "named point definitions") }?;
    serde_json::from_str(text).map_err(|error| format!("invalid named point definitions: {error}"))
}
