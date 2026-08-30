using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

public sealed class NetworkDebugPayloadFormatter
{
    private static readonly string[] SensitiveNames =
        { "password", "passwd", "token", "secret", "credential", "authorization" };

    public string Format(object payload, int maxLength)
    {
        if (payload == null) return string.Empty;
        StringBuilder builder = new StringBuilder();
        AppendObject(builder, payload, 0);
        if (builder.Length <= maxLength) return builder.ToString();
        return builder.ToString(0, Math.Max(0, maxLength - 1)) + "…";
    }

    private static void AppendObject(StringBuilder builder, object value, int depth)
    {
        if (value == null) { builder.Append("null"); return; }
        Type type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is decimal)
        { builder.Append(value); return; }
        if (value is string text) { builder.Append('"').Append(text).Append('"'); return; }
        if (value is IEnumerable enumerable && !(value is string))
        {
            builder.Append('['); int count = 0;
            foreach (object item in enumerable)
            {
                if (count++ > 0) builder.Append(", ");
                if (count > 20) { builder.Append("…"); break; }
                AppendObject(builder, item, depth + 1);
            }
            builder.Append(']'); return;
        }
        if (depth >= 3) { builder.Append(type.Name); return; }

        builder.Append('{'); bool first = true;
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;
            if (!first) builder.Append(", "); first = false;
            builder.Append(property.Name).Append('=');
            if (IsSensitive(property.Name)) builder.Append("***");
            else
            {
                try { AppendObject(builder, property.GetValue(value), depth + 1); }
                catch { builder.Append("<읽기 실패>"); }
            }
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!first) builder.Append(", "); first = false;
            builder.Append(field.Name).Append('=');
            if (IsSensitive(field.Name)) builder.Append("***");
            else AppendObject(builder, field.GetValue(value), depth + 1);
        }
        builder.Append('}');
    }

    private static bool IsSensitive(string name)
    {
        string lowered = name.ToLowerInvariant();
        foreach (string candidate in SensitiveNames)
            if (lowered.Contains(candidate)) return true;
        return false;
    }
}
