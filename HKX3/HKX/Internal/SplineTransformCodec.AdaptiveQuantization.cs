// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from Kalmarv's havok-formats 0.10.0, src/spline_encode.rs, revision fa2697877d204b7680907bedcb7854db03389b65.

using System;
using System.Buffers.Binary;
using System.Numerics;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    private const int AdaptiveThreeComp48Center = 16_383;
    private const float GamesThreeComp40Scale = 2_894.895_2f;
    private const float GamesThreeComp48Scale = 23_169.06f;

    private static ushort QuantizeAdaptiveScalar(float minimum, float maximum, float value, ushort top,
        SplineCompressionFlavor flavor)
    {
        double code = flavor == SplineCompressionFlavor.Games
            ? (value - minimum) / (maximum - minimum) * top
            : ((double)value - minimum) / ((double)maximum - minimum) * top;
        return double.IsNaN(code) ? (ushort)0 : (ushort)Math.Clamp(code, 0d, top);
    }

    private static float AdaptiveRotationLengthSquared(Vector4 value) =>
        value.X * value.X + value.Y * value.Y + value.Z * value.Z + value.W * value.W;

    /// \brief Uses the selected squared-length arithmetic, then scales in binary32.
    private static Vector4 NormalizeAdaptiveRotation(Vector4 value, SplineCompressionFlavor flavor)
    {
        if (flavor == SplineCompressionFlavor.Games)
            return value * (1f / MathF.Sqrt(AdaptiveRotationLengthSquared(value)));

        float lengthSquared = (float)CompressionDot(value, value);
        return lengthSquared == 0f ? Vector4.Zero : value * (1f / MathF.Sqrt(lengthSquared));
    }

    /// \brief Selects the last largest-magnitude component for Games and the first for CompressAnim.
    private static int AdaptiveOmittedComponent(Vector4 value, SplineCompressionFlavor flavor)
    {
        int omitted = 0;
        if (flavor == SplineCompressionFlavor.Games)
        {
            float largest = float.NegativeInfinity;
            for (int lane = 0; lane < 4; lane++)
            {
                float magnitude = MathF.Abs(value[lane]);
                if (magnitude >= largest)
                {
                    largest = magnitude;
                    omitted = lane;
                }
            }
        }
        else
        {
            for (int lane = 1; lane < 4; lane++)
                if (MathF.Abs(value[lane]) > MathF.Abs(value[omitted]))
                    omitted = lane;
        }
        return omitted;
    }

    /// \brief Packs the normalized quaternion in the selected raw encoding.
    private static void PackAdaptiveQuaternion(Vector4 value, Span<byte> code, RotationQuantization quantization,
        SplineCompressionFlavor flavor)
    {
        if (quantization == RotationQuantization.UNCOMPRESSED)
        {
            for (int lane = 0; lane < 4; lane++)
                BinaryPrimitives.WriteSingleLittleEndian(code[(lane * sizeof(float))..], value[lane]);
            return;
        }

        bool threeComp40 = quantization == RotationQuantization.THREECOMP40;
        int center = threeComp40 ? ThreeComp40Midpoint : AdaptiveThreeComp48Center;
        float scale = flavor == SplineCompressionFlavor.Games
            ? (threeComp40 ? GamesThreeComp40Scale : GamesThreeComp48Scale)
            : (float)((double)MathF.Sqrt(2f) * center);
        int omitted = AdaptiveOmittedComponent(value, flavor);
        bool negative = value[omitted] < 0f;
        Span<short> words = stackalloc short[3];
        int word = 0;
        for (int lane = 0; lane < 4; lane++)
        {
            if (lane == omitted)
                continue;
            double scaled = flavor == SplineCompressionFlavor.Games ? value[lane] * scale : (double)value[lane] * scale;
            int whole = double.IsNaN(scaled) || scaled >= 2_147_483_648d || scaled < int.MinValue
                ? int.MinValue : (int)scaled;
            int shifted = unchecked(whole + center);
            words[word++] = (short)Math.Clamp(shifted, short.MinValue, short.MaxValue);
        }

        if (threeComp40)
        {
            // Arithmetic shifts preserve the sentinel bits used by Games for all-NaN controls.
            code[0] = unchecked((byte)words[0]);
            code[1] = unchecked((byte)((words[0] >> 8) | (words[1] << 4)));
            code[2] = unchecked((byte)(words[1] >> 4));
            code[3] = unchecked((byte)words[2]);
            code[4] = unchecked((byte)((omitted << 4) | (negative ? 0x40 : 0) | (words[2] >> 8)));
        }
        else
        {
            BinaryPrimitives.WriteUInt16LittleEndian(code, (ushort)(unchecked((ushort)words[0]) | ((omitted & 1) << 15)));
            BinaryPrimitives.WriteUInt16LittleEndian(code[2..], (ushort)(unchecked((ushort)words[1]) | ((omitted & 2) << 14)));
            BinaryPrimitives.WriteUInt16LittleEndian(code[4..], (ushort)(unchecked((ushort)words[2]) | (negative ? 0x8000 : 0)));
        }
    }
}
