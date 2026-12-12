use std::os::raw::c_float;

use bs_mapping_data::easing::{EasingFunction, NoodleEasing};

/// C-compatible wrapper for easing functions
#[unsafe(no_mangle)]
pub extern "C" fn interpolate_easing(easing_function: NoodleEasing, t: c_float) -> c_float {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("interpolate_easing", 0.0, || {
        easing_function.interpolate(t)
    })
}

/// Gets an easing function by index (useful for FFI where enums might be troublesome)
/// Returns Functions::EaseLinear if the index is out of bounds
#[unsafe(no_mangle)]
pub extern "C" fn get_easing_function_by_index(index: i32) -> NoodleEasing {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "get_easing_function_by_index",
        NoodleEasing::EaseLinear,
        || match index {
            0 => NoodleEasing::EaseLinear,
            1 => NoodleEasing::EaseStep,
            2 => NoodleEasing::EaseInQuad,
            3 => NoodleEasing::EaseOutQuad,
            4 => NoodleEasing::EaseInOutQuad,
            5 => NoodleEasing::EaseInCubic,
            6 => NoodleEasing::EaseOutCubic,
            7 => NoodleEasing::EaseInOutCubic,
            8 => NoodleEasing::EaseInQuart,
            9 => NoodleEasing::EaseOutQuart,
            10 => NoodleEasing::EaseInOutQuart,
            11 => NoodleEasing::EaseInQuint,
            12 => NoodleEasing::EaseOutQuint,
            13 => NoodleEasing::EaseInOutQuint,
            14 => NoodleEasing::EaseInSine,
            15 => NoodleEasing::EaseOutSine,
            16 => NoodleEasing::EaseInOutSine,
            17 => NoodleEasing::EaseInCirc,
            18 => NoodleEasing::EaseOutCirc,
            19 => NoodleEasing::EaseInOutCirc,
            20 => NoodleEasing::EaseInExpo,
            21 => NoodleEasing::EaseOutExpo,
            22 => NoodleEasing::EaseInOutExpo,
            23 => NoodleEasing::EaseInElastic,
            24 => NoodleEasing::EaseOutElastic,
            25 => NoodleEasing::EaseInOutElastic,
            26 => NoodleEasing::EaseInBack,
            27 => NoodleEasing::EaseOutBack,
            28 => NoodleEasing::EaseInOutBack,
            29 => NoodleEasing::EaseInBounce,
            30 => NoodleEasing::EaseOutBounce,
            31 => NoodleEasing::EaseInOutBounce,
            _ => NoodleEasing::EaseLinear,
        },
    )
}

/// Gets the total number of available easing functions
#[unsafe(no_mangle)]
pub extern "C" fn get_easing_function_count() -> i32 {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("get_easing_function_count", 0i32, || {
        32 // Update this if you add more functions
    })
}
