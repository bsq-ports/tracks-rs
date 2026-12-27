//! FFI constructors that parse JSON text.

#![cfg(all(feature = "ffi", feature = "json"))]

use std::ffi::{CStr, c_char};

use tracks_rs::{
    animation::{events::EventType, track::PropertyNames},
    base_value::WrapBaseValueType,
    ffi::{
        event_data::{event_data_dispose, event_data_from_json, event_data_list_free},
        guard::{tracks_rs_free_string, tracks_rs_take_last_error},
        track::{
            path_properties_map_free, path_properties_map_from_json, path_properties_map_get,
            path_properties_map_get_builtins, path_properties_map_get_by_name, track_create_named,
        },
        tracks_holder::{tracks_holder_add_track, tracks_holder_create, tracks_holder_destroy},
    },
    prelude::BaseProviderContext,
};

fn take_error() -> Option<String> {
    let ptr = tracks_rs_take_last_error();
    if ptr.is_null() {
        return None;
    }
    let message = unsafe { CStr::from_ptr(ptr) }
        .to_string_lossy()
        .into_owned();
    unsafe { tracks_rs_free_string(ptr) };
    Some(message)
}

#[test]
fn parses_event_from_json_text() {
    let mut context = BaseProviderContext::new();
    unsafe {
        let holder = tracks_holder_create();
        tracks_holder_add_track(holder, track_create_named(c"a".as_ptr()));
        tracks_holder_add_track(holder, track_create_named(c"b".as_ptr()));

        let event = cr#"{"b": 2, "t": "AnimateTrack", "d": {
            "track": ["a", "b"], "duration": 1, "easing": "easeInQuad",
            "offsetPosition": "Zig", "dissolve": [[0, 0], [1, 1]]
        }}"#;
        let named = cr#"{"Zig": [[0, 0, 0, 0], [1, 0, 0, 1]]}"#;

        let list =
            event_data_from_json(event.as_ptr(), 120.0, holder, &mut context, named.as_ptr());
        assert_eq!(take_error(), None);
        assert_eq!(list.len, 4); // 2 tracks x 2 properties

        let events = std::slice::from_raw_parts(list.events, list.len);
        for &event in events {
            let data = &*event;
            assert!(matches!(data.property, EventType::AnimateTrack(_)));
            assert!(data.point_data.is_some());
            assert_eq!(data.start_song_time, 1.0.into()); // beat 2 at 120 bpm
            event_data_dispose(event);
        }
        event_data_list_free(list);

        tracks_holder_destroy(holder);
    }
}

#[test]
fn reports_event_json_errors() {
    let mut context = BaseProviderContext::new();
    unsafe {
        let holder = tracks_holder_create();
        tracks_holder_add_track(holder, track_create_named(c"a".as_ptr()));

        let cases: [(&CStr, *const c_char, &str); 5] = [
            (
                cr#"{"b": 0, "t": "AnimateTrack", "d": {"track": "a", "dissolve": [1], "offsetPosition": "bad"}}"#,
                cr#"{"bad": [[0, 0, 0, 0], null]}"#.as_ptr(),
                "null keyframe",
            ),
            (
                cr#"{"b": 0, "t": "AssignPathAnimation", "d": {"track": "a", "dissolve": [[0, 0], null]}}"#,
                std::ptr::null(),
                "null keyframe",
            ),
            (c"{not json", std::ptr::null(), "line 1 column"),
            (
                cr#"{"b": 0, "t": "AnimateTrack", "d": {"track": "missing", "dissolve": [[0, 0]]}}"#,
                std::ptr::null(),
                "does not exist",
            ),
            (
                cr#"{"b": 0, "t": "AnimateTrack", "d": {"track": "a", "dissolve": [[0, 0]]}}"#,
                c"[]".as_ptr(),
                "expected a map",
            ),
        ];
        for (event, named, expected) in cases {
            let list = event_data_from_json(event.as_ptr(), 120.0, holder, &mut context, named);
            assert!(list.events.is_null());
            assert_eq!(list.len, 0);
            let error = take_error().expect("an error is reported");
            assert!(
                error.contains(expected),
                "{error:?} should contain {expected:?}"
            );
            event_data_list_free(list); // freeing the empty list is a no-op
        }

        tracks_holder_destroy(holder);
    }
}

#[test]
fn parses_path_properties_map_from_json_text() {
    let mut context = BaseProviderContext::new();
    let json = cr#"{"offsetPosition": "Up", "myCustom": [[0, 0], [5, 1]], "dissolve": null}"#;
    let named = cr#"{"Up": [[0, 0, 0, 0], [0, 10, 0, 1]]}"#;
    let custom_names = [c"myCustom".as_ptr()];
    let custom_types = [WrapBaseValueType::Float];

    unsafe {
        let map = path_properties_map_from_json(
            json.as_ptr(),
            custom_names.as_ptr(),
            custom_types.as_ptr(),
            custom_names.len(),
            &mut context,
            named.as_ptr(),
        );
        assert_eq!(take_error(), None);
        assert!(!map.is_null());

        let builtins = path_properties_map_get_builtins(map);
        let offset = (*builtins.offset_position)
            .interpolate(0.5, &context)
            .unwrap();
        assert_eq!(offset.as_vec3().unwrap(), glam::Vec3::new(0.0, 5.0, 0.0));
        assert!((*builtins.dissolve).interpolate(0.5, &context).is_none());

        let custom = path_properties_map_get(map, c"myCustom".as_ptr());
        assert!(!custom.is_null());
        assert_eq!(
            (*custom).interpolate(0.5, &context).unwrap().as_float(),
            Some(2.5)
        );
        assert!(path_properties_map_get(map, c"nope".as_ptr()).is_null());
        assert_eq!(
            path_properties_map_get_by_name(map, PropertyNames::OffsetPosition),
            builtins.offset_position
        );

        path_properties_map_free(map);
    }
}

#[test]
fn rejects_unregistered_custom_path_property() {
    let mut context = BaseProviderContext::new();
    unsafe {
        let map = path_properties_map_from_json(
            cr#"{"myCustom": [[0, 0], [5, 1]]}"#.as_ptr(),
            std::ptr::null(),
            std::ptr::null(),
            0,
            &mut context,
            std::ptr::null(),
        );
        assert!(map.is_null());
        let error = take_error().expect("an error is reported");
        assert!(error.contains("myCustom"), "{error:?}");
    }
}

#[test]
fn point_definitions_from_json_text() {
    use tracks_rs::ffi::point_def::{
        base::{base_point_definition_free, tracks_make_base_point_definition_from_json},
        float::{tracks_free_float_point_definition, tracks_make_float_point_definition_from_json},
    };
    use tracks_rs::prelude::PointDefinitionLike;

    let mut context = BaseProviderContext::new();
    unsafe {
        let float = tracks_make_float_point_definition_from_json(
            c"[[0, 0], [10, 1]]".as_ptr(),
            &mut context,
        );
        assert!(!float.is_null());
        assert_eq!((*float).interpolate(0.5, &context).0, 5.0);
        tracks_free_float_point_definition(float.cast_mut());

        let base = tracks_make_base_point_definition_from_json(
            c"[[0, 0, 0, 0], [0, 2, 0, 1]]".as_ptr(),
            WrapBaseValueType::Vec3,
            &mut context,
        );
        assert!(!base.is_null());
        base_point_definition_free(base);

        for bad in [c"[null, [1, 1]]", c"[[0, 0], null, [1, 1]]", c"[[0, 0], null]"] {
            let def = tracks_make_base_point_definition_from_json(
                bad.as_ptr(),
                WrapBaseValueType::Float,
                &mut context,
            );
            assert!(def.is_null(), "{bad:?} should be rejected");
            assert!(take_error().unwrap().contains("null keyframe"));
        }

        for bad in [c"{oops", c"[]", c"{}", c"[[0, 0], null, [1, 1]]"] {
            let def = tracks_make_float_point_definition_from_json(bad.as_ptr(), &mut context);
            assert!(def.is_null(), "{bad:?} should be rejected");
            assert!(take_error().is_some());
        }
        assert!(
            tracks_make_float_point_definition_from_json(std::ptr::null(), &mut context).is_null()
        );
        assert!(take_error().unwrap().contains("must not be null"));

        let base = tracks_make_base_point_definition_from_json(
            c"[[0, 0]]".as_ptr(),
            WrapBaseValueType::Unknown,
            &mut context,
        );
        assert!(base.is_null());
        assert!(take_error().unwrap().contains("unknown"));
    }
}
