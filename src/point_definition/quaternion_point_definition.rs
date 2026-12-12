use std::rc::Rc;
use bs_mapping_data::animation::{ModifierOperation, PointFlag, Spline};
use bs_mapping_data::easing::NoodleEasing;
use glam::{Quat, Vec3, vec3};
use smallvec::SmallVec;

use crate::{
    base_provider_context::BaseProviderContext,
    base_value::WrapBaseValueType,
    modifiers::quaternion_modifier::{QuaternionModifier, QuaternionValues},
    point_data::{PointDataLike, quaternion_point_data::QuaternionPointData},
    prelude::{AbstractValueProvider, ValueProvider},
    quaternion_utils::QuaternionUtilsExt,
    value_types::ValueType,
};

use super::PointDefinitionLike;

#[derive(Default, Debug, Clone)]
pub struct QuaternionPointDefinition {
    points: Rc<[QuaternionPointData]>,
}

impl PointDefinitionLike<Quat> for QuaternionPointDefinition {
    type Modifier = QuaternionModifier;
    type PointData = QuaternionPointData;

    fn get_count(&self) -> usize {
        self.points.len()
    }

    fn has_base_provider(&self) -> bool {
        self.points.iter().any(PointDataLike::has_base_provider)
    }

    fn interpolate_points(
        &self,
        l: &Self::PointData,
        r: &Self::PointData,
        _l_index: usize,
        _r_index: usize,
        time: f32,
        context: &BaseProviderContext,
    ) -> Quat {
        let point_l = PointDataLike::get_point(l, context);
        let point_r = PointDataLike::get_point(r, context);
        point_l.slerp(point_r, time)
    }

    fn create_modifier(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<Self::Modifier>,
        operation: ModifierOperation,
        context: &BaseProviderContext,
    ) -> Self::Modifier {
        // values are stored as euler angles in the point definition,
        // but we want to convert them to quaternions for the modifier
        // euler angles [x, y, z] in degrees are converted to quaternions using the same convention as Unity (ZXY(Ex) order)
        let val = match values.as_slice() {
            [ValueProvider::Static(static_val)]
                if static_val.values(context).len() == Vec3::VALUE_COUNT =>
            {
                let values = &static_val.values;
                let raw_vector = vec3(values[0], values[1], values[2]);
                let quat = Quat::from_unity_euler_degrees(raw_vector);
                QuaternionValues::Static(raw_vector, quat)
            }
            _ => {
                let count: usize = values.iter().map(|v| v.values(context).len()).sum();
                assert_eq!(count, 3, "Quaternion modifier point must have 3 numbers");
                QuaternionValues::Dynamic(values)
            }
        };

        QuaternionModifier::new(val, modifiers, operation)
    }

    fn create_point_data(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<Self::Modifier>,
        _flags: &[PointFlag],
        easing: NoodleEasing,
        _spline: Option<&Spline>,
        context: &BaseProviderContext,
    ) -> Self::PointData {
        let (base_values, time) = match values.as_slice() {
            // [vec3, time]
            [ValueProvider::Static(static_val)]
                if static_val.values(context).len() == Vec3::VALUE_COUNT + 1 =>
            {
                let values = &static_val.values;
                let raw_vector_point = Vec3::new(values[0], values[1], values[2]);
                let quat = Quat::from_unity_euler_degrees(raw_vector_point);

                let time = values[Vec3::VALUE_COUNT];

                (QuaternionValues::Static(raw_vector_point, quat), time)
            }
            _ => {
                // https://github.com/Aeroluna/Heck/blob/1dc9f470a7f8d3e64d0e3bc34e2f2279190eb8b8/Heck/Animation/PointDefinition/Vector3PointDefinition.cs#L80-L81
                let time = values.last()
                    .and_then(|vp| vp.values(context).last().copied())
                    .unwrap_or_else(|| panic!("Expected at least one value provider with at least {} values for point data, with the last one being time",
                        Vec3::VALUE_COUNT + 1));

                (QuaternionValues::Dynamic(values), time)
            }
        };

        QuaternionPointData::new(base_values, time, modifiers, easing)
    }

    fn get_points(&self) -> &[Self::PointData] {
        &self.points
    }

    fn get_type(&self) -> WrapBaseValueType {
        WrapBaseValueType::Quat
    }

    fn new(points: Vec<Self::PointData>) -> Self {
        Self {
            points: Rc::from(points),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use glam::{EulerRot, Quat};

    #[cfg(not(feature = "json"))]
    compile_error!("Tests for QuaternionPointDefinition require the 'json' feature to be enabled");

    use serde_json::json;

    use crate::{
        base_provider_context::BaseProviderContext,
        point_data::quaternion_point_data::QuaternionPointData,
        point_definition::PointDefinitionLike,
    };

    // Use Unity's Euler rotation order (ZXY(Ex)) for expected values in tests
    const UNITY_EULER: EulerRot = EulerRot::ZXYEx;

    fn approx_eq(a: f32, b: f32, eps: f32) -> bool {
        (a - b).abs() <= eps
    }

    #[test]
    fn local_rotation_interpolation_and_quat_values() {
        // _localRotation array
        let js = json!([
            [0.0, 0.0, 0.0, 0.0],
            [0.0, 0.0, 0.0, 0.1],
            [0.0, -90.0, 0.0, 0.2],
            [-90.0, -90.0, 0.0, 0.3]
        ]);

        let mut ctx = BaseProviderContext::new();

        let def = QuaternionPointDefinition::parse(js, &mut ctx);

        // sanity
        assert_eq!(def.get_count(), 4);

        // Initial (time 0.0)
        let (q0, _is_last0) = def.interpolate(0.0, &ctx);
        let e0 = q0.to_unity_euler_degrees();
        assert!(approx_eq(e0.z, 0.0, 1e-3));
        assert!(approx_eq(e0.y, 0.0, 1e-3));
        assert!(approx_eq(e0.z, 0.0, 1e-3));
        // identity quaternion expected
        assert!(approx_eq(q0.x, 0.0, 1e-3));
        assert!(approx_eq(q0.y, 0.0, 1e-3));
        assert!(approx_eq(q0.z, 0.0, 1e-3));
        assert!(approx_eq(q0.w, 1.0, 1e-3));

        // Intermediate between 0.1 and 0.2 -> t = 0.15 -> normalized 0.5 between those points
        let (q_mid, _is_last_mid) = def.interpolate(0.15, &ctx);
        // Build expected by slerping the endpoint quaternions
        let q_l = Quat::from_unity_euler_degrees(Vec3::new(0.0f32, 0.0f32, 0.0f32));
        let q_r = Quat::from_unity_euler_degrees(Vec3::new(0.0f32, -90.0f32, 0.0f32));
        let expected_mid = q_l.slerp(q_r, 0.5);

        // compare quaternion components
        assert!(approx_eq(q_mid.x, expected_mid.x, 1e-3));
        assert!(approx_eq(q_mid.y, expected_mid.y, 1e-3));
        assert!(approx_eq(q_mid.z, expected_mid.z, 1e-3));
        assert!(approx_eq(q_mid.w, expected_mid.w, 1e-3));

        // compare euler angles (converted to degrees)
        let e_mid = q_mid.to_unity_euler_degrees();
        let e_expected = expected_mid.to_unity_euler_degrees();
        assert!(approx_eq(e_mid.x, e_expected.x, 1e-2));
        assert!(approx_eq(e_mid.y, e_expected.y, 1e-2));
        assert!(approx_eq(e_mid.z, e_expected.z, 1e-2));

        // Final (time 0.3)
        let (q_final, is_last_final) = def.interpolate(0.3, &ctx);
        let expected_final = Quat::from_euler(
            UNITY_EULER,
            0.0f32.to_radians(),
            (-90.0f32).to_radians(),
            (-90.0f32).to_radians(),
        );

        assert!(approx_eq(q_final.x, expected_final.x, 1e-3));
        assert!(approx_eq(q_final.y, expected_final.y, 1e-3));
        assert!(approx_eq(q_final.z, expected_final.z, 1e-3));
        assert!(approx_eq(q_final.w, expected_final.w, 1e-3));

        let e_final = q_final.to_unity_euler_degrees();
        let e_expected_final = expected_final.to_unity_euler_degrees();
        assert!(approx_eq(e_final.x, e_expected_final.x, 1e-2));
        assert!(approx_eq(e_final.y, e_expected_final.y, 1e-2));
        assert!(approx_eq(e_final.z, e_expected_final.z, 1e-2));
        assert!(is_last_final);
    }

    #[test]
    fn local_rotation_from_unity_quats() {
        // Build quaternion points directly (Unity-style xyzw)
        let ctx = BaseProviderContext::new();

        // Build quaternions from the same euler angles as the previous test
        let q0 = Quat::from_unity_euler_degrees(Vec3::new(0.0, 0.0, 0.0));
        let q1 = Quat::from_unity_euler_degrees(Vec3::new(0.0, 0.0, 0.0));

        let q2 = Quat::from_unity_euler_degrees(Vec3::new(0.0f32, -90.0f32, 0.0f32));
        let q3 = Quat::from_unity_euler_degrees(Vec3::new(-90.0f32, -90.0f32, 0.0f32));

        let p0 = QuaternionPointData::new(
            QuaternionValues::Static(Vec3::new(0.0, 0.0, 0.0), q0),
            0.0,
            vec![],
            NoodleEasing::EaseLinear,
        );
        let p1 = QuaternionPointData::new(
            QuaternionValues::Static(Vec3::new(0.0, 0.0, 0.0), q1),
            0.1,
            vec![],
            NoodleEasing::EaseLinear,
        );
        let p2 = QuaternionPointData::new(
            QuaternionValues::Static(Vec3::new(0.0, -90.0, 0.0), q2),
            0.2,
            vec![],
            NoodleEasing::EaseLinear,
        );
        let p3 = QuaternionPointData::new(
            QuaternionValues::Static(Vec3::new(-90.0, -90.0, 0.0), q3),
            0.3,
            vec![],
            NoodleEasing::EaseLinear,
        );

        let def = QuaternionPointDefinition::new(vec![p0, p1, p2, p3]);

        // sanity
        assert_eq!(def.get_count(), 4);

        // initial
        let (qi0, last0) = def.interpolate(0.0, &ctx);
        let e0 = qi0.to_unity_euler_degrees();
        assert!(approx_eq(e0.x, 0.0, 1e-3));
        assert!(approx_eq(e0.y, 0.0, 1e-3));
        assert!(approx_eq(e0.z, 0.0, 1e-3));
        assert!(approx_eq(qi0.x, q0.x, 1e-3));
        assert!(approx_eq(qi0.y, q0.y, 1e-3));
        assert!(approx_eq(qi0.z, q0.z, 1e-3));
        assert!(approx_eq(qi0.w, q0.w, 1e-3));
        assert!(!last0);

        // mid (0.15) slerp between q1 and q2
        let (qmid, lastmid) = def.interpolate(0.15, &ctx);
        let expected_mid = q1.slerp(q2, 0.5);
        assert!(approx_eq(qmid.x, expected_mid.x, 1e-3));
        assert!(approx_eq(qmid.y, expected_mid.y, 1e-3));
        assert!(approx_eq(qmid.z, expected_mid.z, 1e-3));
        assert!(approx_eq(qmid.w, expected_mid.w, 1e-3));
        let e_mid = qmid.to_unity_euler_degrees();
        let e_expected = expected_mid.to_unity_euler_degrees();
        assert!(approx_eq(e_mid.x, e_expected.x, 1e-2));
        assert!(approx_eq(e_mid.y, e_expected.y, 1e-2));
        assert!(approx_eq(e_mid.z, e_expected.z, 1e-2));
        assert!(!lastmid);

        // final
        let (qf, lastf) = def.interpolate(0.3, &ctx);
        assert!(approx_eq(qf.x, q3.x, 1e-3));
        assert!(approx_eq(qf.y, q3.y, 1e-3));
        assert!(approx_eq(qf.z, q3.z, 1e-3));
        assert!(approx_eq(qf.w, q3.w, 1e-3));
        let e_f = qf.to_unity_euler_degrees();
        let e_expected_f = q3.to_unity_euler_degrees();
        assert!(approx_eq(e_f.x, e_expected_f.x, 1e-2));
        assert!(approx_eq(e_f.y, e_expected_f.y, 1e-2));
        assert!(approx_eq(e_f.z, e_expected_f.z, 1e-2));
        assert!(lastf);
    }
}
