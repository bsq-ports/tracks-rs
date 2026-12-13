use crate::animation::track::Track;
use crate::animation::tracks_holder::TrackKey;
use crate::animation::tracks_holder::TracksHolder;
use crate::base_provider_context::BaseProviderContext;
use crate::ffi::track::{CPathPropertiesValues, CPropertiesValues, TrackKeyFFI};
use std::ffi::CStr;
use std::ptr;

/// Create a new `TracksHolder` and return a raw pointer to it.
#[unsafe(no_mangle)]
pub extern "C" fn tracks_holder_create() -> *mut TracksHolder {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_create", std::ptr::null_mut(), || {
        let h = TracksHolder::new();
        Box::into_raw(Box::new(h))
    })
}

/// Destroy a `TracksHolder` previously returned by `tracks_holder_create`.
///
/// # Safety
/// - `holder` must be null or a pointer returned by `tracks_holder_create` that has not been destroyed yet.
/// - `holder` and any track pointers obtained from it must not be used after this call.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_destroy(holder: *mut TracksHolder) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_destroy", (), || {
        if holder.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(holder));
        }
    })
}

/// Add a `Track` to the holder. Takes ownership of the `Track` pointer passed in.
/// Returns a `TrackKeyFFI` identifying the inserted track, or null-equivalent on error.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - `track` must be null or a pointer returned by `track_create_named` (or `track_create`); ownership moves to the holder, so it must not be used or freed afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_add_track(
    holder: *mut TracksHolder,
    track: *mut Track,
) -> TrackKeyFFI {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_add_track", TrackKeyFFI::null(), || {
        if holder.is_null() || track.is_null() {
            return TrackKeyFFI::null();
        }

        let holder_ref = unsafe { &mut *holder };

        // take ownership of the track pointer
        let boxed = unsafe { Box::from_raw(track) };
        let track_val = *boxed; // move out of box

        let key: TrackKey = holder_ref.add_track(track_val);

        TrackKeyFFI::from(key)
    })
}

/// Get an immutable pointer to a `Track` by `TrackKeyFFI`.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - The returned pointer is only valid until the holder is next mutated or destroyed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_track(
    holder: *const TracksHolder,
    key: TrackKeyFFI,
) -> *const Track {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_get_track", std::ptr::null(), || {
        if holder.is_null() {
            return ptr::null();
        }

        let holder_ref = unsafe { &*holder };
        let tk: TrackKey = key.into();

        match holder_ref.get_track(tk) {
            Some(t) => t as *const Track,
            None => ptr::null(),
        }
    })
}

/// Get a mutable pointer to a `Track` by `TrackKeyFFI`.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - The returned pointer is only valid until the holder is next mutated or destroyed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_track_mut(
    holder: *mut TracksHolder,
    key: TrackKeyFFI,
) -> *mut Track {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_get_track_mut", std::ptr::null_mut(), || {
        if holder.is_null() {
            return ptr::null_mut();
        }

        let holder_ref = unsafe { &mut *holder };
        let tk: TrackKey = key.into();

        match holder_ref.get_track_mut(tk) {
            Some(t) => t as *mut Track,
            None => ptr::null_mut(),
        }
    })
}

/// Look up a track by name and return a pointer to it (const).
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - `name` must be null or a valid, null-terminated C string.
/// - The returned pointer is only valid until the holder is next mutated or destroyed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_track_by_name(
    holder: *const TracksHolder,
    name: *const std::os::raw::c_char,
) -> *const Track {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_get_track_by_name", std::ptr::null(), || {
        if holder.is_null() || name.is_null() {
            return ptr::null();
        }

        let holder_ref = unsafe { &*holder };
        let cstr = unsafe { CStr::from_ptr(name) };
        if let Ok(s) = cstr.to_str() {
            match holder_ref.get_track_by_name(s) {
                Some(t) => t as *const Track,
                None => ptr::null(),
            }
        } else {
            ptr::null()
        }
    })
}

/// Get the `TrackKeyFFI` for a track with the given name, or null-equivalent if not found.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - `name` must be null or a valid, null-terminated C string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_track_key(
    holder: *mut TracksHolder,
    name: *const std::os::raw::c_char,
) -> TrackKeyFFI {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_get_track_key", TrackKeyFFI::null(), || {
        if holder.is_null() || name.is_null() {
            return TrackKeyFFI::null();
        }

        let holder_ref = unsafe { &mut *holder };
        let cstr = unsafe { CStr::from_ptr(name) };
        match cstr.to_str().ok().and_then(|s| holder_ref.get_track_key(s)) {
            Some(s) => TrackKeyFFI::from(s),
            None => TrackKeyFFI::null(),
        }
    })
}

/// Return number of tracks in the holder.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_count(holder: *const TracksHolder) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_count", 0usize, || {
        if holder.is_null() {
            return 0;
        }

        let holder_ref = unsafe { &*holder };
        // SlotMap::len is available on the field; we access it via its internal field
        holder_ref.len()
    })
}

/// One path sample request for `tracks_holder_get_path_properties_values_batch`:
/// the track to sample and the object's lifetime time (0..1) on it.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct CPathQuery {
    pub track_key: TrackKeyFFI,
    pub time: f32,
}

/// Copy the current property values of `len` tracks, looked up by key, in one call:
/// `out[i]` receives the values of `keys[i]`. A null or unknown key yields empty values.
///
/// Does nothing if `holder`, `keys` or `out` is null.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - `keys` must point to `len` readable keys, and `out` to `len` writable `CPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_properties_values_batch(
    holder: *const TracksHolder,
    keys: *const TrackKeyFFI,
    len: usize,
    out: *mut CPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_holder_get_properties_values_batch", (), || {
        let Some(holder) = (unsafe { holder.as_ref() }) else {
            return;
        };
        if keys.is_null() || out.is_null() {
            return;
        }
        let keys = unsafe { std::slice::from_raw_parts(keys, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for (slot, &key) in out.iter_mut().zip(keys) {
            *slot = match holder.get_track(key.into()) {
                Some(track) => CPropertiesValues::from_map(&track.properties),
                None => CPropertiesValues::default(),
            };
        }
    })
}

/// Interpolate the path properties of many (track, time) pairs in one call, across any
/// number of tracks: `out[i]` receives the values of `queries[i].track_key` at
/// `queries[i].time`. A null or unknown key yields empty values.
///
/// Does nothing if any pointer is null.
///
/// # Safety
/// - `holder` must be null or a valid pointer to a `TracksHolder`.
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `queries` must point to `len` readable entries, and `out` to `len` writable `CPathPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_holder_get_path_properties_values_batch(
    holder: *const TracksHolder,
    queries: *const CPathQuery,
    len: usize,
    ctx: *const BaseProviderContext,
    out: *mut CPathPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_holder_get_path_properties_values_batch",
        (),
        || {
            let (Some(holder), Some(ctx)) = (unsafe { holder.as_ref() }, unsafe { ctx.as_ref() })
            else {
                return;
            };
            if queries.is_null() || out.is_null() {
                return;
            }
            let queries = unsafe { std::slice::from_raw_parts(queries, len) };
            let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
            for (slot, query) in out.iter_mut().zip(queries) {
                *slot = match holder.get_track(query.track_key.into()) {
                    Some(track) => {
                        CPathPropertiesValues::from_map(&track.path_properties, query.time, ctx)
                    }
                    None => CPathPropertiesValues::default(),
                };
            }
        },
    )
}
