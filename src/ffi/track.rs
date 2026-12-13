use slotmap::{Key, KeyData};

use crate::{
    animation::{
        game_object::GameObject,
        property::{PathProperty, ValueProperty},
        track::{PathPropertiesMap, PropertiesMap, PropertyNames, Track},
        tracks_holder::TrackKey,
    },
    base_provider_context::BaseProviderContext,
    ffi::types::{FloatOption, QuatOption, Vec3Option, Vec4Option},
};
use std::{
    ffi::{CStr, CString, c_char},
    ptr,
    rc::Rc,
};

// C-compatible callback function type for game object modifications
// Parameters: game_object, was_added (true for added, false for removed), user_data
pub type CGameObjectCallback = extern "C" fn(GameObject, bool, *mut std::ffi::c_void);

#[repr(C)]
#[derive(Clone, Copy)]
pub struct TrackKeyFFI(u64);

impl TrackKeyFFI {
    pub fn null() -> Self {
        TrackKeyFFI(u64::MAX)
    }

    /// Whether this key is the null sentinel returned on error.
    pub fn is_null(self) -> bool {
        self.0 == u64::MAX
    }

    /// Raw key value, for language bindings and comparisons.
    pub fn value(self) -> u64 {
        self.0
    }
}

impl From<TrackKeyFFI> for TrackKey {
    fn from(ffi_key: TrackKeyFFI) -> Self {
        if ffi_key.0 == u64::MAX {
            return TrackKey::null();
        }

        TrackKey::from(KeyData::from_ffi(ffi_key.0))
    }
}

impl From<TrackKey> for TrackKeyFFI {
    fn from(key: TrackKey) -> Self {
        if key == TrackKey::null() {
            return TrackKeyFFI::null();
        }
        TrackKeyFFI(key.data().as_ffi())
    }
}

#[repr(C)]
pub struct CPropertiesMap {
    // using the pointers reduces the size of the struct
    // to 112 bytes from 312 bytes

    // Noodle
    pub position: *mut ValueProperty,
    pub offset_position: *mut ValueProperty,
    pub rotation: *mut ValueProperty,
    pub offset_rotation: *mut ValueProperty,
    pub scale: *mut ValueProperty,
    pub local_rotation: *mut ValueProperty,
    pub local_position: *mut ValueProperty,
    pub dissolve: *mut ValueProperty,
    pub dissolve_arrow: *mut ValueProperty,
    pub time: *mut ValueProperty,
    pub cuttable: *mut ValueProperty,

    // Chroma
    pub color: *mut ValueProperty,
    pub attentuation: *mut ValueProperty, // PropertyType::linear
    pub fog_offset: *mut ValueProperty,   // PropertyType::linear
    pub height_fog_start_y: *mut ValueProperty, // PropertyType::linear
    pub height_fog_height: *mut ValueProperty, // PropertyType::linear
}

#[repr(C)]
pub struct CPathPropertiesMap {
    pub position: *mut PathProperty,
    pub offset_position: *mut PathProperty,
    pub rotation: *mut PathProperty,
    pub offset_rotation: *mut PathProperty,
    pub scale: *mut PathProperty,
    pub local_rotation: *mut PathProperty,
    pub local_position: *mut PathProperty,
    pub definite_position: *mut PathProperty,
    pub dissolve: *mut PathProperty,
    pub dissolve_arrow: *mut PathProperty,
    pub cuttable: *mut PathProperty,
    pub color: *mut PathProperty,
}

impl CPathPropertiesMap {
    /// Pointers into `map`'s built-in path properties.
    pub(crate) fn from_map(map: &mut PathPropertiesMap) -> Self {
        CPathPropertiesMap {
            position: &mut map.position,
            offset_position: &mut map.offset_position,
            rotation: &mut map.rotation,
            offset_rotation: &mut map.offset_rotation,
            scale: &mut map.scale,
            local_rotation: &mut map.local_rotation,
            local_position: &mut map.local_position,
            definite_position: &mut map.definite_position,
            dissolve: &mut map.dissolve,
            dissolve_arrow: &mut map.dissolve_arrow,
            cuttable: &mut map.cuttable,
            color: &mut map.color,
        }
    }
}

#[derive(Debug, Clone, Copy, Default)]
#[repr(C)]
pub struct CPropertiesValues {
    pub position: Vec3Option,
    pub offset_position: Vec3Option,
    pub rotation: QuatOption,
    pub offset_rotation: QuatOption,
    pub scale: Vec3Option,
    pub local_rotation: QuatOption,
    pub local_position: Vec3Option,
    pub dissolve: FloatOption,
    pub dissolve_arrow: FloatOption,
    pub time: FloatOption,
    pub cuttable: FloatOption,
    pub color: Vec4Option,
    pub attentuation: FloatOption,
    pub fog_offset: FloatOption,
    pub height_fog_start_y: FloatOption,
    pub height_fog_height: FloatOption,
}

#[derive(Debug, Clone, Copy, Default)]
#[repr(C)]
pub struct CPathPropertiesValues {
    pub position: Vec3Option,
    pub offset_position: Vec3Option,
    pub rotation: QuatOption,
    pub offset_rotation: QuatOption,
    pub scale: Vec3Option,
    pub local_rotation: QuatOption,
    pub local_position: Vec3Option,
    pub definite_position: Vec3Option,
    pub dissolve: FloatOption,
    pub dissolve_arrow: FloatOption,
    pub cuttable: FloatOption,
    pub color: Vec4Option,
}

impl Default for CPropertiesMap {
    fn default() -> Self {
        CPropertiesMap {
            position: ptr::null_mut(),
            offset_position: ptr::null_mut(),
            rotation: ptr::null_mut(),
            offset_rotation: ptr::null_mut(),
            scale: ptr::null_mut(),
            local_rotation: ptr::null_mut(),
            local_position: ptr::null_mut(),
            dissolve: ptr::null_mut(),
            dissolve_arrow: ptr::null_mut(),
            time: ptr::null_mut(),
            cuttable: ptr::null_mut(),
            color: ptr::null_mut(),
            attentuation: ptr::null_mut(),
            fog_offset: ptr::null_mut(),
            height_fog_start_y: ptr::null_mut(),
            height_fog_height: ptr::null_mut(),
        }
    }
}

impl Default for CPathPropertiesMap {
    fn default() -> Self {
        CPathPropertiesMap {
            position: ptr::null_mut(),
            offset_position: ptr::null_mut(),
            rotation: ptr::null_mut(),
            offset_rotation: ptr::null_mut(),
            scale: ptr::null_mut(),
            local_rotation: ptr::null_mut(),
            local_position: ptr::null_mut(),
            definite_position: ptr::null_mut(),
            dissolve: ptr::null_mut(),
            dissolve_arrow: ptr::null_mut(),
            cuttable: ptr::null_mut(),
            color: ptr::null_mut(),
        }
    }
}

/// Create a new `Track` and return a raw pointer to it.
///
/// # Safety
/// - The returned pointer is owned by the caller and must be freed with `track_destroy`.
/// - The caller must not free the pointer by other means or use it after calling `track_destroy`.
/// - This function is FFI-safe but the returned pointer is not thread-safe; use from the same thread unless synchronized.
#[unsafe(no_mangle)]
#[deprecated(note = "Use track_create_named instead to set the track name at creation time")]
pub extern "C" fn track_create() -> *mut Track {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_create", std::ptr::null_mut(), || {
        let track = Track::default();
        Box::into_raw(Box::new(track))
    })
}

/// Create a new `Track` and return a raw pointer to it.
///
/// # Safety
/// - The returned pointer is owned by the caller and must be freed with `track_destroy`.
/// - The caller must not free the pointer by other means or use it after calling `track_destroy`.
/// - This function is FFI-safe but the returned pointer is not thread-safe; use from the same thread unless synchronized.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_create_named(name: *const c_char) -> *mut Track {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_create_named", std::ptr::null_mut(), || {
        let name = if name.is_null() {
            ""
        } else {
            unsafe { CStr::from_ptr(name) }.to_str().unwrap_or_default()
        };
        let mut track = Track::default();
        track.name = name.to_string();
        Box::into_raw(Box::new(track))
    })
}

/// Consumes the track and frees its memory.
/// Destroy a `Track` previously returned by `track_create`.
///
/// # Safety
/// - `track` must be a pointer previously returned by `track_create` and not already freed.
/// - Passing a null pointer is a no-op.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_destroy(track: *mut Track) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_destroy", (), || {
        if !track.is_null() {
            unsafe {
                drop(Box::from_raw(track));
            }
        }
    })
}
/// Reset a track to its default state.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - This function mutates the pointed-to `Track`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_reset(track: *mut Track) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_reset", (), || {
        if track.is_null() {
            return;
        }

        unsafe {
            let track_ref = &mut *track;
            track_ref.reset();
        }
    })
}

/// Set the name of a track from a C string.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `name` must be a valid null-terminated C string pointer.
/// - The function copies the string contents; the caller retains ownership of `name`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_set_name(track: *mut Track, name: *const c_char) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_set_name", (), || {
        if track.is_null() || name.is_null() {
            return;
        }

        unsafe {
            let c_str = CStr::from_ptr(name);
            if let Ok(str_name) = c_str.to_str() {
                (*track).name = str_name.to_string();
            }
        }
    })
}

/// Return the name of the track as a newly allocated C string.
///
/// # Safety
/// - The returned pointer is owned by the caller and MUST be freed using `CString::from_raw` on the caller side when no longer needed.
/// - The function may return null on error or if `track` is null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_name(track: *const Track) -> *const c_char {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_name", std::ptr::null(), || {
        if track.is_null() {
            return ptr::null();
        }

        unsafe {
            let track_ref = &*track;
            match CString::new(track_ref.name.clone()) {
                Ok(c_str) => c_str.into_raw(),
                Err(_) => ptr::null(),
            }
        }
    })
}

/// Register a `GameObject` with the track.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `game_object` is passed by value; ensure it is valid according to the `GameObject` ABI.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_register_game_object(track: *mut Track, game_object: GameObject) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_register_game_object", (), || {
        if track.is_null() {
            return;
        }

        unsafe {
            (*track).register_game_object(game_object);
        }
    })
}

/// Unregister a `GameObject` from the track.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `game_object` must be a `GameObject` compatible with the track's internal representation.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_unregister_game_object(track: *mut Track, game_object: GameObject) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_unregister_game_object", (), || {
        if track.is_null() {
            return;
        }

        unsafe {
            (*track).remove_game_object(&game_object);
        }
    })
}

/// Get a pointer to the track's `GameObject` array and write its length to `size`.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `size` must be a valid, non-null pointer to `usize` and will be written to.
/// - The returned pointer is valid while the `Track` is alive and not mutated; do not hold it across mutations that can reallocate.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_game_objects(
    track: *const Track,
    size: *mut usize,
) -> *const GameObject {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_game_objects", std::ptr::null(), || {
        if track.is_null() || size.is_null() {
            return ptr::null();
        }

        unsafe {
            let track_ref = &*track;

            *size = track_ref.get_game_objects().len();

            track_ref.get_game_objects().as_ptr()
        }
    })
}

/// Register a value property with the given id on the track.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `id` must be a valid null-terminated C string.
/// - `property` must be a valid pointer to a `ValueProperty`; the function clones the value.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_register_property(
    track: *mut Track,
    id: *const c_char,
    property: *mut ValueProperty,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_register_property", (), || {
        if track.is_null() || id.is_null() || property.is_null() {
            return;
        }

        unsafe {
            let c_str = CStr::from_ptr(id);
            if let Ok(str_id) = c_str.to_str() {
                let property_clone = (*property).clone();
                (*track).register_property(str_id.to_string(), property_clone);
            }
        }
    })
}

/// Get a mutable pointer to a registered `ValueProperty` by id.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `id` must be a valid null-terminated C string.
/// - The returned pointer is valid while the property remains registered and the `Track` is not mutated in a way that invalidates it.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_property(
    track: *mut Track,
    id: *const c_char,
) -> *mut ValueProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_property", std::ptr::null_mut(), || {
        if track.is_null() || id.is_null() {
            return ptr::null_mut();
        }

        unsafe {
            let c_str = CStr::from_ptr(id);
            let Ok(str_id) = c_str.to_str() else {
                return ptr::null_mut();
            };
            match (*track).properties.get_mut(str_id) {
                Some(property) => property,
                None => ptr::null_mut(),
            }
        }
    })
}
/// Get a mutable pointer to a predefined property by `PropertyNames`.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - The returned pointer is valid while the property remains registered; do not hold it across mutating operations.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_property_by_name(
    track: *mut Track,
    id: PropertyNames,
) -> *mut ValueProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_property_by_name", std::ptr::null_mut(), || {
        if track.is_null() {
            return ptr::null_mut();
        }

        let track = unsafe { &mut *track };

        match track.properties.get_property_by_name_mut(id) {
            Some(property) => property,
            None => ptr::null_mut(),
        }
    })
}
/// Get a mutable pointer to a predefined path property by `PropertyNames`.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_path_property_by_name(
    track: *mut Track,
    id: PropertyNames,
) -> *mut PathProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_get_path_property_by_name",
        std::ptr::null_mut(),
        || {
            if track.is_null() {
                return ptr::null_mut();
            }

            let track = unsafe { &mut *track };

            match track.path_properties.get_property_by_name_mut(id) {
                Some(property) => property,
                None => ptr::null_mut(),
            }
        },
    )
}

// register path property
/// Register a path property on the track.
///
/// # Safety
/// - `track` must be a valid pointer to a `Track`.
/// - `id` must be a valid C string.
/// - `property` must be a valid pointer to a `PathProperty`; the property value is moved from the pointer.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_register_path_property(
    track: *mut Track,
    id: *const c_char,
    property: *const PathProperty,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_register_path_property", (), || {
        if track.is_null() || id.is_null() || property.is_null() {
            return;
        }

        unsafe {
            let c_str = CStr::from_ptr(id);
            if let Ok(str_id) = c_str.to_str() {
                let property_clone = (*property).clone();

                (*track).register_path_property(str_id.to_string(), property_clone);
            }
        }
    })
}

/// Get a mutable pointer to a path property by id.
///
/// # Safety
/// - `track` must be a valid pointer to a `Track`.
/// - `id` must be a valid C string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_path_property(
    track: *mut Track,
    id: *const c_char,
) -> *mut PathProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_path_property", std::ptr::null_mut(), || {
        if track.is_null() || id.is_null() {
            return ptr::null_mut();
        }

        unsafe {
            let c_str = CStr::from_ptr(id);
            let Ok(str_id) = c_str.to_str() else {
                return ptr::null_mut();
            };
            match (*track).path_properties.get_mut(str_id) {
                Some(property) => property,
                None => ptr::null_mut(),
            }
        }
    })
}

/// Return a `CPropertiesMap` with pointers into the track's registered properties.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - The returned pointers are valid only while the `Track` is alive and not mutated in a way that moves or removes the properties.
/// - Do not retain these pointers across calls that might mutate the track.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_properties_map(track: *mut Track) -> CPropertiesMap {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_get_properties_map",
        unsafe { std::mem::zeroed() },
        || {
            if track.is_null() {
                return Default::default();
            }
            let track = unsafe { &mut *track };

            CPropertiesMap {
                position: &mut track.properties.position as *mut ValueProperty,
                offset_position: &mut track.properties.offset_position as *mut ValueProperty,
                rotation: &mut track.properties.rotation as *mut ValueProperty,
                offset_rotation: &mut track.properties.offset_rotation as *mut ValueProperty,
                scale: &mut track.properties.scale as *mut ValueProperty,
                local_rotation: &mut track.properties.local_rotation as *mut ValueProperty,
                local_position: &mut track.properties.local_position as *mut ValueProperty,
                dissolve: &mut track.properties.dissolve as *mut ValueProperty,
                dissolve_arrow: &mut track.properties.dissolve_arrow as *mut ValueProperty,
                time: &mut track.properties.time as *mut ValueProperty,
                cuttable: &mut track.properties.cuttable as *mut ValueProperty,
                color: &mut track.properties.color as *mut ValueProperty,
                attentuation: &mut track.properties.attenuation as *mut ValueProperty,
                fog_offset: &mut track.properties.fog_offset as *mut ValueProperty,
                height_fog_start_y: &mut track.properties.height_fog_start_y as *mut ValueProperty,
                height_fog_height: &mut track.properties.height_fog_height as *mut ValueProperty,
            }
        },
    )
}

/// Return a `CPathPropertiesMap` with pointers into the track's path properties.
///
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - Returned pointers are valid only while the track's path properties remain in-place.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_path_properties_map(track: *mut Track) -> CPathPropertiesMap {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_get_path_properties_map",
        unsafe { std::mem::zeroed() },
        || {
            if track.is_null() {
                return Default::default();
            }
            let track = unsafe { &mut *track };

            CPathPropertiesMap::from_map(&mut track.path_properties)
        },
    )
}

impl CPropertiesValues {
    pub(crate) fn from_map(properties: &PropertiesMap) -> Self {
        CPropertiesValues {
            position: properties.position.get_value().into(),
            offset_position: properties.offset_position.get_value().into(),
            rotation: properties.rotation.get_value().into(),
            offset_rotation: properties.offset_rotation.get_value().into(),
            scale: properties.scale.get_value().into(),
            local_rotation: properties.local_rotation.get_value().into(),
            local_position: properties.local_position.get_value().into(),
            dissolve: properties.dissolve.get_value().into(),
            dissolve_arrow: properties.dissolve_arrow.get_value().into(),
            time: properties.time.get_value().into(),
            cuttable: properties.cuttable.get_value().into(),
            color: properties.color.get_value().into(),
            attentuation: properties.attenuation.get_value().into(),
            fog_offset: properties.fog_offset.get_value().into(),
            height_fog_start_y: properties.height_fog_start_y.get_value().into(),
            height_fog_height: properties.height_fog_height.get_value().into(),
        }
    }
}

impl CPropertiesValues {
    /// Writes `value` into the field of the built-in property `name`. Other names are ignored.
    pub(crate) fn set(&mut self, name: PropertyNames, value: Option<crate::base_value::BaseValue>) {
        match name {
            PropertyNames::Position => self.position = value.into(),
            PropertyNames::OffsetPosition => self.offset_position = value.into(),
            PropertyNames::Rotation => self.rotation = value.into(),
            PropertyNames::OffsetRotation => self.offset_rotation = value.into(),
            PropertyNames::Scale => self.scale = value.into(),
            PropertyNames::LocalRotation => self.local_rotation = value.into(),
            PropertyNames::LocalPosition => self.local_position = value.into(),
            PropertyNames::Dissolve => self.dissolve = value.into(),
            PropertyNames::DissolveArrow => self.dissolve_arrow = value.into(),
            PropertyNames::Time => self.time = value.into(),
            PropertyNames::Cuttable => self.cuttable = value.into(),
            PropertyNames::Color => self.color = value.into(),
            PropertyNames::Attentuation => self.attentuation = value.into(),
            PropertyNames::FogOffset => self.fog_offset = value.into(),
            PropertyNames::HeightFogStartY => self.height_fog_start_y = value.into(),
            PropertyNames::HeightFogHeight => self.height_fog_height = value.into(),
            PropertyNames::DefinitePosition | PropertyNames::UnknownPropertyName => {}
        }
    }
}

impl CPathPropertiesValues {
    /// Writes `value` into the field of the built-in path property `name`. Other names are ignored.
    pub(crate) fn set(&mut self, name: PropertyNames, value: Option<crate::base_value::BaseValue>) {
        match name {
            PropertyNames::Position => self.position = value.into(),
            PropertyNames::OffsetPosition => self.offset_position = value.into(),
            PropertyNames::Rotation => self.rotation = value.into(),
            PropertyNames::OffsetRotation => self.offset_rotation = value.into(),
            PropertyNames::Scale => self.scale = value.into(),
            PropertyNames::LocalRotation => self.local_rotation = value.into(),
            PropertyNames::LocalPosition => self.local_position = value.into(),
            PropertyNames::DefinitePosition => self.definite_position = value.into(),
            PropertyNames::Dissolve => self.dissolve = value.into(),
            PropertyNames::DissolveArrow => self.dissolve_arrow = value.into(),
            PropertyNames::Cuttable => self.cuttable = value.into(),
            PropertyNames::Color => self.color = value.into(),
            _ => {}
        }
    }
}

impl CPathPropertiesValues {
    pub(crate) fn from_map(map: &PathPropertiesMap, time: f32, ctx: &BaseProviderContext) -> Self {
        CPathPropertiesValues {
            position: map.position.interpolate(time, ctx).into(),
            offset_position: map.offset_position.interpolate(time, ctx).into(),
            rotation: map.rotation.interpolate(time, ctx).into(),
            offset_rotation: map.offset_rotation.interpolate(time, ctx).into(),
            scale: map.scale.interpolate(time, ctx).into(),
            local_rotation: map.local_rotation.interpolate(time, ctx).into(),
            local_position: map.local_position.interpolate(time, ctx).into(),
            definite_position: map.definite_position.interpolate(time, ctx).into(),
            dissolve: map.dissolve.interpolate(time, ctx).into(),
            dissolve_arrow: map.dissolve_arrow.interpolate(time, ctx).into(),
            cuttable: map.cuttable.interpolate(time, ctx).into(),
            color: map.color.interpolate(time, ctx).into(),
        }
    }
}

/// Return a `CPropertiesValues` with the current values of the track's properties.
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - The returned struct contains copies of the current property values.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_properties_values(track: *mut Track) -> CPropertiesValues {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_get_properties_values",
        CPropertiesValues::default(),
        || match unsafe { track.as_ref() } {
            Some(track) => CPropertiesValues::from_map(&track.properties),
            None => CPropertiesValues::default(),
        },
    )
}

/// Copy the current property values of `len` tracks in one call: `out[i]` receives the
/// values of `tracks[i]`, and a null entry yields empty values.
///
/// Does nothing if `tracks` or `out` is null.
///
/// # Safety
/// - `tracks` must point to `len` entries, each null or a valid pointer to a `Track`.
/// - `out` must point to `len` writable `CPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn tracks_get_properties_values_batch(
    tracks: *const *const Track,
    len: usize,
    out: *mut CPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("tracks_get_properties_values_batch", (), || {
        if tracks.is_null() || out.is_null() {
            return;
        }
        let tracks = unsafe { std::slice::from_raw_parts(tracks, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for (slot, &track) in out.iter_mut().zip(tracks) {
            *slot = match unsafe { track.as_ref() } {
                Some(track) => CPropertiesValues::from_map(&track.properties),
                None => CPropertiesValues::default(),
            };
        }
    })
}

/// Return a `CPathPropertiesValues` with the interpolated values of the track's path properties at the given time.
/// # Safety
/// - `track` must be a valid, non-null pointer to a `Track`.
/// - `ctx` must be a valid, non-null pointer to a `BaseProviderContext`.
///
/// - The returned struct contains copies of the interpolated property values.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_path_properties_values(
    track: *mut Track,
    time: f32,
    ctx: *const BaseProviderContext,
) -> CPathPropertiesValues {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_get_path_properties_values",
        CPathPropertiesValues::default(),
        || match unsafe { (track.as_ref(), ctx.as_ref()) } {
            (Some(track), Some(ctx)) => {
                CPathPropertiesValues::from_map(&track.path_properties, time, ctx)
            }
            _ => CPathPropertiesValues::default(),
        },
    )
}

/// Interpolate a track's path properties at `len` times in one call, for example
/// once per object on the track: `out[i]` receives the values at `times[i]`.
///
/// Does nothing if any pointer is null.
///
/// # Safety
/// - `track` must be a valid pointer to a `Track`, and `ctx` to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `CPathPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_get_path_properties_values_batch(
    track: *const Track,
    times: *const f32,
    len: usize,
    ctx: *const BaseProviderContext,
    out: *mut CPathPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_get_path_properties_values_batch", (), || {
        let (Some(track), Some(ctx)) = (unsafe { track.as_ref() }, unsafe { ctx.as_ref() }) else {
            return;
        };
        if times.is_null() || out.is_null() {
            return;
        }
        let times = unsafe { std::slice::from_raw_parts(times, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for (slot, &time) in out.iter_mut().zip(times) {
            *slot = CPathPropertiesValues::from_map(&track.path_properties, time, ctx);
        }
    })
}

/// Interpolate standalone path-property maps (objects' own `animation`) in one call:
/// `out[i]` receives the values of `maps[i]` at `times[i]`, and a null map yields empty values.
///
/// Does nothing if any array pointer or `ctx` is null.
///
/// # Safety
/// - `maps` must point to `len` entries, each null or a valid pointer to a `PathPropertiesMap`.
/// - `ctx` must be a valid pointer to a `BaseProviderContext`.
/// - `times` must point to `len` readable floats, and `out` to `len` writable `CPathPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_maps_get_values_batch(
    maps: *const *const PathPropertiesMap,
    times: *const f32,
    len: usize,
    ctx: *const BaseProviderContext,
    out: *mut CPathPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("path_properties_maps_get_values_batch", (), || {
        let Some(ctx) = (unsafe { ctx.as_ref() }) else {
            return;
        };
        if maps.is_null() || times.is_null() || out.is_null() {
            return;
        }
        let maps = unsafe { std::slice::from_raw_parts(maps, len) };
        let times = unsafe { std::slice::from_raw_parts(times, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for ((slot, &map), &time) in out.iter_mut().zip(maps).zip(times) {
            *slot = match unsafe { map.as_ref() } {
                Some(map) => CPathPropertiesValues::from_map(map, time, ctx),
                None => CPathPropertiesValues::default(),
            };
        }
    })
}

// FFI functions for per-track game object modification callbacks
/// Register a C callback to be invoked when a game object is added/removed.
///
/// # Safety
/// - `track` must be a valid pointer to a `Track`.
/// - `callback` and `user_data` must remain valid for as long as the callback may be invoked.
/// - The returned pointer is an opaque handle to the stored Rust closure; it must be removed with `track_remove_game_object_callback`.
/// - The callback is invoked on the Rust side; ensure `callback` is safe to call from Rust execution context.
///
/// - the callback signature is `extern "C" fn(GameObject, bool, *mut c_void)` where the bool indicates if the object was added (true) or removed (false).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_register_game_object_callback(
    track: *mut Track,
    callback: CGameObjectCallback,
    user_data: *mut std::ffi::c_void,
) -> *const fn(GameObject, bool) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "track_register_game_object_callback",
        std::ptr::null(),
        || {
            if track.is_null() {
                return ptr::null();
            }

            unsafe {
                let track_ref = &mut *track;
                // Create a closure that captures the C callback and user data
                let rust_callback = move |game_object: GameObject, was_added: bool| {
                    callback(game_object, was_added, user_data);
                };

                let rc = Rc::new(rust_callback);

                track_ref.register_game_object_callback(rc.clone());
                Rc::into_raw(rc) as *const fn(GameObject, bool)
            }
        },
    )
}

/// Remove a previously registered game object callback.
///
/// # Safety
/// - `track` must be a valid pointer to a `Track`.
/// - `callback` must be a pointer previously returned by `track_register_game_object_callback`.
/// - After calling this function the `callback` pointer must not be used again.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn track_remove_game_object_callback(
    track: *mut Track,
    callback: *const fn(GameObject, bool),
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("track_remove_game_object_callback", (), || {
        if track.is_null() {
            return;
        }

        unsafe {
            let track_ref = &mut *track;
            // Create a closure that matches the one we want to remove
            let rc: Rc<fn(GameObject, bool)> = Rc::from_raw(callback);

            track_ref.remove_game_object_callback(rc);
        }
    })
}

/// Parse a map of path properties (e.g. an object's `animation` field,
/// `{"offsetPosition": [[...]], "dissolve": "NamedDef", ...}`) from a NUL-terminated UTF-8
/// JSON document. `null` values and empty arrays are skipped.
///
/// Built-in properties get their value type from the defaults. Any other (custom) property
/// must be listed in `custom_names` / `custom_types` (parallel arrays of `custom_len` entries);
/// an unlisted custom property is an error.
///
/// `named_point_defs_json` is the beatmap's `pointDefinitions` object
/// (`{ "name": [[...], ...] }`); it resolves properties written as a name. May be null.
///
/// Returns an owned map to free with `path_properties_map_free`, or null on error with the
/// last error set (see `tracks_rs_take_last_error`).
///
/// # Safety
/// - `json` must be a valid NUL-terminated C string.
/// - `custom_names` must point to `custom_len` valid NUL-terminated C strings and
///   `custom_types` to `custom_len` values; both may be null when `custom_len == 0`.
/// - `named_point_defs_json` must be null or a valid NUL-terminated C string.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[cfg(feature = "json")]
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_map_from_json(
    json: *const c_char,
    custom_names: *const *const c_char,
    custom_types: *const crate::base_value::WrapBaseValueType,
    custom_len: usize,
    context: *mut BaseProviderContext,
    named_point_defs_json: *const c_char,
) -> *mut PathPropertiesMap {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("path_properties_map_from_json", ptr::null_mut(), || {
        let parsed = (|| {
            if json.is_null() || context.is_null() {
                return Err("json and context must not be null".to_owned());
            }
            if custom_len > 0 && (custom_names.is_null() || custom_types.is_null()) {
                return Err("custom_names and custom_types must not be null".to_owned());
            }

            let mut type_of = ahash::HashMap::default();
            if custom_len > 0 {
                let names = unsafe { std::slice::from_raw_parts(custom_names, custom_len) };
                let types = unsafe { std::slice::from_raw_parts(custom_types, custom_len) };
                for (&name, &ty) in names.iter().zip(types) {
                    if name.is_null() {
                        return Err("custom property name must not be null".to_owned());
                    }
                    let name = unsafe { CStr::from_ptr(name) }
                        .to_str()
                        .map_err(|error| format!("custom property name is not UTF-8: {error}"))?;
                    type_of.insert(name.to_owned(), ty);
                }
            }

            let json = unsafe { crate::ffi::json::str_arg(json, "json") }?;
            let named = unsafe { crate::ffi::json::named_point_defs(named_point_defs_json) }?;
            PathPropertiesMap::from_json_str(json, &type_of, unsafe { &mut *context }, &named)
                .map_err(|error| error.to_string())
        })();

        match parsed {
            Ok(map) => Box::into_raw(Box::new(map)),
            Err(message) => {
                crate::ffi::guard::set_last_error(format!(
                    "path_properties_map_from_json: {message}"
                ));
                ptr::null_mut()
            }
        }
    })
}

/// Free a map returned by `path_properties_map_from_json`. Null is a no-op.
///
/// # Safety
/// - `map` must be null or a pointer returned by `path_properties_map_from_json` and not already freed.
/// - Property pointers obtained from it must not be used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_map_free(map: *mut PathPropertiesMap) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("path_properties_map_free", (), || {
        if !map.is_null() {
            drop(unsafe { Box::from_raw(map) });
        }
    })
}

/// Return a `CPathPropertiesMap` with pointers into `map`'s built-in path properties.
///
/// # Safety
/// - `map` must be a valid pointer to a `PathPropertiesMap`.
/// - Returned pointers are valid only until `map` is freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_map_get_builtins(
    map: *mut PathPropertiesMap,
) -> CPathPropertiesMap {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "path_properties_map_get_builtins",
        Default::default(),
        || {
            if map.is_null() {
                return Default::default();
            }
            CPathPropertiesMap::from_map(unsafe { &mut *map })
        },
    )
}

/// Get a mutable pointer to a built-in path property of `map` by `PropertyNames`.
/// Returns null if `id` is not a path property.
///
/// # Safety
/// - `map` must be a valid pointer to a `PathPropertiesMap`.
/// - The returned pointer is valid only until `map` is freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_map_get_by_name(
    map: *mut PathPropertiesMap,
    id: PropertyNames,
) -> *mut PathProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("path_properties_map_get_by_name", ptr::null_mut(), || {
        if map.is_null() {
            return ptr::null_mut();
        }
        match unsafe { (*map).get_property_by_name_mut(id) } {
            Some(property) => property,
            None => ptr::null_mut(),
        }
    })
}

/// Get a mutable pointer to a path property of `map` by id (built-in or custom).
/// Returns null if `map` has no such property.
///
/// # Safety
/// - `map` must be a valid pointer to a `PathPropertiesMap`.
/// - `id` must be a valid NUL-terminated C string.
/// - The returned pointer is valid only until `map` is freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn path_properties_map_get(
    map: *mut PathPropertiesMap,
    id: *const c_char,
) -> *mut PathProperty {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("path_properties_map_get", ptr::null_mut(), || {
        if map.is_null() || id.is_null() {
            return ptr::null_mut();
        }
        let Ok(id) = unsafe { CStr::from_ptr(id) }.to_str() else {
            return ptr::null_mut();
        };
        match unsafe { (*map).get_mut(id) } {
            Some(property) => property,
            None => ptr::null_mut(),
        }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::ffi::{CString, c_void};
    use std::os::raw::c_char;

    extern "C" fn test_c_callback(_go: GameObject, added: bool, user_data: *mut c_void) {
        if user_data.is_null() {
            return;
        }

        unsafe {
            let val = user_data as *mut i32;
            if added {
                *val = 1;
            } else {
                *val = 2;
            }
        }
    }

    #[test]
    fn test_track_set_get_name_and_destroy() {
        unsafe {
            let track = track_create_named(c"initial".as_ptr());
            assert!(!track.is_null());

            let name = CString::new("ffi_track").unwrap();
            track_set_name(track, name.as_ptr());

            let ret = track_get_name(track as *const Track);
            assert!(!ret.is_null());

            // take ownership and convert to Rust string to free raw C string
            let got = CString::from_raw(ret as *mut c_char);
            assert_eq!(got.to_str().unwrap(), "ffi_track");

            track_destroy(track);
        }
    }

    #[test]
    fn test_track_register_unregister_game_object_and_callbacks() {
        unsafe {
            let track = track_create_named(c"initial".as_ptr());
            assert!(!track.is_null());

            // user data for callback
            let mut user_box = Box::new(0i32);

            // register C callback
            let handle = track_register_game_object_callback(
                track,
                test_c_callback,
                user_box.as_mut() as *mut i32 as *mut c_void,
            );
            assert!(!handle.is_null());

            // create a game object pointer
            let p = Box::into_raw(Box::new(123i32)) as *const c_void;
            let go = GameObject::from(p);

            // register the game object via FFI
            track_register_game_object(track, go);

            // inspect game objects array
            let mut size: usize = 0;
            let arr = track_get_game_objects(track as *const Track, &mut size as *mut usize);
            assert_eq!(size, 1);
            assert!(!arr.is_null());
            let first = *arr;
            assert_eq!(first, go);

            {
                // callback should have set user data to 1 (added)
                let added_val = *user_box;
                assert_eq!(added_val, 1);

                // unregister the game object
                track_unregister_game_object(track, go);

                // callback should have been invoked with added=false => 2
                let removed_val = *user_box;
                assert_eq!(removed_val, 2);
            }

            // remove callback handle
            track_remove_game_object_callback(track, handle);

            {
                *user_box = 3;
                // register the game object via FFI
                track_register_game_object(track, go);

                // callback should have set user data to 1 (added)
                let added_val = *user_box;
                assert_ne!(added_val, 1);

                // unregister the game object
                track_unregister_game_object(track, go);

                // callback should have been invoked with added=false => 2
                let removed_val = *user_box;
                assert_ne!(removed_val, 2);
            }

            // cleanup allocated boxes
            drop(Box::from_raw(p as *mut i32));

            track_destroy(track);
        }
    }
}
