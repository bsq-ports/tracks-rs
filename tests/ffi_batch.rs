//! Batch FFI calls return the same values as their one-at-a-time versions.

#![cfg(all(feature = "ffi", feature = "json"))]

use std::ffi::c_char;

use tracks_rs::{
    animation::track::PathPropertiesMap,
    base_value::BaseValue,
    ffi::{
        base_provider_context::{
            base_provider_context_get_value, base_provider_context_set_values,
        },
        guard::{set_last_error, tracks_rs_clear_last_error, tracks_rs_error_generation},
        track::{
            CPathPropertiesValues, CPropertiesValues, path_properties_map_free,
            path_properties_map_from_json, path_properties_maps_get_values_batch,
            track_create_named, track_destroy, track_get_path_properties_values,
            track_get_path_properties_values_batch, track_get_properties_values,
            tracks_get_properties_values_batch,
        },
        types::{WrapBaseValue, WrapVec3},
    },
    prelude::BaseProviderContext,
};

fn path_map(json: &std::ffi::CStr, context: &mut BaseProviderContext) -> *mut PathPropertiesMap {
    let map = unsafe {
        path_properties_map_from_json(
            json.as_ptr(),
            std::ptr::null(),
            std::ptr::null(),
            0,
            context,
            std::ptr::null(),
        )
    };
    assert!(!map.is_null());
    map
}

// WrapVec3's fields are crate-private; compare through Debug.
fn vec3(value: WrapVec3) -> String {
    format!("{value:?}")
}

fn same_path_values(a: &CPathPropertiesValues, b: &CPathPropertiesValues) {
    assert_eq!(format!("{a:?}"), format!("{b:?}"));
}

#[test]
fn track_values_batch_matches_single_calls() {
    unsafe {
        let a = track_create_named(c"t".as_ptr());
        let b = track_create_named(c"t".as_ptr());
        (*a).properties
            .dissolve
            .set_value(Some(BaseValue::from(0.25)));
        (*b).properties
            .offset_position
            .set_value(Some(BaseValue::from(glam::Vec3::new(1.0, 2.0, 3.0))));

        let tracks = [a.cast_const(), std::ptr::null(), b.cast_const()];
        let mut out = [CPropertiesValues::default(); 3];
        tracks_get_properties_values_batch(tracks.as_ptr(), tracks.len(), out.as_mut_ptr());

        assert_eq!(
            format!("{:?}", out[0]),
            format!("{:?}", track_get_properties_values(a))
        );
        assert_eq!(
            format!("{:?}", out[1]),
            format!("{:?}", CPropertiesValues::default())
        );
        assert_eq!(
            format!("{:?}", out[2]),
            format!("{:?}", track_get_properties_values(b))
        );
        assert!(out[0].dissolve.has_value);
        assert!(out[2].offset_position.has_value);

        track_destroy(a);
        track_destroy(b);
    }
}

#[test]
fn path_values_batches_match_single_calls() {
    let mut context = BaseProviderContext::new();
    let up = path_map(
        cr#"{"offsetPosition": [[0, 0, 0, 0], [0, 10, 0, 1]]}"#,
        &mut context,
    );
    let fade = path_map(cr#"{"dissolve": [[1, 0], [0, 1]]}"#, &mut context);
    let times = [0.0, 0.25, 1.0];

    unsafe {
        let track = track_create_named(c"t".as_ptr());
        (*track).path_properties = PathPropertiesMap::from_json_str(
            r#"{"offsetPosition": [[0, 0, 0, 0], [0, 10, 0, 1]]}"#,
            &Default::default(),
            &mut context,
            &Default::default(),
        )
        .unwrap();
        let mut out = [CPathPropertiesValues::default(); 3];
        track_get_path_properties_values_batch(
            track,
            times.as_ptr(),
            times.len(),
            &context,
            out.as_mut_ptr(),
        );
        for (value, &time) in out.iter().zip(&times) {
            same_path_values(
                value,
                &track_get_path_properties_values(track, time, &context),
            );
        }
        assert_eq!(
            vec3(out[1].offset_position.value),
            vec3(glam::Vec3::new(0.0, 2.5, 0.0).into())
        );
        track_destroy(track);

        let maps = [up.cast_const(), std::ptr::null(), fade.cast_const()];
        let mut out = [CPathPropertiesValues::default(); 3];
        path_properties_maps_get_values_batch(
            maps.as_ptr(),
            times.as_ptr(),
            3,
            &context,
            out.as_mut_ptr(),
        );
        assert_eq!(
            vec3(out[0].offset_position.value),
            vec3(glam::Vec3::ZERO.into())
        );
        assert!(!out[1].offset_position.has_value && !out[1].dissolve.has_value);
        assert_eq!(out[2].dissolve.value, 0.0); // fade at t = 1

        path_properties_map_free(up);
        path_properties_map_free(fade);
    }
}

#[test]
fn definite_position_is_a_vec3() {
    let mut context = BaseProviderContext::new();
    let map = path_map(
        cr#"{"definitePosition": [[0, 0, 0, 0], [0, 4, 0, 1]]}"#,
        &mut context,
    );
    let mut out = [CPathPropertiesValues::default()];
    unsafe {
        path_properties_maps_get_values_batch(
            [map.cast_const()].as_ptr(),
            [0.5].as_ptr(),
            1,
            &context,
            out.as_mut_ptr(),
        );
        path_properties_map_free(map);
    }
    assert!(out[0].definite_position.has_value);
    assert_eq!(
        vec3(out[0].definite_position.value),
        vec3(glam::Vec3::new(0.0, 2.0, 0.0).into())
    );
}

#[test]
fn set_values_batch_sets_every_entry() {
    let mut context = BaseProviderContext::new();
    let names: [*const c_char; 4] = [
        c"baseSongTime".as_ptr(),
        std::ptr::null(),
        c"baseCombo".as_ptr(),
        c"baseEnergy".as_ptr(),
    ];
    unsafe {
        // An unknown name reads back as an `Unknown` value, which the batch treats as unset.
        let unset = base_provider_context_get_value(&context, c"notABaseValue".as_ptr());
        tracks_rs_clear_last_error(); // reading an unknown name reports an error
        let energy_before = base_provider_context_get_value(&context, c"baseEnergy".as_ptr());
        let values = [
            WrapBaseValue::from(BaseValue::from(12.5)),
            WrapBaseValue::from(BaseValue::from(1.0)),
            WrapBaseValue::from(BaseValue::from(7.0)),
            unset,
        ];
        base_provider_context_set_values(&mut context, names.as_ptr(), values.as_ptr(), 4);

        let read = |name: &std::ffi::CStr| {
            BaseValue::from(base_provider_context_get_value(&context, name.as_ptr())).as_float()
        };
        assert_eq!(read(c"baseSongTime"), Some(12.5));
        assert_eq!(read(c"baseCombo"), Some(7.0));
        assert_eq!(
            read(c"baseEnergy"),
            BaseValue::from(energy_before).as_float()
        );
        assert!(tracks_rs::ffi::guard::tracks_rs_last_error_message().is_null());
    }
}

#[test]
fn error_generation_changes_when_an_error_is_recorded() {
    let counter = tracks_rs_error_generation();
    let read = || unsafe { std::ptr::read_volatile(counter) };
    let before = read();
    set_last_error("boom".to_owned());
    assert_ne!(read(), before);
    assert_eq!(tracks_rs_error_generation(), counter); // stable address
    tracks_rs_clear_last_error();
}
