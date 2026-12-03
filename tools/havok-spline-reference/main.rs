// SPDX-License-Identifier: GPL-3.0-or-later

use havok_formats::animation::{
    Animation, AnimationType, InterleavedData, QsTransform, SplineData, Tracks,
};
use havok_formats::spline::{
    EncodeParams, QuaternionData, RotationQuantization, ScalarData, SplineBlocks, TrackParams,
    VectorData, encode, encode_blocks,
};
use serde_json::{Value, json};

pub(crate) use havok_formats::{Error, Result};

mod snapshot;
mod parity;
include!("pinned_fitter.rs");

use spline_fit::{Curve, Point, approximate};

// The untouched upstream fitter uses this private crate function to construct errors.
fn invalid(offset: usize, detail: impl Into<String>) -> Error {
    Error::new(offset, detail)
}

const IDENTITY: QsTransform = QsTransform {
    translation: [0.0; 4],
    rotation: [0.0, 0.0, 0.0, 1.0],
    scale: [1.0, 1.0, 1.0, 0.0],
};

const CUBIC_CONTROLS: [f64; 4] = [0.0, 1.0 / 32.0, -1.0 / 128.0, 5.0 / 256.0];

fn linear(frame: usize) -> QsTransform {
    QsTransform {
        translation: [frame as f32 / 4.0, -1.0, 0.0, 0.0],
        ..IDENTITY
    }
}

fn cubic(frame: usize) -> QsTransform {
    let t = frame as f64 / 32.0;
    let s = 1.0 - t;
    let [a, b, c, d] = CUBIC_CONTROLS;
    let y = a * s.powi(3) + 3.0 * b * s * s * t + 3.0 * c * s * t * t + d * t.powi(3);
    let x = t / 8.0;
    QsTransform {
        translation: [0.0, y as f32, 0.0, 0.0],
        rotation: [x as f32, 0.0, 0.0, (1.0 - x * x).sqrt() as f32],
        scale: [(1.0 + t / 8.0) as f32, 0.75, 1.0, 0.0],
    }
}

fn capture(
    name: &str,
    duration: f32,
    track_names: &[&str],
    transforms: Vec<QsTransform>,
    block_capacity: u32,
) -> Result<Value> {
    let source = Animation {
        class: "hkaInterleavedUncompressedAnimation".into(),
        kind: AnimationType::Interleaved,
        duration,
        transform_tracks: track_names.len(),
        float_tracks: 0,
        extracted_motion: None,
        annotation_tracks: track_names.iter().map(|name| (*name).into()).collect(),
        tracks: Tracks::Interleaved(InterleavedData {
            transforms,
            floats: Vec::new(),
        }),
    };
    let mut options = EncodeParams::compress_anim(
        RotationQuantization::ThreeComp48,
        0.001,
        source.transform_tracks,
        source.float_tracks,
    );
    options.max_frames_per_block = block_capacity;

    let encoded = encode(&source, &options)?;
    let (stored, frames) = encode_blocks(&source, &options)?;
    assert_eq!(SplineBlocks::read(&encoded)?, stored, "{name}: packed readback");
    let Tracks::Spline(header) = &encoded.tracks else {
        unreachable!()
    };
    let written = stored.write()?;
    assert_eq!(written.data, header.data);
    assert_eq!(written.block_offsets, header.block_offsets);
    assert_eq!(written.float_block_offsets, header.float_block_offsets);
    assert_eq!(written.mask_and_quantization_size, header.mask_and_quantization_size);

    let fits = capture_fits(&source, &options, &stored, frames)?;
    check_case(name, header, &stored, &fits);

    Ok(json!({
        "name": name,
        "input": snapshot::input(&source, &options),
        "fits": fits,
        "output": snapshot::output(&encoded, &stored),
    }))
}

/// Fit the same varying channels separately on the fixture's exact dyadic time grid.
/// Compare against packed records from the public encoder before retaining these fits.
fn capture_fits(
    source: &Animation,
    options: &EncodeParams,
    stored: &SplineBlocks,
    frames: usize,
) -> Result<Vec<Value>> {
    let Tracks::Interleaved(input) = &source.tracks else {
        unreachable!()
    };
    let interval = f64::from(source.duration) / (frames - 1) as f64;
    assert_eq!(f64::from(interval as f32), interval, "fixture tick must be exact");
    let stride = options.max_frames_per_block as usize - 1;
    let mut fits = Vec::new();
    for (block_index, block) in stored.blocks.iter().enumerate() {
        let first = block_index * stride;
        let last = (first + stride).min(frames - 1);
        let times: Vec<_> = (0..=last - first)
            .map(|i| {
                let time = i as f64 * interval;
                assert_eq!(f64::from(time as f32), time, "fixture time must be exact");
                time as f32
            })
            .collect();
        let mut tracks = Vec::new();
        for (track_index, track) in block.tracks.iter().enumerate() {
            let params = &options.transform[track_index];
            let samples: Vec<_> = (first..=last)
                .map(|frame| input.transforms[frame * source.transform_tracks + track_index])
                .collect();
            tracks.push(json!({
                "translation": vector_fit(
                    &track.position, &samples, |q| q.translation,
                    params.translation_degree, params.translation_tolerance, &times,
                )?,
                "rotation": rotation_fit(&track.rotation.value, &samples, params, &times)?,
                "scale": vector_fit(
                    &track.scale, &samples, |q| q.scale,
                    params.scale_degree, params.scale_tolerance, &times,
                )?,
            }));
        }
        fits.push(json!({
            "first_frame": first,
            "sample_time_bits": times.into_iter().map(snapshot::bits).collect::<Vec<_>>(),
            "tracks": tracks,
        }));
    }
    Ok(fits)
}

fn vector_fit(
    vector: &VectorData,
    samples: &[QsTransform],
    lanes: impl Fn(&QsTransform) -> Point,
    degree: u8,
    tolerance: f32,
    times: &[f32],
) -> Result<Value> {
    let Some(knots) = &vector.knots else {
        return Ok(Value::Null);
    };
    let points: Vec<_> = samples.iter()
        .map(|sample| {
            let [x, y, z, _] = lanes(sample);
            [x, y, z, 0.0]
        })
        .collect();
    let attempts = fit(&points, times, degree, tolerance, knots)?;
    let curve = attempts.last().unwrap();
    for (lane, component) in vector.components.iter().enumerate() {
        if let ScalarData::Spline { min, max, values } = component {
            assert_eq!(curve.points.len(), values.len());
            let low = curve.points.iter().map(|point| point[lane]).reduce(f32::min).unwrap();
            let high = curve.points.iter().map(|point| point[lane]).reduce(f32::max).unwrap();
            assert_eq!((low.to_bits(), high.to_bits()), (min.to_bits(), max.to_bits()));
        }
    }
    Ok(snapshot_fits(&attempts))
}

fn rotation_fit(
    rotation: &QuaternionData,
    samples: &[QsTransform],
    params: &TrackParams,
    times: &[f32],
) -> Result<Value> {
    let QuaternionData::Spline { knots, points } = rotation else {
        return Ok(Value::Null);
    };
    let samples: Vec<_> = samples.iter().map(|sample| sample.rotation).collect();
    let attempts = fit(&samples, times, params.rotation_degree, params.rotation_tolerance, knots)?;
    assert_eq!(attempts.last().unwrap().points.len(), points.len());
    Ok(snapshot_fits(&attempts))
}

fn fit(
    points: &[Point],
    times: &[f32],
    degree: u8,
    tolerance: f32,
    packed: &havok_formats::spline::Knots,
) -> Result<Vec<Curve>> {
    let requested = approximate(times, points, usize::from(degree), tolerance)?;
    let mut attempts = vec![requested];
    if attempts[0].points.len() > points.len() {
        attempts.push(approximate(times, points, 1, tolerance)?);
    }
    let selected = attempts.last().unwrap();
    assert_eq!(selected.degree, usize::from(packed.degree));
    // Every fitted knot is a supplied time on these exactly representable grids.
    let frames: Vec<_> = selected.knots.iter()
        .map(|knot| times.iter().position(|time| time == knot).unwrap() as u8)
        .collect();
    assert_eq!(frames, packed.values);
    Ok(attempts)
}

fn snapshot_fits(attempts: &[Curve]) -> Value {
    let fits = attempts.iter()
        .map(|curve| json!({
            "degree": curve.degree,
            "knot_bits": curve.knots.iter().copied().map(snapshot::bits).collect::<Vec<_>>(),
            "control_bits": curve.points.iter().map(|p| p.map(snapshot::bits)).collect::<Vec<_>>(),
        }))
        .collect();
    Value::Array(fits)
}

fn check_case(name: &str, header: &SplineData, stored: &SplineBlocks, fits: &[Value]) {
    let first = &stored.blocks[0].tracks[0];
    match name {
        "linear-tail" => {
            assert_eq!(stored.blocks.len(), 2);
            assert_eq!(header.frame_duration.to_bits(), 0.125_f32.to_bits());
            assert_eq!(header.block_duration.to_bits(), 0.875_f32.to_bits());
            assert_eq!(header.block_offsets, [0, 48]);
            assert_eq!(header.float_block_offsets, [36, 28]);
            assert_eq!(header.data.len(), 80);
            let tail = &stored.blocks[1].tracks[0].position;
            assert_eq!((first.position.flags, tail.flags), (0x12, 0x12));
            let knots = first.position.knots.as_ref().unwrap();
            assert_eq!(knots.degree, 3);
            assert_eq!(knots.values, [0, 0, 0, 0, 7, 7, 7, 7]);
            let knots = tail.knots.as_ref().unwrap();
            assert_eq!(knots.degree, 1);
            assert_eq!(knots.values, [0, 0, 1, 1]);
            assert_eq!(fits[1]["first_frame"], 7);
            assert_eq!(fits[1]["tracks"][0]["translation"][0]["degree"], 3);
            let ScalarData::Spline { min, max, values } = &tail.components[0] else {
                panic!("tail spline")
            };
            assert_eq!((*min, *max, values.as_slice()), (1.75, 2.0, &[0, u16::MAX][..]));
        }
        "gentle-cubic" => {
            let knots = first.position.knots.as_ref().unwrap();
            assert_eq!((first.position.flags, knots.degree), (0x20, 3));
            assert_eq!(knots.values, [0, 0, 0, 0, 32, 32, 32, 32]);
            let ScalarData::Spline { min, max, values } = &first.position.components[1] else {
                panic!("cubic spline")
            };
            assert_eq!(values.len(), CUBIC_CONTROLS.len());
            for (code, expected) in values.iter().zip(CUBIC_CONTROLS) {
                let decoded = f64::from(*min)
                    + (f64::from(*max) - f64::from(*min)) * f64::from(*code) / 65535.0;
                assert!((decoded - expected).abs() < 1e-5, "cubic control: {decoded} vs {expected}");
            }
            assert!(matches!(&first.rotation.value, QuaternionData::Spline { .. }));
            assert_eq!(first.scale.flags, 0x12);
        }
        "statics" => {
            use havok_formats::spline::PackedQuaternion::ThreeComp48;
            assert!(matches!(&first.rotation.value, QuaternionData::Absent));
            assert_eq!(first.position.flags, 0);
            let second = &stored.blocks[0].tracks[1];
            assert_eq!((second.position.flags, second.scale.flags), (0x04, 0x01));
            assert_eq!(
                second.rotation.value,
                QuaternionData::Static(ThreeComp48([0x6d3f, 0x6d3f, 0xed3f])),
            );
        }
        _ => unreachable!(),
    }
}

fn main() -> std::result::Result<(), Box<dyn std::error::Error>> {
    if std::env::args().nth(1).as_deref() == Some("--parity") {
        println!("{}", parity::capture()?);
        return Ok(());
    }

    let statics = QsTransform {
        translation: [-0.0, 0.0, 0.5, -7.0],
        rotation: [-0.5, 0.5, 0.5, 0.5],
        scale: [1.25, 1.0, 1.0, 7.0],
    };
    let cases = [
        capture("linear-tail", 1.0, &["linear"], (0..9).map(linear).collect(), 8)?,
        capture("gentle-cubic", 1.0, &["cubic"], (0..33).map(cubic).collect(), 256)?,
        capture(
            "statics", 0.25, &["default", "static"],
            vec![IDENTITY, statics, IDENTITY, statics], 256,
        )?,
    ];
    println!("{}", json!({"schema_version": 1, "cases": cases}));
    Ok(())
}
