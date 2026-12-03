use std::fmt::Write;

use havok_formats::animation::{Animation, Tracks};
use havok_formats::spline::{
    EncodeParams, FloatData, Knots, PackedQuaternion, QuaternionData, RotationData, ScalarData,
    SplineBlocks, TrackParams, VectorData,
};
use serde_json::{Value, json};

pub(super) fn bits(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

pub(super) fn hex(bytes: &[u8]) -> String {
    let mut result = String::with_capacity(bytes.len() * 2);
    for byte in bytes {
        write!(&mut result, "{byte:02x}").expect("writing to a string");
    }
    result
}

fn animation_header(animation: &Animation) -> Value {
    assert!(animation.extracted_motion.is_none());
    json!({
        "class": animation.class,
        "kind": format!("{:?}", animation.kind),
        "duration_bits": bits(animation.duration),
        "transform_track_count": animation.transform_tracks,
        "float_track_count": animation.float_tracks,
        "annotation_tracks": animation.annotation_tracks,
        "extracted_motion": null,
    })
}

fn track_options(track: &TrackParams) -> Value {
    json!({
        "translation_tolerance_bits": bits(track.translation_tolerance),
        "rotation_tolerance_bits": bits(track.rotation_tolerance),
        "scale_tolerance_bits": bits(track.scale_tolerance),
        "float_tolerance_bits": bits(track.float_tolerance),
        "translation_degree": track.translation_degree,
        "rotation_degree": track.rotation_degree,
        "scale_degree": track.scale_degree,
        "float_degree": track.float_degree,
        "translation_quantization_code": track.translation_quantization.code(),
        "rotation_quantization_code": track.rotation_quantization.code(),
        "scale_quantization_code": track.scale_quantization.code(),
    })
}

/// Captures the exact source values and options passed to a successful encode.
pub(super) fn input(source: &Animation, options: &EncodeParams) -> Value {
    let Tracks::Interleaved(data) = &source.tracks else {
        panic!("reference input must be interleaved");
    };
    let transform_count = source.transform_tracks;
    let float_count = source.float_tracks;
    let frame_count = if transform_count > 0 {
        data.transforms.len() / transform_count
    } else {
        data.floats.len() / float_count
    };
    let frames: Vec<_> = (0..frame_count)
        .map(|frame| {
            let first_transform = frame * transform_count;
            let first_float = frame * float_count;
            let transforms: Vec<_> = data.transforms[first_transform..first_transform + transform_count]
                .iter()
                .map(|track| {
                    json!({
                        "translation_bits": track.translation.map(bits),
                        "rotation_bits": track.rotation.map(bits),
                        "scale_bits": track.scale.map(bits),
                    })
                })
                .collect();
            let float_bits: Vec<_> = data.floats[first_float..first_float + float_count]
                .iter().copied().map(bits).collect();
            json!({ "transforms": transforms, "float_bits": float_bits })
        })
        .collect();
    json!({
        "header": animation_header(source),
        "frames": frames,
        "options": {
            "flavor": format!("{:?}", options.flavor),
            "max_frames_per_block": options.max_frames_per_block,
            "guard": options.guard,
            "transform_tracks": options.transform.iter().map(track_options).collect::<Vec<_>>(),
            "float_tracks": options.float.iter().map(track_options).collect::<Vec<_>>(),
        },
    })
}

fn knots(value: &Knots) -> Value {
    json!({ "degree": value.degree, "byte_knots": value.values })
}

fn scalar(value: &ScalarData) -> Value {
    match value {
        ScalarData::Absent => json!({ "kind": "absent" }),
        ScalarData::Static(value) => json!({ "kind": "static", "value_bits": bits(*value) }),
        ScalarData::Spline { min, max, values } => json!({
            "kind": "spline",
            "min_bits": bits(*min),
            "max_bits": bits(*max),
            "control_codes": values,
        }),
    }
}

fn vector(value: &VectorData) -> Value {
    json!({
        "flags": value.flags,
        "quantization_code": value.quantization.code(),
        "knots": value.knots.as_ref().map(knots),
        "components": value.components.each_ref().map(scalar),
    })
}

fn packed(value: &PackedQuaternion) -> Value {
    match value {
        PackedQuaternion::ThreeComp40(bytes) => json!({ "bytes_hex": hex(bytes) }),
        PackedQuaternion::ThreeComp48(words) => json!({ "words": words }),
        PackedQuaternion::Uncompressed(point) => json!({ "component_bits": point.map(bits) }),
    }
}

fn rotation(value: &RotationData) -> Value {
    let record = match &value.value {
        QuaternionData::Absent => json!({ "kind": "absent" }),
        QuaternionData::Static(value) => json!({ "kind": "static", "control": packed(value) }),
        QuaternionData::Spline { knots: curve, points } => json!({
            "kind": "spline",
            "knots": knots(curve),
            "controls": points.iter().map(packed).collect::<Vec<_>>(),
        }),
    };
    json!({
        "flags": value.flags,
        "quantization_code": value.quantization.code(),
        "record": record,
    })
}

fn float(value: &FloatData) -> Value {
    match value {
        FloatData::Static(value) => json!({ "kind": "static", "mask": 0x03, "value_bits": bits(*value) }),
        FloatData::Spline { knots: curve, min, max, values } => json!({
            "kind": "spline",
            "mask": 0x12,
            "knots": knots(curve),
            "min_bits": bits(*min),
            "max_bits": bits(*max),
            "control_codes": values,
        }),
    }
}

/// Captures the encoded bytes and the stored records checked against the decoder.
pub(super) fn output(encoded: &Animation, stored: &SplineBlocks) -> Value {
    let Tracks::Spline(data) = &encoded.tracks else {
        panic!("reference output must contain spline data");
    };
    let blocks: Vec<_> = stored
        .blocks
        .iter()
        .map(|block| {
            let tracks: Vec<_> = block
                .tracks
                .iter()
                .map(|track| {
                    json!({
                        "translation": vector(&track.position),
                        "rotation": rotation(&track.rotation),
                        "scale": vector(&track.scale),
                    })
                })
                .collect();
            json!({ "tracks": tracks, "floats": block.floats.iter().map(float).collect::<Vec<_>>() })
        })
        .collect();
    let mut header = animation_header(encoded);
    header["num_frames"] = data.num_frames.into();
    header["num_blocks"] = data.num_blocks.into();
    header["max_frames_per_block"] = data.max_frames_per_block.into();
    header["mask_and_quantization_size"] = data.mask_and_quantization_size.into();
    header["block_duration_bits"] = bits(data.block_duration).into();
    header["block_inverse_duration_bits"] = bits(data.block_inverse_duration).into();
    header["frame_duration_bits"] = bits(data.frame_duration).into();
    header["block_offsets"] = json!(data.block_offsets);
    header["float_block_offsets"] = json!(data.float_block_offsets);
    header["transform_offsets"] = json!(data.transform_offsets);
    header["float_offsets"] = json!(data.float_offsets);
    header["endian"] = data.endian.into();
    json!({
        "header": header,
        "blocks": blocks,
        "guard": stored.guard,
        "payload_hex": hex(&data.data),
    })
}
