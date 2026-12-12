//! Verifies that panics inside the C ABI are caught, reported and do not abort.

#![cfg(feature = "ffi")]

use std::ffi::{CStr, CString};

use tracks_rs::ffi::{
    guard::{
        tracks_rs_clear_last_error, tracks_rs_free_string, tracks_rs_last_error_message,
        tracks_rs_take_last_error, tracks_rs_version,
    },
    track::{track_create_named, track_destroy},
    tracks_holder::{
        tracks_holder_add_track, tracks_holder_count, tracks_holder_create, tracks_holder_destroy,
    },
};

unsafe fn take_error() -> Option<String> {
    let ptr = tracks_rs_take_last_error();
    if ptr.is_null() {
        return None;
    }
    let message = unsafe { CStr::from_ptr(ptr) }
        .to_string_lossy()
        .into_owned();
    unsafe { tracks_rs_free_string(ptr) };
    Some(message)
}

#[test]
fn version_is_exposed() {
    let ptr = tracks_rs_version();
    assert!(!ptr.is_null());
    let version = unsafe { CStr::from_ptr(ptr) }.to_str().unwrap();
    assert_eq!(version, env!("CARGO_PKG_VERSION"));
}

#[test]
fn duplicate_track_name_is_caught_and_reported() {
    unsafe {
        tracks_rs_clear_last_error();

        let holder = tracks_holder_create();
        assert!(!holder.is_null());

        let first = track_create_named(c"duplicate".as_ptr());
        let second = track_create_named(c"duplicate".as_ptr());
        assert!(!first.is_null() && !second.is_null());

        let key = tracks_holder_add_track(holder, first);
        assert!(!key.is_null(), "first insert should succeed");
        assert_eq!(tracks_holder_count(holder), 1);

        // The Rust implementation panics on a duplicate name. The firewall must
        // turn that into a null key + a readable error instead of aborting.
        let key = tracks_holder_add_track(holder, second);
        assert!(key.is_null(), "duplicate insert should fail");
        assert_eq!(tracks_holder_count(holder), 1);

        let error = take_error().expect("a panic message should be reported");
        assert!(
            error.contains("panic in tracks_holder_add_track"),
            "{error}"
        );
        assert!(error.contains("already exists"), "{error}");

        // The context is still usable after the caught panic.
        let third = track_create_named(c"fine".as_ptr());
        let key = tracks_holder_add_track(holder, third);
        assert!(!key.is_null());
        assert_eq!(tracks_holder_count(holder), 2);
        assert!(take_error().is_none());

        tracks_holder_destroy(holder);
    }
}

#[test]
fn peek_and_clear_error() {
    unsafe {
        tracks_rs_clear_last_error();
        assert!(tracks_rs_last_error_message().is_null());

        let holder = tracks_holder_create();
        let first = track_create_named(c"peek".as_ptr());
        let second = track_create_named(c"peek".as_ptr());
        tracks_holder_add_track(holder, first);
        tracks_holder_add_track(holder, second);

        let ptr = tracks_rs_last_error_message();
        assert!(!ptr.is_null());
        let message = CStr::from_ptr(ptr).to_string_lossy().into_owned();
        assert!(message.contains("panic in tracks_holder_add_track"));
        // Peek does not clear.
        assert!(!tracks_rs_last_error_message().is_null());

        tracks_rs_clear_last_error();
        assert!(tracks_rs_last_error_message().is_null());

        tracks_holder_destroy(holder);
    }
}

#[test]
fn null_strings_do_not_crash() {
    unsafe {
        let track = track_create_named(std::ptr::null());
        assert!(!track.is_null());
        track_destroy(track);
        let _ = CString::new("unused").unwrap();
    }
}
