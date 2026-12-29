//! Panic firewall and error reporting for the C ABI.
//!
//! Every exported `extern "C"` function in [`crate::ffi`] wraps its body in
//! [`catch`]. A Rust panic is caught before it can unwind across the FFI
//! boundary (which would abort the process on modern Rust), the panic message
//! is stored in a thread-local error slot, and a caller-supplied default value
//! is returned instead.
//!
//! Language bindings can call [`tracks_rs_take_last_error`] right after an FFI
//! call to retrieve (and clear) the message, then surface it as an exception.
//! The error slot is per-thread, so it must be read on the same thread that
//! made the failing call.

use std::any::Any;
use std::cell::RefCell;
use std::ffi::{CString, c_char};
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::ptr;
use std::sync::atomic::{AtomicU32, Ordering};

thread_local! {
    static LAST_ERROR: RefCell<Option<CString>> = const { RefCell::new(None) };
}

/// Bumped every time any thread stores an error. Hosts poll it through
/// [`tracks_rs_error_generation`] so a successful call costs one memory read
/// instead of a second FFI call to [`tracks_rs_take_last_error`].
static ERROR_GENERATION: AtomicU32 = AtomicU32::new(0);

/// Run `body`, catching any panic and returning `default` if it panics.
///
/// `function` is only used to make the stored error message readable.
pub fn catch<R, F>(function: &'static str, default: R, body: F) -> R
where
    F: FnOnce() -> R,
{
    match catch_unwind(AssertUnwindSafe(body)) {
        Ok(value) => value,
        Err(payload) => {
            let message = panic_message(payload.as_ref());
            set_last_error(format!("panic in {function}: {message}"));
            default
        }
    }
}

fn panic_message(payload: &(dyn Any + Send)) -> String {
    if let Some(message) = payload.downcast_ref::<&'static str>() {
        (*message).to_owned()
    } else if let Some(message) = payload.downcast_ref::<String>() {
        message.clone()
    } else {
        "Box<dyn Any>".to_owned()
    }
}

/// Store an error message for the current thread, replacing any previous one.
pub fn set_last_error(message: String) {
    // CString cannot contain interior NUL bytes; replace them instead of
    // silently dropping the whole message.
    let sanitized = message.replace('\0', " ");
    let c_string = CString::new(sanitized)
        .unwrap_or_else(|_| CString::new("unknown error").expect("static string is valid"));

    LAST_ERROR.with(|slot| {
        *slot.borrow_mut() = Some(c_string);
    });
    // After the store, so a host that sees the new generation also finds the error.
    ERROR_GENERATION.fetch_add(1, Ordering::Release);
}

/// Address of a counter that increases every time any thread records an error.
///
/// Read it once and keep the pointer: it is valid for the life of the library.
/// A thread that remembers the value it last saw only needs
/// [`tracks_rs_take_last_error`] when the counter has changed. The counter is
/// shared by all threads, so a change may come from another thread, in which
/// case `tracks_rs_take_last_error` returns null.
///
/// # Safety
/// - This function is FFI-safe and does not unwind. Read the counter atomically
///   (for example with a volatile 32-bit load).
#[unsafe(no_mangle)]
pub extern "C" fn tracks_rs_error_generation() -> *const u32 {
    ERROR_GENERATION.as_ptr().cast_const()
}

/// Take the last error message for the current thread.
///
/// Returns a newly allocated, NUL-terminated string owned by the caller, or a
/// null pointer when no error is pending. Free the result with
/// [`tracks_rs_free_string`].
///
/// # Safety
/// - This function is FFI-safe and does not unwind.
#[unsafe(no_mangle)]
pub extern "C" fn tracks_rs_take_last_error() -> *mut c_char {
    LAST_ERROR.with(|slot| match slot.borrow_mut().take() {
        Some(c_string) => c_string.into_raw(),
        None => ptr::null_mut(),
    })
}

/// Borrow the last error message for the current thread without clearing it.
///
/// The returned pointer is owned by the library and remains valid until the
/// error slot is mutated or the thread exits. Prefer
/// [`tracks_rs_take_last_error`] when the caller needs to keep the string.
///
/// # Safety
/// - This function is FFI-safe and does not unwind.
#[unsafe(no_mangle)]
pub extern "C" fn tracks_rs_last_error_message() -> *const c_char {
    LAST_ERROR.with(|slot| match slot.borrow().as_ref() {
        Some(c_string) => c_string.as_ptr(),
        None => ptr::null(),
    })
}

/// Clear the last error message for the current thread.
///
/// # Safety
/// - This function is FFI-safe and does not unwind.
#[unsafe(no_mangle)]
pub extern "C" fn tracks_rs_clear_last_error() {
    LAST_ERROR.with(|slot| {
        *slot.borrow_mut() = None;
    });
}

/// Free a string previously returned by [`tracks_rs_take_last_error`].
///
/// # Safety
/// - `value` must be null or a pointer returned by [`tracks_rs_take_last_error`]
///   that has not already been freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_rs_free_string(value: *mut c_char) {
    if value.is_null() {
        return;
    }

    unsafe {
        drop(CString::from_raw(value));
    }
}

/// Version of the native library, as a static NUL-terminated string.
///
/// # Safety
/// - The returned pointer is static and must not be freed.
#[unsafe(no_mangle)]
pub extern "C" fn tracks_rs_version() -> *const c_char {
    static VERSION: &str = concat!(env!("CARGO_PKG_VERSION"), "\0");
    VERSION.as_ptr() as *const c_char
}
