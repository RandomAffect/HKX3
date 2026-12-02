using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace HKX3
{
    public static class FlagUtils
    {
        public static TValue ToEnumValue<TEnum, TValue>(this TEnum enumType) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            // Havok can store enum members in a narrower field than the backing enum type.
            return enumType.GetTypeCode() is TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64
                ? TValue.CreateTruncating(Convert.ToInt64(enumType, CultureInfo.InvariantCulture))
                : TValue.CreateTruncating(Convert.ToUInt64(enumType, CultureInfo.InvariantCulture));
        }

        public static TValue ToEnumValue<TEnum, TValue>(this string value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            string token = value.Trim();
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                if (TValue.TryParse(token.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hexadecimal))
                    return hexadecimal;
            }
            else
            {
                if (TValue.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    return number;

                if (Enum.TryParse(typeof(TEnum), token, out var parsed))
                {
                    bool numeric = char.IsAsciiDigit(token[0]) || token[0] is '+' or '-';
                    // Keep legacy decimal spellings of defined aliases, such as VariableType's all-bits-set value.
                    if (!numeric || Enum.IsDefined(typeof(TEnum), parsed))
                        return ((TEnum)parsed).ToEnumValue<TEnum, TValue>();
                }
            }

            throw new KeyNotFoundException($"'{value}' is not a valid {typeof(TEnum).Name} value for {typeof(TValue).Name}.");
        }

        public static TEnum ToEnum<TEnum, TValue>(this TValue value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            return (TEnum)Enum.ToObject(typeof(TEnum), ulong.CreateTruncating(value));
        }

        public static string ToEnumName<TEnum, TValue>(this TValue value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            var enumValue = value.ToEnum<TEnum, TValue>();
            if (enumValue.ToEnumValue<TEnum, TValue>() == value && Enum.GetName(typeof(TEnum), enumValue) is string name)
                return name;

            return value.ToString(null, CultureInfo.InvariantCulture);
        }

        public static string ToFlagString<TEnum, TValue>(this TValue value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            if (value == TValue.Zero)
                return value.ToEnumName<TEnum, TValue>();

            TValue remaining = value;
            var result = new List<string>();
            var enums = (TEnum[])Enum.GetValues(typeof(TEnum));
            for (var i = enums.Length - 1; i >= 0; i--)
            {
                TValue flag = enums[i].ToEnumValue<TEnum, TValue>();
                if (flag == TValue.Zero || (flag & remaining) != flag)
                    continue;

                result.Add(enums[i].ToString());
                remaining &= ~flag;
                if (remaining == TValue.Zero)
                    break;
            }
            if (remaining != TValue.Zero)
                result.Add(remaining.ToString(null, CultureInfo.InvariantCulture));

            return string.Join("|", result);
        }

        public static TValue ToFlagValue<TEnum, TValue>(this string value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            var splited = value.Split("|", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return splited.ToFlagValue<TEnum, TValue>();
        }

        public static TValue ToFlagValue<TEnum, TValue>(this IEnumerable<string> value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            var result = TValue.Zero;
            foreach (var item in value)
            {
                result |= item.ToEnumValue<TEnum, TValue>();
            }
            return result;
        }
    }
}
