use std::ffi::c_char;

use crate::{
    base_provider_context::BaseProviderContext,
    ffi::{json, types::WrapQuat},
    point_definition::{
        PointDefinitionLike, quaternion_point_definition::QuaternionPointDefinition,
    },
};

#[repr(C)]
pub struct QuaternionInterpolationResult {
    pub value: WrapQuat,
    pub is_last: bool,
}

/// Parse a quaternion point definition from a NUL-terminated UTF-8 JSON document.
///
/// # Safety
/// - `json` must be a valid, NUL-terminated UTF-8 C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_quat_point_definition_from_json(
    json: *const c_char,
    context: *mut BaseProviderContext,
) -> *const QuaternionPointDefinition {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_quat_point_definition_from_json",
        std::ptr::null(),
        || {
            if context.is_null() {
                return std::ptr::null();
            }

            let parsed = unsafe { json::str_arg(json, "json") }.and_then(|text| {
                QuaternionPointDefinition::parse_json_str(text, unsafe { &mut *context })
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

/// Interpolate a Quaternion point definition at `time`.
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `QuaternionPointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_quat(
    point_definition: *const QuaternionPointDefinition,
    time: f32,
    context: *mut BaseProviderContext,
) -> QuaternionInterpolationResult {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_interpolate_quat",
        unsafe { std::mem::zeroed() },
        || {
            if point_definition.is_null() || context.is_null() {
                return unsafe { std::mem::zeroed() };
            }
            let point_definition = unsafe { &*point_definition };
            let (value, is_last) = point_definition.interpolate(time, unsafe { &*context });
            QuaternionInterpolationResult {
                value: WrapQuat {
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
/// - `point_definition` must be a valid pointer to a `QuaternionPointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_quat_count(
    point_definition: *const QuaternionPointDefinition,
) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_quat_count", 0usize, || {
        if point_definition.is_null() {
            return 0usize;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.get_count()
    })
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `QuaternionPointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_quat_has_base_provider(
    point_definition: *const QuaternionPointDefinition,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_quat_has_base_provider", false, || {
        if point_definition.is_null() {
            return false;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.has_base_provider()
    })
}

/// Interpolates a Quaternion point definition at each of `len` times, writing the values to `out`.
/// Per-element `is_last` flags are not reported. Null pointers or `len == 0` are a no-op.
///
/// # Safety
/// - `point_definition` must be a valid pointer to a `QuaternionPointDefinition`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `WrapQuat`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_quat_batch(
    point_definition: *const QuaternionPointDefinition,
    times: *const f32,
    out: *mut WrapQuat,
    len: usize,
    context: *const BaseProviderContext,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_interpolate_quat_batch", (), || unsafe {
        super::interpolate_batch(point_definition, times, out, len, context)
    })
}

/// Frees a point definition returned by the matching constructor.
///
/// # Safety
/// - `point_definition` must be null or a pointer returned by the matching
///   `tracks_make_*_point_definition` function and not already freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_free_quat_point_definition(
    point_definition: *mut QuaternionPointDefinition,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_free_quat_point_definition", (), || {
        if point_definition.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(point_definition));
        }
    })
}
