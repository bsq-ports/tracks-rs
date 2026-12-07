use std::ffi::c_char;

use crate::{
    base_provider_context::BaseProviderContext,
    base_value::WrapBaseValueType,
    ffi::{json, types::WrapBaseValue},
    point_definition::{PointDefinitionLike, base_point_definition},
};

/// Parse a base point definition from a NUL-terminated UTF-8 JSON document.
///
/// # Safety
/// - `json` must be a valid, NUL-terminated UTF-8 C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_base_point_definition_from_json(
    json: *const c_char,
    ty: WrapBaseValueType,
    context: *mut BaseProviderContext,
) -> *mut base_point_definition::BasePointDefinition {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_base_point_definition_from_json",
        std::ptr::null_mut(),
        || {
            if context.is_null() {
                return std::ptr::null_mut();
            }

            let parsed = unsafe { json::str_arg(json, "json") }.and_then(|text| {
                base_point_definition::BasePointDefinition::from_json_str(text, ty, unsafe {
                    &mut *context
                })
            });
            match parsed {
                Ok(point_definition) => Box::into_raw(Box::new(point_definition)),
                Err(message) => {
                    crate::ffi::guard::set_last_error(message);
                    std::ptr::null_mut()
                }
            }
        },
    )
}

/// BASE POINT DEFINITION FREE
///
/// # Safety
/// - `point_definition` must be a pointer previously returned by `tracks_make_base_point_definition_from_json`.
/// - After calling this function the pointer is invalid and must not be used again.
/// - Passing a null pointer is allowed and is a no-op.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_point_definition_free(
    point_definition: *mut base_point_definition::BasePointDefinition,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_point_definition_free", (), || {
        if point_definition.is_null() {
            return;
        }

        unsafe {
            let _ = Box::from_raw(point_definition);
        };
    })
}

/// Interpolate a base point definition at a given time.
///
/// # Safety
/// - `point_definition` must be a valid, non-null pointer to a `BasePointDefinition`.
/// - `is_last_out` must be a valid, non-null pointer to a `bool` to receive the `is_last` flag.
/// - `context` must be a valid pointer to `BaseProviderContext` for the duration of the call.
/// - This function does not take ownership of any pointers passed in.
/// - Do not rely on the returned `WrapBaseValue` containing any borrowed references; it is an owned value.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_interpolate_base_point_definition(
    point_definition: *const base_point_definition::BasePointDefinition,
    time: f32,
    is_last_out: *mut bool,
    context: *mut BaseProviderContext,
) -> WrapBaseValue {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_interpolate_base_point_definition",
        unsafe { std::mem::zeroed() },
        || {
            if point_definition.is_null() || is_last_out.is_null() || context.is_null() {
                return unsafe { std::mem::zeroed() };
            }
            let point_definition = unsafe { &*point_definition };
            let (value, is_last) = point_definition.interpolate(time, unsafe { &*context });
            unsafe { *is_last_out = is_last };

            WrapBaseValue::from(value)
        },
    )
}

/// Return number of points in the point definition.
///
/// # Safety
/// - `point_definition` must be a valid, non-null pointer to a `BasePointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_base_point_definition_count(
    point_definition: *const base_point_definition::BasePointDefinition,
) -> usize {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_base_point_definition_count", 0usize, || {
        if point_definition.is_null() {
            return 0usize;
        }
        let point_definition = unsafe { &*point_definition };
        point_definition.get_count()
    })
}

/// Check whether the point definition references a base provider.
///
/// # Safety
/// - `point_definition` must be a valid, non-null pointer to a `BasePointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_base_point_definition_has_base_provider(
    point_definition: *const base_point_definition::BasePointDefinition,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_base_point_definition_has_base_provider",
        false,
        || {
            if point_definition.is_null() {
                return false;
            }
            let point_definition = unsafe { &*point_definition };
            point_definition.has_base_provider()
        },
    )
}

/// Get the `WrapBaseValueType` of the point definition.
/// # Safety
/// - `point_definition` must be a valid, non-null pointer to a `BasePointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_base_point_definition_get_type(
    point_definition: *const base_point_definition::BasePointDefinition,
) -> WrapBaseValueType {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_base_point_definition_get_type",
        WrapBaseValueType::Unknown,
        || {
            if point_definition.is_null() {
                return WrapBaseValueType::Unknown;
            }
            let point_definition = unsafe { &*point_definition };
            point_definition.get_type()
        },
    )
}
