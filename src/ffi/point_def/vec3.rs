use crate::{
    base_provider_context::BaseProviderContext,
    ffi::{
        json::{self, FFIJsonValue},
        types::WrapVec3,
    },
    point_definition::{PointDefinitionLike, vector3_point_definition::Vector3PointDefinition},
};

#[repr(C)]
pub struct Vector3InterpolationResult {
    pub value: WrapVec3,
    pub is_last: bool,
}

/// VECTOR3 POINT DEFINITION
///
/// # Safety
/// - `json` may be null; if non-null it must point to a valid `FFIJsonValue`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_vector3_point_definition(
    json: *const FFIJsonValue,
    context: *mut BaseProviderContext,
) -> *const Vector3PointDefinition {
    let value = unsafe { json::convert_json_value_to_serde(json) };
    match Vector3PointDefinition::try_parse(value, unsafe { &mut *context }) {
        Ok(definition) => Box::into_raw(Box::new(definition)),
        Err(_) => std::ptr::null(),
    }
}

/// Interpolate a Vector3 point definition at `time`.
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
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector3_count(
    point_definition: *const Vector3PointDefinition,
) -> usize {
    let point_definition = unsafe { &*point_definition };
    point_definition.get_count()
}

/// # Safety
/// - `point_definition` must be a valid pointer to a `Vector3PointDefinition`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_vector3_has_base_provider(
    point_definition: *const Vector3PointDefinition,
) -> bool {
    let point_definition = unsafe { &*point_definition };
    point_definition.has_base_provider()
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
    unsafe { super::interpolate_batch(point_definition, times, out, len, context) }
}
