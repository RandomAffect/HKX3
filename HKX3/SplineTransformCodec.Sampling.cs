using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    /// \brief Evaluates each stored channel at its own source knots, retaining both sides of shared block frames.
    public static SparseTransformClip Decode(hkaSplineCompressedAnimation animation) => Decode(Unpack(animation));

    private static SparseTransformClip Decode(SplineRecordSet records)
    {
        var layout = records.Layout;
        SparseTransformClip clip;
        try
        {
            clip = new SparseTransformClip(layout.TransformTrackCount, layout.FrameCount, layout.BlockCount,
                layout.MaxFramesPerBlock, BitConverter.UInt32BitsToSingle(layout.FrameDurationBits),
                BitConverter.UInt32BitsToSingle(layout.DurationBits));
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw new InvalidDataException("The spline animation has an invalid sampled frame grid or timing.", error);
        }

        for (int block = 0; block < records.Blocks.Length; block++)
        {
            var tracks = records.Blocks[block].TransformTracks;
            for (int track = 0; track < tracks.Length; track++)
            {
                var record = tracks[track];
                if (record.Translation is { } translation)
                    AtSourceFrames(translation.KnotVector, frame =>
                        clip[block, track, frame] = clip[block, track, frame] with
                        {
                            Translation = EvaluateScalar(translation, record.Encoding.TranslationQuantization, 0f, frame)
                        });

                if (record.Rotation is { } rotation)
                {
                    var quantization = record.Encoding.RotationQuantization;
                    var controls = DecodeRotationControls(rotation, quantization, $"Block {block}, track {track}, rotation");
                    AtSourceFrames(rotation.KnotVector, frame =>
                        clip[block, track, frame] = clip[block, track, frame] with
                        {
                            Rotation = EvaluateRotation(rotation.KnotVector, controls, frame)
                        });
                }

                if (record.Scale is { } scale)
                    AtSourceFrames(scale.KnotVector, frame =>
                        clip[block, track, frame] = clip[block, track, frame] with
                        {
                            Scale = EvaluateScalar(scale, record.Encoding.ScaleQuantization, 1f, frame)
                        });
            }
        }
        return clip;
    }

    /// \brief Samples every integer frame of a validated block-local transform track.
    /// \details Omitted components resolve to neutral values. A spline holds the nearest endpoint outside its domain.
    internal static TransformSample[] SampleDenseTransformTrack(SplineTransformTrackRecord record, int frameCount)
    {
        var (translationQuantization, rotationQuantization, scaleQuantization, _, _, _) = record.Encoding;
        var translation = record.Translation;
        var rotation = record.Rotation;
        var scale = record.Scale;
        Vector3 constantTranslation = translation is { KnotVector: null }
            ? EvaluateScalar(translation, translationQuantization, 0f, 0d) : Vector3.Zero;
        Vector3 constantScale = scale is { KnotVector: null }
            ? EvaluateScalar(scale, scaleQuantization, 1f, 0d) : Vector3.One;
        Quaternion[]? controls = rotation is null ? null : DecodeRotationControls(rotation, rotationQuantization, "Dense rotation track");
        Quaternion constantRotation = controls is null ? Quaternion.Identity : controls[0];

        var samples = new TransformSample[frameCount];
        for (int frame = 0; frame < samples.Length; frame++)
        {
            Vector3 position = translation?.KnotVector is { } translationKnots
                ? EvaluateScalar(translation, translationQuantization, 0f, ClampSplineFrame(translationKnots, frame))
                : constantTranslation;
            Quaternion orientation = rotation?.KnotVector is { } rotationKnots
                ? EvaluateRotation(rotationKnots, controls!, ClampSplineFrame(rotationKnots, frame))
                : constantRotation;
            Vector3 size = scale?.KnotVector is { } scaleKnots
                ? EvaluateScalar(scale, scaleQuantization, 1f, ClampSplineFrame(scaleKnots, frame))
                : constantScale;
            samples[frame] = new TransformSample(position, orientation, size);
        }
        return samples;
    }

    /// \brief Holds the nearest endpoint when densely sampling a partial knot domain.
    private static double ClampSplineFrame(SplineKnotVector? vector, double frame)
    {
        if (vector is null)
            return frame;
        var knots = vector.Knots;
        return Math.Clamp(frame, knots[vector.Degree], knots[knots.Length - vector.Degree - 1]);
    }

    private static void AtSourceFrames(SplineKnotVector? vector, Action<int> sample)
    {
        if (vector is null)
        {
            sample(0);
            return;
        }

        var knots = vector.Knots;
        int end = knots.Length - vector.Degree - 1;
        int previous = -1;
        for (int i = vector.Degree; i <= end; i++)
        {
            int frame = knots[i];
            if (frame != previous)
                sample(frame);
            previous = frame;
        }
    }

    /// \brief Evaluates a validated scalar channel at a block-local coordinate within its knot domain.
    internal static Vector3 EvaluateScalar(SplineScalarChannelRecord channel, ScalarQuantization quantization,
        float identity, double frame)
    {
        Span<double> weights = stackalloc double[4];
        int first = 0;
        int count = 0;
        if (channel.KnotVector is { } vector)
        {
            count = vector.Degree + 1;
            first = GetBasis(vector, frame, weights);
        }
        int maxCode = quantization == ScalarQuantization.BITS8 ? byte.MaxValue : ushort.MaxValue;
        return new Vector3(EvaluateAxis(channel.X, identity, maxCode, first, weights[..count]),
            EvaluateAxis(channel.Y, identity, maxCode, first, weights[..count]),
            EvaluateAxis(channel.Z, identity, maxCode, first, weights[..count]));
    }

    private static float EvaluateAxis(SplineScalarAxisRecord? axis, float identity, int maxCode, int first,
        ReadOnlySpan<double> weights)
    {
        if (axis is not SplineQuantizedAxis quantized)
            return axis is SplineConstantAxis constant ? BitConverter.UInt32BitsToSingle(constant.ValueBits) : identity;

        double min = BitConverter.UInt32BitsToSingle(quantized.MinBits);
        double max = BitConverter.UInt32BitsToSingle(quantized.MaxBits);
        double sum = 0;
        bool hasTerm = false;
        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] == 0)
                continue;
            ushort code = quantized.Codes[first + i];
            double value = code == 0 ? min : code == maxCode ? max : min + (max - min) * (code / (double)maxCode);
            double term = weights[i] * value;
            sum = hasTerm ? sum + term : term;
            hasTerm = true;
        }
        return (float)sum;
    }

    private static Quaternion[] DecodeRotationControls(SplineRotationRecord record, RotationQuantization quantization,
        string context, bool alignSigns = true)
    {
        int stride = GetRotationCodeSize(quantization, context);
        var controls = new Quaternion[record.Codes.Length / stride];
        for (int i = 0; i < controls.Length; i++)
            controls[i] = DecodeQuaternion(record.Codes.AsSpan(i * stride, stride), quantization);
        if (alignSigns)
            AlignRotationControls(controls);
        return controls;
    }

    private static void AlignRotationControls(Quaternion[] controls)
    {
        for (int i = 1; i < controls.Length; i++)
            if (Quaternion.Dot(controls[i - 1], controls[i]) < 0f)
                controls[i] = -controls[i];
    }

    /// \brief Evaluates a validated quaternion channel at a block-local coordinate within its knot domain.
    internal static Quaternion EvaluateRotation(SplineRotationRecord record, RotationQuantization quantization, double frame) =>
        EvaluateRotation(record.KnotVector, DecodeRotationControls(record, quantization, "Rotation"), frame);

    private static Quaternion EvaluateRotation(SplineKnotVector? vector, Quaternion[] controls, double frame)
    {
        if (vector is null)
            return controls[0];

        var (x, y, z, w) = BlendRotationControls(vector, controls, frame);
        return NormalizeQuaternion(x, y, z, w);
    }

    /// \brief Blends packed rotation controls without normalizing or changing their signs.
    private static (double X, double Y, double Z, double W) BlendRotationControls(SplineKnotVector vector,
        Quaternion[] controls, double frame)
    {
        Span<double> weights = stackalloc double[4];
        int first = GetBasis(vector, frame, weights);
        double x = 0, y = 0, z = 0, w = 0;
        for (int i = 0; i <= vector.Degree; i++)
        {
            if (weights[i] == 0)
                continue;
            var control = controls[first + i];
            double weight = weights[i];
            x += weight * control.X;
            y += weight * control.Y;
            z += weight * control.Z;
            w += weight * control.W;
        }
        return (x, y, z, w);
    }

    /// \brief Returns the first active control and writes the local Cox–de Boor basis weights.
    private static int GetBasis(SplineKnotVector vector, double frame, Span<double> weights)
    {
        var knots = vector.Knots;
        int low = vector.Degree;
        int high = knots.Length - vector.Degree - 1;
        if (!(frame >= knots[low] && frame <= knots[high]))
            throw new ArgumentOutOfRangeException(nameof(frame), "Frame is outside the spline domain.");

        // Interior knots select the right span. At the final knot find the span on its left.
        bool final = frame == knots[high];
        while (high - low > 1)
        {
            int middle = low + (high - low) / 2;
            if (knots[middle] > frame || (final && knots[middle] == frame))
                high = middle;
            else
                low = middle;
        }

        weights[0] = 1;
        for (int degree = 1; degree <= vector.Degree; degree++)
        {
            double saved = 0;
            for (int i = 0; i < degree; i++)
            {
                int right = knots[low + i + 1];
                int left = knots[low + i + 1 - degree];
                double term = right == left ? 0 : weights[i] / (right - left);
                weights[i] = saved + (right - frame) * term;
                saved = (frame - left) * term;
            }
            weights[degree] = saved;
        }
        return low - vector.Degree;
    }

    private const double ThreeComp40Step = 0.000345436;
    private const int ThreeComp40Midpoint = 2047;

    private static Quaternion DecodeQuaternion(ReadOnlySpan<byte> code, RotationQuantization quantization)
    {
        switch (quantization)
        {
            case RotationQuantization.POLAR32:
                uint polar = BinaryPrimitives.ReadUInt32LittleEndian(code);
                double radial = ((polar >> 18) & 0x3FF) / 1023.0;
                double w = 1 - radial * radial;
                uint angles = polar & 0x3FFFF;
                double phiIndex = Math.Floor(Math.Sqrt(angles));
                double phi = Math.PI / (2 * 511) * phiIndex;
                double theta = phiIndex == 0 ? 0 : Math.PI / 4 * (angles - phiIndex * phiIndex) / phiIndex;
                double magnitude = Math.Sqrt(Math.Max(0, 1 - w * w));
                return NormalizeQuaternion(
                    Math.CopySign(Math.Sin(phi) * Math.Cos(theta) * magnitude, (polar & (1u << 28)) == 0 ? 1 : -1),
                    Math.CopySign(Math.Sin(phi) * Math.Sin(theta) * magnitude, (polar & (1u << 29)) == 0 ? 1 : -1),
                    Math.CopySign(Math.Cos(phi) * magnitude, (polar & (1u << 30)) == 0 ? 1 : -1),
                    (polar & (1u << 31)) == 0 ? w : -w);

            case RotationQuantization.THREECOMP40:
                ulong packed = BinaryPrimitives.ReadUInt32LittleEndian(code) | ((ulong)code[4] << 32);
                return RestoreQuaternion((int)(packed >> 36) & 3, (packed & (1ul << 38)) != 0,
                    ((int)(packed & 0xFFF) - ThreeComp40Midpoint) * ThreeComp40Step,
                    ((int)((packed >> 12) & 0xFFF) - ThreeComp40Midpoint) * ThreeComp40Step,
                    ((int)((packed >> 24) & 0xFFF) - ThreeComp40Midpoint) * ThreeComp40Step);

            case RotationQuantization.THREECOMP48:
                const double step = 0.000043161;
                int a = BinaryPrimitives.ReadUInt16LittleEndian(code);
                int b = BinaryPrimitives.ReadUInt16LittleEndian(code[2..]);
                int c = BinaryPrimitives.ReadUInt16LittleEndian(code[4..]);
                return RestoreQuaternion((a >> 15) | ((b >> 14) & 2), (c & 0x8000) != 0,
                    ((a & 0x7FFF) - 16383) * step, ((b & 0x7FFF) - 16383) * step, ((c & 0x7FFF) - 16383) * step);

            case RotationQuantization.UNCOMPRESSED:
                return NormalizeQuaternion(BinaryPrimitives.ReadSingleLittleEndian(code),
                    BinaryPrimitives.ReadSingleLittleEndian(code[4..]), BinaryPrimitives.ReadSingleLittleEndian(code[8..]),
                    BinaryPrimitives.ReadSingleLittleEndian(code[12..]));

            default:
                throw new HKXUnsupportedFormatException($"Unsupported rotation quantization {quantization}.");
        }
    }

    private static Quaternion RestoreQuaternion(int omitted, bool negative, double a, double b, double c)
    {
        double value = Math.Sqrt(Math.Max(0, 1 - a * a - b * b - c * c));
        if (negative)
            value = -value;
        return omitted switch
        {
            0 => NormalizeQuaternion(value, a, b, c),
            1 => NormalizeQuaternion(a, value, b, c),
            2 => NormalizeQuaternion(a, b, value, c),
            _ => NormalizeQuaternion(a, b, c, value)
        };
    }

    private static Quaternion NormalizeQuaternion(double x, double y, double z, double w)
    {
        double length = Math.Sqrt(x * x + y * y + z * z + w * w);
        return length == 0 ? Quaternion.Identity
            : new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }
}
