use std::ffi::c_char;

use crate::{
    base_provider_context::BaseProviderContext,
    ffi::json,
    point_definition::{FloatPointDefinition, PointDefinitionLike},
};

#[repr(C)]
pub struct FloatInterpolationResult {
    pub value: f32,
    pub is_last: bool,
}

/// Parse a float point definition from a NUL-terminated UTF-8 JSON document.
///
/// # Safety
/// - `json` must be a valid, NUL-terminated UTF-8 C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_float_point_definition_from_json(
    json: *const c_char,
    context: *mut BaseProviderContext,
) -> *const FloatPointDefinition {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_float_point_definition_from_json",
        std::ptr::null(),
        || {
            if context.is_null() {
                return std::ptr::null();
            }

            let parsed = unsafe { json::str_arg(json, "json") }.and_then(|text| {
                FloatPointDefinition::parse_json_str(text, unsafe { &mut *context })
            });
            match parsed {
                Ok(point_definition) => Box::into_raw(Box::new(point_definition)) as _,
                Err(message) => {
                    crate::ffi::guard::set_last_error(message);
                    std::ptr::null()
                }
            }
        },
    )
}
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `FloatPointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_float(
    point_definition: *const FloatPointDefinition,
    time: f32,
    context: *mut BaseProviderContext,
) -> FloatInterpolationResult {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_interpolate_float",
        unsafe { std::mem::zeroed() },
        || {
            if point_definition.is_null() || context.is_null() {
                return unsafe { std::mem::zeroed() };
            }
            let point_definition = unsafe { &*point_definition };
            let (value, is_last) = point_definition.interpolate(time, unsafe { &*context });
            FloatInterpolationResult { value, is_last }
        },
    )
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `FloatPointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_float_count(
    point_definition: *const FloatPointDefinition,
) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_float_count", 0usize, || {
        if point_definition.is_null() {
            return 0usize;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.get_count()
    })
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `FloatPointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_float_has_base_provider(
    point_definition: *const FloatPointDefinition,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_float_has_base_provider", false, || {
        if point_definition.is_null() {
            return false;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.has_base_provider()
    })
}

/// Interpolates a float point definition at each of `len` times, writing the values to `out`.
/// Per-element `is_last` flags are not reported. Null pointers or `len == 0` are a no-op.
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `FloatPointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `f32`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_float_batch(
    point_definition: *const FloatPointDefinition,
    times: *const f32,
    out: *mut f32,
    len: usize,
    context: *const BaseProviderContext,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_interpolate_float_batch", (), || unsafe {
        super::interpolate_batch(point_definition, times, out, len, context)
    })
}

/// Frees a point definition returned by the matching constructor.
///
/// # Safety
/// - `point_definition` must be null or a pointer returned by the matching
///   `tracks_make_*_point_definition` function and not already freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_free_float_point_definition(
    point_definition: *mut FloatPointDefinition,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_free_float_point_definition", (), || {
        if point_definition.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(point_definition));
        }
    })
}
