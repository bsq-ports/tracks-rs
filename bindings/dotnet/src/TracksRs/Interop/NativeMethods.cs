using System;
using System.Runtime.InteropServices;

namespace TracksRs.Interop
{
    /// <summary>
    /// Raw P/Invoke surface. Every export is declared with the C ABI
    /// (cdecl), and every string is marshalled as UTF-8 to match Rust's
    /// <c>CStr::to_str</c>. These members are internal; use the safe wrappers.
    /// </summary>
    internal static class NativeMethods
    {
#if TRACKS_RS_STATIC
        internal const string LibraryName = "__Internal";
#else
        internal const string LibraryName = "tracks_rs";
#endif

        private const CallingConvention Cdecl = CallingConvention.Cdecl;
#if !NETSTANDARD2_0
        private const UnmanagedType Utf8 = UnmanagedType.LPUTF8Str;
#endif

        // ---- panic firewall / diagnostics ---------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_rs_take_last_error();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_rs_last_error_message();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_rs_clear_last_error();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_rs_free_string(IntPtr value);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_rs_version();

        // ---- base provider context ----------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr base_provider_context_create();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void base_provider_context_destroy(IntPtr ctx);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void base_provider_context_set_value(
            IntPtr ctx, [MarshalAs(Utf8)] string baseName, NativeWrapBaseValue value);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValue base_provider_context_get_value(
            IntPtr ctx, [MarshalAs(Utf8)] string baseName);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrappedValues base_provider_context_get_values_array(
            IntPtr ctx, [MarshalAs(Utf8)] string baseName);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValueType base_provider_context_get_type(
            IntPtr ctx, [MarshalAs(Utf8)] string baseName);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void base_provider_context_update(IntPtr ctx, float delta);

        // ---- coroutine manager --------------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr create_coroutine_manager();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void destroy_coroutine_manager(IntPtr manager);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void start_event_coroutine(
            IntPtr manager, float bpm, float songTime, IntPtr context,
            IntPtr tracksHolder, IntPtr eventData);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void poll_events(
            IntPtr manager, float songTime, IntPtr context, IntPtr tracksHolder);

        // ---- easings -------------------------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern float interpolate_easing(NativeEasing easing, float t);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeEasing get_easing_function_by_index(int index);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern int get_easing_function_count();

        // ---- event data ----------------------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr event_data_to_rust(in NativeCEventData cEventData);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void event_data_dispose(IntPtr eventData);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCEventDataList event_data_from_json(
            [MarshalAs(Utf8)] string eventJson, float bpm, IntPtr holder, IntPtr context,
            [MarshalAs(Utf8)] string? namedPointDefsJson);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void event_data_list_free(NativeCEventDataList list);

        // ---- base point definition -----------------------------------------

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_make_base_point_definition_from_json(
            [MarshalAs(Utf8)] string json, NativeWrapBaseValueType type, IntPtr context);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void base_point_definition_free(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValue tracks_interpolate_base_point_definition(
            IntPtr pointDefinition, float time, out byte isLast, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_base_point_definition_count(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte tracks_base_point_definition_has_base_provider(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValueType tracks_base_point_definition_get_type(IntPtr pointDefinition);

        // ---- typed point definitions ---------------------------------------

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_make_float_point_definition_from_json(
            [MarshalAs(Utf8)] string json, IntPtr context);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_free_float_point_definition(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeFloatInterpolationResult tracks_interpolate_float(
            IntPtr pointDefinition, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_float_count(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte tracks_float_has_base_provider(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern unsafe void tracks_interpolate_float_batch(
            IntPtr pointDefinition, float* times, float* output, UIntPtr length, IntPtr context);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_make_vector3_point_definition_from_json(
            [MarshalAs(Utf8)] string json, IntPtr context);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_free_vector3_point_definition(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeVector3InterpolationResult tracks_interpolate_vector3(
            IntPtr pointDefinition, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_vector3_count(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte tracks_vector3_has_base_provider(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern unsafe void tracks_interpolate_vector3_batch(
            IntPtr pointDefinition, float* times, NativeWrapVec3* output, UIntPtr length, IntPtr context);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_make_vector4_point_definition_from_json(
            [MarshalAs(Utf8)] string json, IntPtr context);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_free_vector4_point_definition(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeVector4InterpolationResult tracks_interpolate_vector4(
            IntPtr pointDefinition, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_vector4_count(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte tracks_vector4_has_base_provider(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern unsafe void tracks_interpolate_vector4_batch(
            IntPtr pointDefinition, float* times, NativeWrapVec4* output, UIntPtr length, IntPtr context);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_make_quat_point_definition_from_json(
            [MarshalAs(Utf8)] string json, IntPtr context);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_free_quat_point_definition(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeQuaternionInterpolationResult tracks_interpolate_quat(
            IntPtr pointDefinition, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_quat_count(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte tracks_quat_has_base_provider(IntPtr pointDefinition);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern unsafe void tracks_interpolate_quat_batch(
            IntPtr pointDefinition, float* times, NativeWrapQuat* output, UIntPtr length, IntPtr context);

        // ---- path / value properties ---------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr path_property_create();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr path_property_create_typed(NativeWrapBaseValueType type);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void path_property_finish(IntPtr pathProperty);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern uint string_to_property_name([MarshalAs(Utf8)] string name);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void path_property_init(IntPtr pathProperty, IntPtr newPointData);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void path_property_free(IntPtr pathProperty);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern float path_property_get_time(IntPtr pathProperty);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void path_property_set_time(IntPtr pathProperty, float time);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCValueNullable path_property_interpolate(
            IntPtr pathProperty, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern unsafe byte path_property_interpolate_batch(
            IntPtr pathProperty, float* times, NativeWrapBaseValue* output, UIntPtr length, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValueType path_property_get_type(IntPtr pathProperty);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeWrapBaseValueType property_get_type(IntPtr property);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCValueProperty property_get_value(IntPtr property);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCTimeUnit property_get_last_updated(IntPtr property);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCTimeUnit get_time();

        // ---- timeline ------------------------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr create_timeline_coroutine_manager();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void destroy_timeline_coroutine_manager(IntPtr manager);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCEventId timeline_add_event(
            IntPtr manager, float bpm, IntPtr eventData);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern byte timeline_remove_event(IntPtr manager, NativeCEventId id);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern uint timeline_remove_events_between(
            IntPtr manager, NativeTrackKey trackKey, float startSongTime, float endSongTime);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void timeline_clear(IntPtr manager);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void timeline_apply(
            IntPtr manager, float songTime, IntPtr context, IntPtr tracksHolder);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCValueNullable timeline_value_at(
            IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCValueNullable timeline_path_interpolate(
            IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property,
            float pathTime, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCPathBlend timeline_path_blend(
            IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property);

        // ---- tracks --------------------------------------------------------

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_create_named([MarshalAs(Utf8)] string name);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_destroy(IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_reset(IntPtr track);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_set_name(IntPtr track, [MarshalAs(Utf8)] string name);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_name(IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_register_game_object(IntPtr track, NativeGameObject gameObject);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_unregister_game_object(IntPtr track, NativeGameObject gameObject);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_game_objects(IntPtr track, out UIntPtr size);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_register_property(
            IntPtr track, [MarshalAs(Utf8)] string id, IntPtr property);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_property(IntPtr track, [MarshalAs(Utf8)] string id);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_property_by_name(IntPtr track, uint id);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_path_property_by_name(IntPtr track, uint id);

        // ---- path properties map -------------------------------------------

        // No target can marshal a UTF-8 string array, so convert each name by hand.
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "path_properties_map_from_json")]
        private static extern IntPtr path_properties_map_from_json_raw(
            IntPtr json, IntPtr[] customNames, NativeWrapBaseValueType[] customTypes, UIntPtr customLength,
            IntPtr context, IntPtr namedPointDefsJson);

        internal static IntPtr path_properties_map_from_json(
            string json, string[] customNames, NativeWrapBaseValueType[] customTypes, UIntPtr customLength,
            IntPtr context, string? namedPointDefsJson)
        {
            var names = new TracksRs.Utf8Handle[customNames.Length];
            try
            {
                var pointers = new IntPtr[customNames.Length];
                for (var i = 0; i < customNames.Length; i++)
                {
                    names[i] = new TracksRs.Utf8Handle(customNames[i]);
                    pointers[i] = names[i].Pointer;
                }

                using (var buffer = new TracksRs.Utf8Handle(json))
                using (var named = new TracksRs.Utf8Handle(namedPointDefsJson))
                {
                    return path_properties_map_from_json_raw(
                        buffer.Pointer, pointers, customTypes, customLength, context, named.Pointer);
                }
            }
            finally
            {
                foreach (var name in names)
                {
                    name?.Dispose();
                }
            }
        }

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr path_properties_map_get(IntPtr map, [MarshalAs(Utf8)] string id);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void path_properties_map_free(IntPtr map);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr path_properties_map_get_by_name(IntPtr map, uint id);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_register_path_property(
            IntPtr track, [MarshalAs(Utf8)] string id, IntPtr property);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_get_path_property(IntPtr track, [MarshalAs(Utf8)] string id);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCPropertiesMap track_get_properties_map(IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCPathPropertiesMap track_get_path_properties_map(IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCPropertiesValues track_get_properties_values(IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeCPathPropertiesValues track_get_path_properties_values(
            IntPtr track, float time, IntPtr context);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr track_register_game_object_callback(
            IntPtr track, IntPtr callback, IntPtr userData);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void track_remove_game_object_callback(IntPtr track, IntPtr callback);

        // ---- tracks holder -------------------------------------------------

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_holder_create();

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern void tracks_holder_destroy(IntPtr holder);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeTrackKey tracks_holder_add_track(IntPtr holder, IntPtr track);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_holder_get_track(IntPtr holder, NativeTrackKey key);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_holder_get_track_mut(IntPtr holder, NativeTrackKey key);

#if !NETSTANDARD2_0
        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern IntPtr tracks_holder_get_track_by_name(
            IntPtr holder, [MarshalAs(Utf8)] string name);

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern NativeTrackKey tracks_holder_get_track_key(
            IntPtr holder, [MarshalAs(Utf8)] string name);
#endif

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true)]
        internal static extern UIntPtr tracks_holder_count(IntPtr holder);

#if NETSTANDARD2_0
        // netstandard2.0 has no UnmanagedType.LPUTF8Str. Convert every managed
        // string to a UTF-8 buffer and call the same export through an IntPtr.

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "base_provider_context_set_value")]
        private static extern void base_provider_context_set_value_raw(
            IntPtr ctx, IntPtr baseName, NativeWrapBaseValue value);

        internal static void base_provider_context_set_value(
            IntPtr ctx, string baseName, NativeWrapBaseValue value)
        {
            using (var name = new TracksRs.Utf8Handle(baseName))
            {
                base_provider_context_set_value_raw(ctx, name.Pointer, value);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "base_provider_context_get_value")]
        private static extern NativeWrapBaseValue base_provider_context_get_value_raw(
            IntPtr ctx, IntPtr baseName);

        internal static NativeWrapBaseValue base_provider_context_get_value(IntPtr ctx, string baseName)
        {
            using (var name = new TracksRs.Utf8Handle(baseName))
            {
                return base_provider_context_get_value_raw(ctx, name.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "base_provider_context_get_values_array")]
        private static extern NativeWrappedValues base_provider_context_get_values_array_raw(
            IntPtr ctx, IntPtr baseName);

        internal static NativeWrappedValues base_provider_context_get_values_array(
            IntPtr ctx, string baseName)
        {
            using (var name = new TracksRs.Utf8Handle(baseName))
            {
                return base_provider_context_get_values_array_raw(ctx, name.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "base_provider_context_get_type")]
        private static extern NativeWrapBaseValueType base_provider_context_get_type_raw(
            IntPtr ctx, IntPtr baseName);

        internal static NativeWrapBaseValueType base_provider_context_get_type(
            IntPtr ctx, string baseName)
        {
            using (var name = new TracksRs.Utf8Handle(baseName))
            {
                return base_provider_context_get_type_raw(ctx, name.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "string_to_property_name")]
        private static extern uint string_to_property_name_raw(IntPtr name);

        internal static uint string_to_property_name(string name)
        {
            using (var buffer = new TracksRs.Utf8Handle(name))
            {
                return string_to_property_name_raw(buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_create_named")]
        private static extern IntPtr track_create_named_raw(IntPtr name);

        internal static IntPtr track_create_named(string name)
        {
            using (var buffer = new TracksRs.Utf8Handle(name))
            {
                return track_create_named_raw(buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_set_name")]
        private static extern void track_set_name_raw(IntPtr track, IntPtr name);

        internal static void track_set_name(IntPtr track, string name)
        {
            using (var buffer = new TracksRs.Utf8Handle(name))
            {
                track_set_name_raw(track, buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_register_property")]
        private static extern void track_register_property_raw(
            IntPtr track, IntPtr id, IntPtr property);

        internal static void track_register_property(IntPtr track, string id, IntPtr property)
        {
            using (var buffer = new TracksRs.Utf8Handle(id))
            {
                track_register_property_raw(track, buffer.Pointer, property);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_get_property")]
        private static extern IntPtr track_get_property_raw(IntPtr track, IntPtr id);

        internal static IntPtr track_get_property(IntPtr track, string id)
        {
            using (var buffer = new TracksRs.Utf8Handle(id))
            {
                return track_get_property_raw(track, buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_register_path_property")]
        private static extern void track_register_path_property_raw(
            IntPtr track, IntPtr id, IntPtr property);

        internal static void track_register_path_property(IntPtr track, string id, IntPtr property)
        {
            using (var buffer = new TracksRs.Utf8Handle(id))
            {
                track_register_path_property_raw(track, buffer.Pointer, property);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "track_get_path_property")]
        private static extern IntPtr track_get_path_property_raw(IntPtr track, IntPtr id);

        internal static IntPtr track_get_path_property(IntPtr track, string id)
        {
            using (var buffer = new TracksRs.Utf8Handle(id))
            {
                return track_get_path_property_raw(track, buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_holder_get_track_by_name")]
        private static extern IntPtr tracks_holder_get_track_by_name_raw(
            IntPtr holder, IntPtr name);

        internal static IntPtr tracks_holder_get_track_by_name(IntPtr holder, string name)
        {
            using (var buffer = new TracksRs.Utf8Handle(name))
            {
                return tracks_holder_get_track_by_name_raw(holder, buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_holder_get_track_key")]
        private static extern NativeTrackKey tracks_holder_get_track_key_raw(
            IntPtr holder, IntPtr name);

        internal static NativeTrackKey tracks_holder_get_track_key(IntPtr holder, string name)
        {
            using (var buffer = new TracksRs.Utf8Handle(name))
            {
                return tracks_holder_get_track_key_raw(holder, buffer.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_make_base_point_definition_from_json")]
        private static extern IntPtr tracks_make_base_point_definition_from_json_raw(
            IntPtr json, NativeWrapBaseValueType type, IntPtr context);

        internal static IntPtr tracks_make_base_point_definition_from_json(
            string json, NativeWrapBaseValueType type, IntPtr context)
        {
            using (var buffer = new TracksRs.Utf8Handle(json))
            {
                return tracks_make_base_point_definition_from_json_raw(buffer.Pointer, type, context);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_make_float_point_definition_from_json")]
        private static extern IntPtr tracks_make_float_point_definition_from_json_raw(
            IntPtr json, IntPtr context);

        internal static IntPtr tracks_make_float_point_definition_from_json(
            string json, IntPtr context)
        {
            using (var buffer = new TracksRs.Utf8Handle(json))
            {
                return tracks_make_float_point_definition_from_json_raw(buffer.Pointer, context);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_make_vector3_point_definition_from_json")]
        private static extern IntPtr tracks_make_vector3_point_definition_from_json_raw(
            IntPtr json, IntPtr context);

        internal static IntPtr tracks_make_vector3_point_definition_from_json(
            string json, IntPtr context)
        {
            using (var buffer = new TracksRs.Utf8Handle(json))
            {
                return tracks_make_vector3_point_definition_from_json_raw(buffer.Pointer, context);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_make_vector4_point_definition_from_json")]
        private static extern IntPtr tracks_make_vector4_point_definition_from_json_raw(
            IntPtr json, IntPtr context);

        internal static IntPtr tracks_make_vector4_point_definition_from_json(
            string json, IntPtr context)
        {
            using (var buffer = new TracksRs.Utf8Handle(json))
            {
                return tracks_make_vector4_point_definition_from_json_raw(buffer.Pointer, context);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "tracks_make_quat_point_definition_from_json")]
        private static extern IntPtr tracks_make_quat_point_definition_from_json_raw(
            IntPtr json, IntPtr context);

        internal static IntPtr tracks_make_quat_point_definition_from_json(
            string json, IntPtr context)
        {
            using (var buffer = new TracksRs.Utf8Handle(json))
            {
                return tracks_make_quat_point_definition_from_json_raw(buffer.Pointer, context);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "event_data_from_json")]
        private static extern NativeCEventDataList event_data_from_json_raw(
            IntPtr eventJson, float bpm, IntPtr holder, IntPtr context, IntPtr namedPointDefsJson);

        internal static NativeCEventDataList event_data_from_json(
            string eventJson, float bpm, IntPtr holder, IntPtr context, string? namedPointDefsJson)
        {
            using (var json = new TracksRs.Utf8Handle(eventJson))
            using (var named = new TracksRs.Utf8Handle(namedPointDefsJson))
            {
                return event_data_from_json_raw(json.Pointer, bpm, holder, context, named.Pointer);
            }
        }

        [DllImport(LibraryName, CallingConvention = Cdecl, ExactSpelling = true, EntryPoint = "path_properties_map_get")]
        private static extern IntPtr path_properties_map_get_raw(IntPtr map, IntPtr id);

        internal static IntPtr path_properties_map_get(IntPtr map, string id)
        {
            using (var buffer = new TracksRs.Utf8Handle(id))
            {
                return path_properties_map_get_raw(map, buffer.Pointer);
            }
        }
#endif
    }
}
