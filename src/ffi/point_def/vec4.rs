use std::ffi::c_char;

use crate::{
    base_provider_context::BaseProviderContext,
    ffi::{json, types::WrapVec4},
    point_definition::{PointDefinitionLike, Vector4PointDefinition},
};

#[repr(C)]
pub struct Vector4InterpolationResult {
    pub value: WrapVec4,
    pub is_last: bool,
}

/// Parse a Vector4 point definition from a NUL-terminated UTF-8 JSON document.
///
/// # Safety
/// - `json` must be a valid, NUL-terminated UTF-8 C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_vector4_point_definition_from_json(
    json: *const c_char,
    context: *mut BaseProviderContext,
) -> *const Vector4PointDefinition {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_vector4_point_definition_from_json",
        std::ptr::null(),
        || {
            if context.is_null() {
                return std::ptr::null();
            }

            let parsed = unsafe { json::str_arg(json, "json") }.and_then(|text| {
                Vector4PointDefinition::parse_json_str(text, unsafe { &mut *context })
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
/// - `point_definition` must be a valid pointer to a `Vector4PointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_vector4(
    point_definition: *const Vector4PointDefinition,
    time: f32,
    context: *mut BaseProviderContext,
) -> Vector4InterpolationResult {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_interpolate_vector4",
        unsafe { std::mem::zeroed() },
        || {
            if point_definition.is_null() || context.is_null() {
                return unsafe { std::mem::zeroed() };
            }
            let point_definition = unsafe { &*point_definition };
            let (value, is_last) = point_definition.interpolate(time, unsafe { &*context });
            Vector4InterpolationResult {
                value: WrapVec4 {
                    x: value.x,
                    y: value.y,
                    z: value.z,
                    w: value.w,
                },
                is_last,
            }
        },
    )
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector4PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector4_count(
    point_definition: *const Vector4PointDefinition,
) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_vector4_count", 0usize, || {
        if point_definition.is_null() {
            return 0usize;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.get_count()
    })
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector4PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector4_has_base_provider(
    point_definition: *const Vector4PointDefinition,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_vector4_has_base_provider", false, || {
        if point_definition.is_null() {
            return false;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.has_base_provider()
    })
}

/// Interpolates a Vector4 point definition at each of `len` times, writing the values to `out`.
/// Per-element `is_last` flags are not reported. Null pointers or `len == 0` are a no-op.
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector4PointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `WrapVec4`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_vector4_batch(
    point_definition: *const Vector4PointDefinition,
    times: *const f32,
    out: *mut WrapVec4,
    len: usize,
    context: *const BaseProviderContext,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_interpolate_vector4_batch", (), || unsafe {
        super::interpolate_batch(point_definition, times, out, len, context)
    })
}

/// Frees a point definition returned by the matching constructor.
///
/// # Safety
/// - `point_definition` must be null or a pointer returned by the matching
///   `tracks_make_*_point_definition` function and not already freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_free_vector4_point_definition(
    point_definition: *mut Vector4PointDefinition,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_free_vector4_point_definition", (), || {
        if point_definition.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(point_definition));
        }
    })
}
