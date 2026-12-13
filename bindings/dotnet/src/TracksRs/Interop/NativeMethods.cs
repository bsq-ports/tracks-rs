using System;
using System.Runtime.InteropServices;
using TracksRs;

#if !NETSTANDARD
using System.Runtime.CompilerServices;
#endif

namespace TracksRs.Interop;

/// <summary>
/// Raw P/Invoke surface. Every export uses the C ABI (cdecl), and every
/// string is marshalled as UTF-8 to match Rust's <c>CStr::to_str</c>.
/// These members are internal; use the safe wrappers.
/// </summary>
/// <remarks>
/// On .NET the imports below are source-generated with <c>LibraryImport</c>.
/// netstandard2.0 has neither <c>LibraryImport</c> nor UTF-8 string marshalling,
/// so NativeMethods.NetStandard.cs declares the same members with
/// <c>DllImport</c> and converts strings through <c>Utf8Handle</c>.
/// </remarks>
internal static partial class NativeMethods
{
#if TRACKS_RS_STATIC
    internal const string LibraryName = "__Internal";
#else
    internal const string LibraryName = "tracks_rs";
#endif

    // No target can marshal a UTF-8 string array, so each custom name is
    // converted by hand. path_properties_map_from_json_raw is declared per target.
    internal static IntPtr Path_properties_map_from_json(
        string json, string[] customNames, NativeWrapBaseValueType[] customTypes, UIntPtr customLength,
        IntPtr context, string? namedPointDefsJson)
    {
        var names = new Utf8Handle[customNames.Length];
        try
        {
            var pointers = new IntPtr[customNames.Length];
            for (var i = 0; i < customNames.Length; i++)
            {
                names[i] = new Utf8Handle(customNames[i]);
                pointers[i] = names[i].Pointer;
            }

            using var buffer = new Utf8Handle(json);
            using var named = new Utf8Handle(namedPointDefsJson);
            return path_properties_map_from_json_raw(
                buffer.Pointer, pointers, customTypes, customLength, context, named.Pointer);
        }
        finally
        {
            foreach (var name in names)
            {
                name?.Dispose();
            }
        }
    }

#if !NETSTANDARD
    // ---- panic firewall / diagnostics ---------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_rs_take_last_error();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_rs_last_error_message();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_rs_clear_last_error();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_rs_free_string(IntPtr value);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_rs_version();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_rs_error_generation();

    // ---- base provider context ----------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr base_provider_context_create();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void base_provider_context_destroy(IntPtr ctx);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void base_provider_context_set_value(
        IntPtr ctx, string baseName, NativeWrapBaseValue value);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValue base_provider_context_get_value(
        IntPtr ctx, string baseName);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrappedValues base_provider_context_get_values_array(
        IntPtr ctx, string baseName);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValueType base_provider_context_get_type(
        IntPtr ctx, string baseName);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void base_provider_context_update(IntPtr ctx, float delta);

    // Unsafe: `names` and `values` must each point to `length` elements that stay valid
    // for the call. The native side reads them and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void base_provider_context_set_values(
        IntPtr ctx, IntPtr* names, NativeWrapBaseValue* values, UIntPtr length);

    // ---- coroutine manager --------------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr create_coroutine_manager();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void destroy_coroutine_manager(IntPtr manager);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void start_event_coroutine(
        IntPtr manager, float bpm, float songTime, IntPtr context,
        IntPtr tracksHolder, IntPtr eventData);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void poll_events(
        IntPtr manager, float songTime, IntPtr context, IntPtr tracksHolder);

    // ---- easings -------------------------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial float interpolate_easing(NativeEasing easing, float t);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeEasing get_easing_function_by_index(int index);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial int get_easing_function_count();

    // ---- event data ----------------------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr event_data_to_rust(in NativeCEventData cEventData);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void event_data_dispose(IntPtr eventData);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCEventDataList event_data_from_json(
        string eventJson, float bpm, IntPtr holder, IntPtr context,
        string? namedPointDefsJson);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void event_data_list_free(NativeCEventDataList list);

    // ---- base point definition -----------------------------------------

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_make_base_point_definition_from_json(
        string json, NativeWrapBaseValueType type, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void base_point_definition_free(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_interpolate_base_point_definitions_batch(
        IntPtr* definitions, float* times, UIntPtr length, IntPtr context, NativeWrapBaseValue* output, byte* isLast);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValue tracks_interpolate_base_point_definition(
        IntPtr pointDefinition, float time, out byte isLast, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_base_point_definition_count(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte tracks_base_point_definition_has_base_provider(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValueType tracks_base_point_definition_get_type(IntPtr pointDefinition);

    // ---- typed point definitions ---------------------------------------

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_make_float_point_definition_from_json(
        string json, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_free_float_point_definition(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeFloatInterpolationResult tracks_interpolate_float(
        IntPtr pointDefinition, float time, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_float_count(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte tracks_float_has_base_provider(IntPtr pointDefinition);

    // Unsafe: `times` and `output` must each point to `length` elements that stay
    // valid for the call (callers pin managed arrays with `fixed`). The native side
    // reads `times`, writes `output`, and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_interpolate_float_batch(
        IntPtr pointDefinition, float* times, float* output, UIntPtr length, IntPtr context);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_make_vector3_point_definition_from_json(
        string json, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_free_vector3_point_definition(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeVector3InterpolationResult tracks_interpolate_vector3(
        IntPtr pointDefinition, float time, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_vector3_count(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte tracks_vector3_has_base_provider(IntPtr pointDefinition);

    // Unsafe: `times` and `output` must each point to `length` elements that stay
    // valid for the call (callers pin managed arrays with `fixed`). The native side
    // reads `times`, writes `output`, and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_interpolate_vector3_batch(
        IntPtr pointDefinition, float* times, NativeWrapVec3* output, UIntPtr length, IntPtr context);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_make_vector4_point_definition_from_json(
        string json, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_free_vector4_point_definition(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeVector4InterpolationResult tracks_interpolate_vector4(
        IntPtr pointDefinition, float time, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_vector4_count(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte tracks_vector4_has_base_provider(IntPtr pointDefinition);

    // Unsafe: `times` and `output` must each point to `length` elements that stay
    // valid for the call (callers pin managed arrays with `fixed`). The native side
    // reads `times`, writes `output`, and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_interpolate_vector4_batch(
        IntPtr pointDefinition, float* times, NativeWrapVec4* output, UIntPtr length, IntPtr context);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_make_quat_point_definition_from_json(
        string json, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_free_quat_point_definition(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeQuaternionInterpolationResult tracks_interpolate_quat(
        IntPtr pointDefinition, float time, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_quat_count(IntPtr pointDefinition);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte tracks_quat_has_base_provider(IntPtr pointDefinition);

    // Unsafe: `times` and `output` must each point to `length` elements that stay
    // valid for the call (callers pin managed arrays with `fixed`). The native side
    // reads `times`, writes `output`, and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_interpolate_quat_batch(
        IntPtr pointDefinition, float* times, NativeWrapQuat* output, UIntPtr length, IntPtr context);

    // ---- path / value properties ---------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr path_property_create();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr path_property_create_typed(NativeWrapBaseValueType type);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void path_property_finish(IntPtr pathProperty);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial uint string_to_property_name(string name);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void path_property_init(IntPtr pathProperty, IntPtr newPointData);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void path_property_free(IntPtr pathProperty);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial float path_property_get_time(IntPtr pathProperty);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void path_property_set_time(IntPtr pathProperty, float time);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCValueNullable path_property_interpolate(
        IntPtr pathProperty, float time, IntPtr context);

    // Unsafe: `times` and `output` must each point to `length` elements that stay
    // valid for the call (callers pin managed arrays with `fixed`). The native side
    // reads `times`, writes `output`, and keeps neither pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial byte path_property_interpolate_batch(
        IntPtr pathProperty, float* times, NativeWrapBaseValue* output, UIntPtr length, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValueType path_property_get_type(IntPtr pathProperty);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeWrapBaseValueType property_get_type(IntPtr property);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCValueProperty property_get_value(IntPtr property);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCTimeUnit property_get_last_updated(IntPtr property);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCTimeUnit get_time();

    // ---- timeline ------------------------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr create_timeline_coroutine_manager();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void destroy_timeline_coroutine_manager(IntPtr manager);

    // Unsafe: `keys` and `output` must each point to `length` elements that stay valid
    // for the call. The native side reads one, writes the other and keeps neither.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_holder_get_properties_values_batch(
        IntPtr holder, NativeTrackKey* keys, UIntPtr length, NativeCPropertiesValues* output);

    // Unsafe: `queries` and `output` must each point to `length` elements that stay valid
    // for the call. The native side reads one, writes the other and keeps neither.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_holder_get_path_properties_values_batch(
        IntPtr holder, NativePathQuery* queries, UIntPtr length, IntPtr context, NativeCPathPropertiesValues* output);

    // Unsafe: `queries` and `output` must each point to `length` elements that stay valid
    // for the call. The native side reads one, writes the other and keeps neither.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void timeline_get_values_batch(
        IntPtr manager, NativeTimelineQuery* queries, UIntPtr length, IntPtr context, NativeCPropertiesValues* output);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void timeline_get_path_values_batch(
        IntPtr manager, NativeTimelineQuery* queries, UIntPtr length, IntPtr context,
        NativeCPathPropertiesValues* output);

    // Unsafe: `events` and `ids` must each point to `length` elements that stay valid
    // for the call. The native side clones each event and keeps no pointer.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void timeline_add_events(
        IntPtr manager, float bpm, IntPtr* events, UIntPtr length, NativeCEventId* ids);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCEventId timeline_add_event(
        IntPtr manager, float bpm, IntPtr eventData);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial byte timeline_remove_event(IntPtr manager, NativeCEventId id);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial uint timeline_remove_events_between(
        IntPtr manager, NativeTrackKey trackKey, float startSongTime, float endSongTime);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void timeline_clear(IntPtr manager);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void timeline_apply(
        IntPtr manager, float songTime, IntPtr context, IntPtr tracksHolder);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCValueNullable timeline_value_at(
        IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCValueNullable timeline_path_interpolate(
        IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property,
        float pathTime, IntPtr context);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCPathBlend timeline_path_blend(
        IntPtr manager, float songTime, NativeTrackKey trackKey, in NativeCEventType property);

    // ---- tracks --------------------------------------------------------

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_create_named(string name);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_destroy(IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_reset(IntPtr track);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_set_name(IntPtr track, string name);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_name(IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_register_game_object(IntPtr track, NativeGameObject gameObject);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_unregister_game_object(IntPtr track, NativeGameObject gameObject);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_game_objects(IntPtr track, out UIntPtr size);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_register_property(
        IntPtr track, string id, IntPtr property);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_property(IntPtr track, string id);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_property_by_name(IntPtr track, uint id);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_path_property_by_name(IntPtr track, uint id);

    // ---- path properties map -------------------------------------------

    [LibraryImport(LibraryName, EntryPoint = "path_properties_map_from_json")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static partial IntPtr path_properties_map_from_json_raw(
        IntPtr json, IntPtr[] customNames, NativeWrapBaseValueType[] customTypes, UIntPtr customLength,
        IntPtr context, IntPtr namedPointDefsJson);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr path_properties_map_get(IntPtr map, string id);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void path_properties_map_free(IntPtr map);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr path_properties_map_get_by_name(IntPtr map, uint id);

    // Unsafe: `maps`, `times` and `output` must each point to `length` elements that stay
    // valid for the call. The native side reads the first two, writes `output` and keeps none.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void path_properties_maps_get_values_batch(
        IntPtr* maps, float* times, UIntPtr length, IntPtr context, NativeCPathPropertiesValues* output);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_register_path_property(
        IntPtr track, string id, IntPtr property);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_get_path_property(IntPtr track, string id);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCPropertiesMap track_get_properties_map(IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCPathPropertiesMap track_get_path_properties_map(IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCPropertiesValues track_get_properties_values(IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeCPathPropertiesValues track_get_path_properties_values(
        IntPtr track, float time, IntPtr context);

    // Unsafe: `tracks` and `output` must each point to `length` elements that stay valid
    // for the call. The native side reads one, writes the other and keeps neither.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void tracks_get_properties_values_batch(
        IntPtr* tracks, UIntPtr length, NativeCPropertiesValues* output);

    // Unsafe: `times` and `output` must each point to `length` elements that stay valid
    // for the call. The native side reads one, writes the other and keeps neither.
    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static unsafe partial void track_get_path_properties_values_batch(
        IntPtr track, float* times, UIntPtr length, IntPtr context, NativeCPathPropertiesValues* output);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr track_register_game_object_callback(
        IntPtr track, IntPtr callback, IntPtr userData);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void track_remove_game_object_callback(IntPtr track, IntPtr callback);

    // ---- tracks holder -------------------------------------------------

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_holder_create();

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial void tracks_holder_destroy(IntPtr holder);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeTrackKey tracks_holder_add_track(IntPtr holder, IntPtr track);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_holder_get_track(IntPtr holder, NativeTrackKey key);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_holder_get_track_mut(IntPtr holder, NativeTrackKey key);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial IntPtr tracks_holder_get_track_by_name(
        IntPtr holder, string name);

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial NativeTrackKey tracks_holder_get_track_key(
        IntPtr holder, string name);

    [LibraryImport(LibraryName)]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    internal static partial UIntPtr tracks_holder_count(IntPtr holder);
#endif
}
