// SPDX-License-Identifier: GPL-3.0-or-later

use havok_formats::animation::{Animation, AnimationType, InterleavedData, QsTransform, Tracks};
use havok_formats::spline::{EncodeParams, Flavor, RotationQuantization, ScalarQuantization, SplineBlocks, TrackParams, encode};
use serde_json::{Value, json};

use crate::{IDENTITY, Result, snapshot};

include!("pinned_oracle.rs");

fn fixture(
    name: &str,
    duration: f32,
    transforms: Vec<QsTransform>,
    floats: Vec<f32>,
    options: EncodeParams,
) -> Result<Value> {
    let source = Animation {
        class: "hkaInterleavedUncompressedAnimation".into(),
        kind: AnimationType::Interleaved,
        duration,
        transform_tracks: options.transform.len(),
        float_tracks: options.float.len(),
        extracted_motion: None,
        annotation_tracks: (0..options.transform.len()).map(|index| format!("track-{index}")).collect(),
        tracks: Tracks::Interleaved(InterleavedData { transforms, floats }),
    };
    let encoded = encode(&source, &options)?;
    let stored = SplineBlocks::read(&encoded)?;
    let Tracks::Spline(header) = &encoded.tracks else { unreachable!() };
    let written = stored.write()?;
    // Compare the packed bytes so an uncompressed NaN control can replay exactly.
    assert_eq!(written.data, header.data, "{name}: packed readback");
    assert_eq!(written.block_offsets, header.block_offsets, "{name}: block offsets");
    assert_eq!(written.float_block_offsets, header.float_block_offsets, "{name}: float offsets");
    assert_eq!(written.mask_and_quantization_size, header.mask_and_quantization_size, "{name}: mask area");
    Ok(json!({
        "name": name,
        "input": snapshot::input(&source, &options),
        "output": snapshot::output(&encoded, &stored),
    }))
}

fn mixed(name: &str, flavor: Flavor) -> Result<Value> {
    // These input bits are immediately below quantizer boundaries in wider arithmetic.
    const BELOW_8_BIT_CODE_96: f32 = f32::from_bits(0xbe7cfcfd);
    const BELOW_16_BIT_CODE_1: f32 = f32::from_bits(0x37800080);
    let position_x = [-1.0, BELOW_8_BIT_CODE_96, 1.0, 0.0, -0.75, -0.25];
    let scale_x = [0.0, BELOW_16_BIT_CODE_1, 1.0, 0.0625, 0.25, 0.75];
    let tie = [-0.5, 0.5, 0.5, 0.5];
    let mut transforms = Vec::new();
    let mut floats = Vec::new();
    for frame in 0..12 {
        let t = frame as f32 / 16.0;
        let y = t / 8.0;
        transforms.extend([
            QsTransform {
                translation: [position_x[frame % 6], -0.0, 0.5, 0.0],
                rotation: tie,
                scale: [scale_x[frame % 6], 2.0, 1.0, 0.0],
            },
            QsTransform {
                translation: [0.2 + t * 0.0625, 0.25, 0.0, 0.0],
                rotation: tie,
                scale: [1.0, 1.0 + t * 0.25, 1.0, 0.0],
            },
            QsTransform {
                translation: [0.0, t * t * 0.05, 0.0, 0.0],
                rotation: [0.0, y, 0.0, (1.0 - y * y).sqrt()],
                ..IDENTITY
            },
        ]);
        floats.push(scale_x[frame % 6]);
    }
    fixture(name, 0.1, transforms, floats, EncodeParams {
        max_frames_per_block: 6,
        transform: vec![
            TrackParams {
                translation_tolerance: 0.0,
                scale_tolerance: 0.0,
                translation_degree: 1,
                scale_degree: 1,
                translation_quantization: ScalarQuantization::Bits8,
                ..TrackParams::default()
            },
            TrackParams {
                translation_tolerance: 0.00075,
                scale_tolerance: 0.0025,
                translation_degree: 2,
                scale_degree: 1,
                rotation_quantization: RotationQuantization::ThreeComp48,
                scale_quantization: ScalarQuantization::Bits8,
                ..TrackParams::default()
            },
            TrackParams {
                rotation_tolerance: 0.0005,
                rotation_degree: 2,
                rotation_quantization: RotationQuantization::Uncompressed,
                ..TrackParams::default()
            },
        ],
        float: vec![TrackParams { float_tolerance: 0.0, float_degree: 1, ..TrackParams::default() }],
        guard: true,
        flavor,
    })
}

fn zero_controls(name: &str, flavor: Flavor) -> Result<Value> {
    let zero = QsTransform { rotation: [0.0; 4], ..IDENTITY };
    let negative_identity = QsTransform { rotation: [0.0, 0.0, 0.0, -1.0], ..IDENTITY };
    fixture(
        name,
        0.25,
        [zero, zero, zero, negative_identity].repeat(2),
        Vec::new(),
        EncodeParams {
            max_frames_per_block: 2,
            transform: [
                RotationQuantization::ThreeComp40,
                RotationQuantization::ThreeComp48,
                RotationQuantization::Uncompressed,
                RotationQuantization::ThreeComp40,
            ].into_iter().map(|rotation_quantization| TrackParams { rotation_quantization, ..TrackParams::default() }).collect(),
            float: Vec::new(),
            guard: false,
            flavor,
        },
    )
}

fn float_only(name: &str, samples: Vec<f32>) -> Result<Value> {
    fixture(name, 0.625, Vec::new(), samples, EncodeParams {
        max_frames_per_block: 6,
        transform: Vec::new(),
        float: vec![TrackParams { float_degree: 2, ..TrackParams::default() }],
        guard: false,
        flavor: Flavor::CompressAnim,
    })
}

fn guard(name: &str, tracks: usize, guard: bool) -> Result<Value> {
    fixture(name, 0.5, vec![IDENTITY; tracks * 5], Vec::new(),
        EncodeParams { max_frames_per_block: 4, ..EncodeParams::uniform(TrackParams::default(), tracks, 0, guard) })
}

fn active_guard(name: &str, varies: bool) -> Result<Value> {
    let negative_identity = [0.0, 0.0, 0.0, -1.0];
    let transforms = (0..5).flat_map(|frame| {
        let rotation = if varies && frame % 2 != 0 { [0.5; 4] } else { negative_identity };
        [IDENTITY, QsTransform { rotation, ..IDENTITY }]
    }).collect();
    let params = TrackParams { rotation_tolerance: 0.0, rotation_degree: 1, ..TrackParams::default() };
    fixture(name, 0.5, transforms, Vec::new(), EncodeParams {
        max_frames_per_block: 3,
        ..EncodeParams::uniform(params, 2, 0, true)
    })
}

fn packed_rotation(fixture: &Value, track: usize) -> &Value {
    &fixture["output"]["blocks"][0]["tracks"][track]["rotation"]["record"]["control"]
}

fn check_pair(games: &Value, compress_anim: &Value) {
    // The same source should expose both block timing roundings and both code truncation paths.
    assert_ne!(games["output"]["header"]["block_duration_bits"], compress_anim["output"]["header"]["block_duration_bits"]);
    for (case, code8, code16) in [(games, 96, 1), (compress_anim, 95, 0)] {
        let block = &case["output"]["blocks"][0];
        let first = &block["tracks"][0];
        assert_eq!(first["translation"]["components"][0]["control_codes"][1], code8);
        assert_eq!(first["scale"]["components"][0]["control_codes"][1], code16);
        assert_eq!(block["floats"][0]["control_codes"][1], code16);
        assert_eq!(block["tracks"][1]["translation"]["knots"]["degree"], 2);
        assert_eq!(block["tracks"][2]["translation"]["knots"]["degree"], 3);
    }
    assert_ne!(packed_rotation(games, 0), packed_rotation(compress_anim, 0));
    assert_ne!(packed_rotation(games, 1), packed_rotation(compress_anim, 1));
}

fn win32_bias_probe() -> Value {
    let payload = WIN32_STATICS.lines().find_map(|line| line.strip_prefix("data ")).unwrap();
    assert_eq!(&payload[..16], "4507000045000900");
    // 16 bytes of masks, then the first track's three static positions and no rotation or scale.
    let offset = 16 + 3 * size_of::<f32>();
    let bytes = &payload[offset * 2..(offset + 5) * 2];
    let word = (0..5).fold(0u64, |packed, byte| {
        packed | (u64::from(u8::from_str_radix(&bytes[byte * 2..byte * 2 + 2], 16).unwrap()) << (byte * 8))
    });
    let lanes = [word & 0xfff, (word >> 12) & 0xfff, (word >> 24) & 0xfff];
    assert_eq!(lanes, [2047, 2047, 4094]);
    assert_eq!(word >> 36, 0);
    let half = 0.5_f32.sqrt();
    let authored_rotation_bits = [half, 0.0, 0.0, half].map(snapshot::bits);
    json!({
        "archive_path": "tests/compress_anim/statics.txt",
        "tool": "Win32 Havok 2010.2 CompressAnim.exe",
        "track": 1,
        "payload_offset": offset,
        "rotation_bytes_hex": bytes,
        "authored_rotation_bits": authored_rotation_bits,
        "expected_zero_components": ["Y", "Z"],
        "retained_codes": lanes,
        "omitted_component": "X",
    })
}

pub(super) fn capture() -> Result<Value> {
    let games = mixed("mixed-games", Flavor::Games)?;
    let compress_anim = mixed("mixed-compress-anim", Flavor::CompressAnim)?;
    check_pair(&games, &compress_anim);
    let zero_games = zero_controls("zero-controls-games", Flavor::Games)?;
    let zero_compress_anim = zero_controls("zero-controls-compress-anim", Flavor::CompressAnim)?;
    assert_eq!(packed_rotation(&zero_games, 0)["bytes_hex"], "0080000080");
    assert_eq!(packed_rotation(&zero_games, 1)["words"], json!(vec![0x8000; 3]));
    assert_eq!(packed_rotation(&zero_compress_anim, 1)["words"], json!(vec![0x3fff; 3]));
    assert_ne!(packed_rotation(&zero_games, 2), packed_rotation(&zero_compress_anim, 2));
    for fixture in [&zero_games, &zero_compress_anim] {
        assert_eq!(packed_rotation(fixture, 3)["bytes_hex"], "fff77fff77");
    }

    let float_static = float_only("float-only-static", vec![-0.0; 2])?;
    let float_varying = float_only("float-only-varying", (0..7).map(|frame| 0.025 * frame as f32).collect())?;
    assert_eq!(float_static["output"]["blocks"][0]["floats"][0]["value_bits"], "80000000");
    assert_eq!(float_varying["output"]["blocks"][0]["floats"][0]["knots"]["degree"], 2);
    assert_eq!(float_varying["output"]["blocks"][1]["floats"][0]["knots"]["degree"], 1);

    let guarded = guard("guard-eligible", 4, true)?;
    let disabled = guard("guard-disabled", 4, false)?;
    let ineligible = guard("guard-ineligible", 3, true)?;
    assert_eq!(guarded["output"]["guard"], true);
    assert_eq!(disabled["output"]["guard"], false);
    assert_eq!(ineligible["output"]["guard"], false);
    let guarded_bytes = guarded["output"]["payload_hex"].as_str().unwrap();
    let unguarded_bytes = disabled["output"]["payload_hex"].as_str().unwrap();
    assert_eq!(guarded_bytes.strip_prefix(unguarded_bytes).unwrap(), "00".repeat(16));

    let active_eligible = active_guard("guard-active-eligible", true)?;
    let active_at_three = active_guard("guard-active-three-byte-gap", false)?;
    // Eight mask bytes, eight header bytes and 15 control bytes leave one byte of alignment.
    assert_eq!(active_eligible["output"]["guard"], true);
    assert_eq!(active_eligible["output"]["payload_hex"].as_str().unwrap().len() / 2, 80);
    // Eight mask bytes plus five control bytes leave exactly three bytes of alignment.
    assert_eq!(active_at_three["output"]["guard"], false);
    assert_eq!(active_at_three["output"]["payload_hex"].as_str().unwrap().len() / 2, 32);

    Ok(json!({
        "schema_version": 1,
        "cases": [games, compress_anim, zero_games, zero_compress_anim, float_static, float_varying,
            guarded, disabled, ineligible, active_eligible, active_at_three],
        "win32_threecomp40_bias_probe": win32_bias_probe(),
    }))
}
