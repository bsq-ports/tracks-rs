use std::ffi::c_char;

use crate::{
    base_provider_context::BaseProviderContext,
    ffi::{json, types::WrapVec3},
    point_definition::{PointDefinitionLike, vector3_point_definition::Vector3PointDefinition},
};

#[repr(C)]
pub struct Vector3InterpolationResult {
    pub value: WrapVec3,
    pub is_last: bool,
}

/// Parse a Vector3 point definition from a NUL-terminated UTF-8 JSON document.
///
/// # Safety
/// - `json` must be a valid, NUL-terminated UTF-8 C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_vector3_point_definition_from_json(
    json: *const c_char,
    context: *mut BaseProviderContext,
) -> *const Vector3PointDefinition {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_vector3_point_definition_from_json",
        std::ptr::null(),
        || {
            if context.is_null() {
                return std::ptr::null();
            }

            let parsed = unsafe { json::str_arg(json, "json") }.and_then(|text| {
                Vector3PointDefinition::parse_json_str(text, unsafe { &mut *context })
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
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_vector3(
    point_definition: *const Vector3PointDefinition,
    time: f32,
    context: *mut BaseProviderContext,
) -> Vector3InterpolationResult {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_interpolate_vector3",
        unsafe { std::mem::zeroed() },
        || {
            if point_definition.is_null() || context.is_null() {
                return unsafe { std::mem::zeroed() };
            }
            let point_definition = unsafe { &*point_definition };
            let (value, is_last) = point_definition.interpolate(time, unsafe { &*context });
            Vector3InterpolationResult {
                value: WrapVec3 {
                    x: value.x,
                    y: value.y,
                    z: value.z,
                },
                is_last,
            }
        },
    )
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector3_count(
    point_definition: *const Vector3PointDefinition,
) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_vector3_count", 0usize, || {
        if point_definition.is_null() {
            return 0usize;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.get_count()
    })
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector3_has_base_provider(
    point_definition: *const Vector3PointDefinition,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_vector3_has_base_provider", false, || {
        if point_definition.is_null() {
            return false;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.has_base_provider()
    })
}

/// Interpolates a Vector3 point definition at each of `len` times, writing the values to `out`.
/// Per-element `is_last` flags are not reported. Null pointers or `len == 0` are a no-op.
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `WrapVec3`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_vector3_batch(
    point_definition: *const Vector3PointDefinition,
    times: *const f32,
    out: *mut WrapVec3,
    len: usize,
    context: *const BaseProviderContext,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_interpolate_vector3_batch", (), || unsafe {
        super::interpolate_batch(point_definition, times, out, len, context)
    })
}

/// Frees a point definition returned by the matching constructor.
///
/// # Safety
/// - `point_definition` must be null or a pointer returned by the matching
///   `tracks_make_*_point_definition` function and not already freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_free_vector3_point_definition(
    point_definition: *mut Vector3PointDefinition,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_free_vector3_point_definition", (), || {
        if point_definition.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(point_definition));
        }
    })
}
