use crate::base_provider_context::BaseProviderContext;
use crate::base_value::{BaseValue, WrapBaseValueType};
use crate::ffi::types::{WrapBaseValue, WrappedValues};
use crate::providers::base_ffi::{BaseFFIProvider, BaseFFIProviderValues};
use std::ffi::{CStr, c_void};
use std::ptr;

#[repr(C)]
pub enum PointDefinitionType {
    Float = 0,
    Vector3 = 1,
    Vector4 = 2,
    Quaternion = 3,
}

/// Create a new `BaseProviderContext` and return a raw pointer to it.
#[unsafe(no_mangle)]
pub extern "C" fn base_provider_context_create() -> *mut BaseProviderContext {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_provider_context_create", std::ptr::null_mut(), || {
        Box::into_raw(Box::new(BaseProviderContext::new()))
    })
}

/// Destroy a `BaseProviderContext` previously returned by `base_provider_context_create`.
///
/// # Safety
/// - `ctx` must be null or a pointer returned by `base_provider_context_create` that has not been destroyed yet.
/// - `ctx` must not be used after this call.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_destroy(ctx: *mut BaseProviderContext) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_provider_context_destroy", (), || {
        if ctx.is_null() {
            return;
        }

        unsafe {
            drop(Box::from_raw(ctx));
        }
    })
}

/// Create a `BaseFFIProviderValues` wrapper from a C function pointer and user value.
///
/// # Safety
/// - `func` must be a valid pointer to a `BaseFFIProvider` function table and not null.
/// - `user_value` is passed through as-is and its ownership remains with the caller.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_make_base_ffi_provider(
    func: *const BaseFFIProvider,
    user_value: *mut c_void,
) -> *mut BaseFFIProviderValues {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "tracks_make_base_ffi_provider",
        std::ptr::null_mut(),
        || {
            assert!(!func.is_null());

            let context = Box::new(BaseFFIProviderValues::new(func, user_value));

            Box::into_raw(context)
        },
    )
}

/// Set a base provider value by name. `value` is a `WrapBaseValue` (C layout) converted into `BaseValue`.
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `base` must be null or a valid, null-terminated C string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_set_value(
    ctx: *mut BaseProviderContext,
    base: *const std::os::raw::c_char,
    value: WrapBaseValue,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_provider_context_set_value", (), || {
        if ctx.is_null() || base.is_null() {
            return;
        }

        let ctx_ref = unsafe { &mut *ctx };
        let cstr = unsafe { CStr::from_ptr(base) };
        if let Ok(name) = cstr.to_str() {
            let bv: BaseValue = value.into();
            ctx_ref.set_values(name, bv);
        }
    })
}

/// Set `len` base provider values in one call: `names[i]` is set to `values[i]`.
/// Entries with a null or non-UTF-8 name, or a value of type `Unknown` (unset), are skipped.
///
/// Does nothing if `ctx`, `names` or `values` is null.
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `names` must point to `len` entries, each null or a valid, NUL-terminated C string.
/// - `values` must point to `len` readable `WrapBaseValue`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_set_values(
    ctx: *mut BaseProviderContext,
    names: *const *const std::os::raw::c_char,
    values: *const WrapBaseValue,
    len: usize,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_provider_context_set_values", (), || {
        if ctx.is_null() || names.is_null() || values.is_null() {
            return;
        }
        let ctx = unsafe { &mut *ctx };
        let names = unsafe { std::slice::from_raw_parts(names, len) };
        let values = unsafe { std::slice::from_raw_parts(values, len) };
        for (&name, &value) in names.iter().zip(values) {
            if name.is_null() || matches!(value.ty, WrapBaseValueType::Unknown) {
                continue;
            }
            if let Ok(name) = unsafe { CStr::from_ptr(name) }.to_str() {
                ctx.set_values(name, value.into());
            }
        }
    })
}

/// Get a base provider value by name as a `WrapBaseValue`.
/// The returned `WrapBaseValue` points into data owned by `ctx` (via slice pointer), callers must not free it.
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `base` must be null or a valid, null-terminated C string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_get_value(
    ctx: *const BaseProviderContext,
    base: *const std::os::raw::c_char,
) -> WrapBaseValue {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "base_provider_context_get_value",
        unsafe { std::mem::zeroed() },
        || {
            if ctx.is_null() || base.is_null() {
                return unsafe { std::mem::zeroed() };
            }

            let ctx_ref = unsafe { &*ctx };
            let cstr = unsafe { CStr::from_ptr(base) };
            if let Ok(name) = cstr.to_str() {
                let bvref = ctx_ref.get_values(name);
                let bv = bvref;

                bv.into()
            } else {
                unsafe { std::mem::zeroed() }
            }
        },
    )
}

/// Get base provider values as a pointer+length pair. The returned `WrappedValues` borrows data from `ctx`.
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `base` must be null or a valid, null-terminated C string.
/// - The returned pointer is only valid until `ctx` is next mutated or destroyed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_get_values_array(
    ctx: *const BaseProviderContext,
    base: *const std::os::raw::c_char,
) -> WrappedValues {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "base_provider_context_get_values_array",
        unsafe { std::mem::zeroed() },
        || {
            if ctx.is_null() || base.is_null() {
                return WrappedValues {
                    values: ptr::null(),
                    length: 0,
                };
            }

            let ctx_ref = unsafe { &*ctx };
            let cstr = unsafe { CStr::from_ptr(base) };
            if let Ok(name) = cstr.to_str() {
                let bvref = ctx_ref.get_values(name);
                let slice = bvref.as_slice_raw();
                WrappedValues {
                    values: slice.as_ptr(),
                    length: slice.len(),
                }
            } else {
                WrappedValues {
                    values: ptr::null(),
                    length: 0,
                }
            }
        },
    )
}

/// Get the type of the base provider value for `base` (Vec3/Quat/Vec4/Float)
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - `base` must be null or a valid, null-terminated C string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_get_type(
    ctx: *const BaseProviderContext,
    base: *const std::os::raw::c_char,
) -> WrapBaseValueType {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "base_provider_context_get_type",
        WrapBaseValueType::Unknown,
        || {
            if ctx.is_null() || base.is_null() {
                return WrapBaseValueType::Unknown;
            }

            let ctx_ref = unsafe { &*ctx };
            let cstr = unsafe { CStr::from_ptr(base) };
            if let Ok(name) = cstr.to_str() {
                match ctx_ref.get_values(name) {
                    BaseValue::Float(_) => WrapBaseValueType::Float,
                    BaseValue::Vector3(_) => WrapBaseValueType::Vec3,
                    BaseValue::Vector4(_) => WrapBaseValueType::Vec4,
                    BaseValue::Quaternion(_) => WrapBaseValueType::Quat,
                }
            } else {
                WrapBaseValueType::Unknown
            }
        },
    )
}

/// Call `update_providers` on the `BaseProviderContext` with a delta time.
///
/// # Safety
/// - `ctx` must be null or a valid pointer to a `BaseProviderContext`.
/// - No other reference to `ctx` may be in use during the call.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn base_provider_context_update(ctx: *mut BaseProviderContext, delta: f32) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("base_provider_context_update", (), || {
        if ctx.is_null() {
            return;
        }

        let ctx_ref = unsafe { &*ctx };
        ctx_ref.update_providers(delta);
    })
}
