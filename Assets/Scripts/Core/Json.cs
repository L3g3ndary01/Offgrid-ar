using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Offgrid.Core
{
    /// <summary>
    /// Small dependency-free JSON reader/writer. It maps the public fields of the save model
    /// so persistence works the same in Unity (Mono/IL2CPP) and in plain .NET tests.
    /// Supported types: primitives, string, enums (as names), List&lt;T&gt; and plain classes with a
    /// parameterless constructor. Dictionaries are not supported by the mapper.
    /// </summary>
    public static class Json
    {
        // ---------------------------------------------------------------- writing

        public static string Serialize(object value)
        {
            var sb = new StringBuilder(256);
            WriteValue(sb, value);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null) { sb.Append("null"); return; }

            if (value is string s) { WriteString(sb, s); return; }
            if (value is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (value is Enum) { WriteString(sb, value.ToString()); return; }

            Type type = value.GetType();
            if (value is sbyte || value is byte || value is short || value is ushort || value is int || value is uint || value is long || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            if (value is float f)
            {
                if (float.IsNaN(f) || float.IsInfinity(f)) { sb.Append("0"); return; }
                sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("0"); return; }
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (value is decimal m) { sb.Append(m.ToString(CultureInfo.InvariantCulture)); return; }
            if (value is char c) { WriteString(sb, c.ToString()); return; }

            if (value is IDictionary dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry entry in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture));
                    sb.Append(':');
                    WriteValue(sb, entry.Value);
                }
                sb.Append('}');
                return;
            }

            if (value is IEnumerable enumerable)
            {
                sb.Append('[');
                bool first = true;
                foreach (object item in enumerable)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteValue(sb, item);
                }
                sb.Append(']');
                return;
            }

            sb.Append('{');
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            bool firstField = true;
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.IsStatic) continue;
                object fieldValue = field.GetValue(value);
                if (fieldValue == null) continue;
                if (!firstField) sb.Append(',');
                firstField = false;
                WriteString(sb, field.Name);
                sb.Append(':');
                WriteValue(sb, fieldValue);
            }
            sb.Append('}');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20 || ch > 0x7E)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------------------------------------------------------------- parsing

        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("JSON is null.");
            int index = 0;
            object result = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            if (index < json.Length) throw new FormatException("Unexpected trailing data at position " + index + ".");
            return result;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r' || s[i] == '\uFEFF')) i++;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end of JSON.");
            char ch = s[i];
            switch (ch)
            {
                case '{': return ParseObject(s, ref i);
                case '[': return ParseArray(s, ref i);
                case '"': return ParseString(s, ref i);
                case 't':
                    Expect(s, ref i, "true");
                    return true;
                case 'f':
                    Expect(s, ref i, "false");
                    return false;
                case 'n':
                    Expect(s, ref i, "null");
                    return null;
                default:
                    if (ch == '-' || (ch >= '0' && ch <= '9')) return ParseNumber(s, ref i);
                    throw new FormatException("Unexpected character '" + ch + "' at position " + i + ".");
            }
        }

        private static void Expect(string s, ref int i, string literal)
        {
            if (i + literal.Length > s.Length || string.CompareOrdinal(s, i, literal, 0, literal.Length) != 0)
                throw new FormatException("Expected '" + literal + "' at position " + i + ".");
            i += literal.Length;
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var result = new Dictionary<string, object>();
            i++; // {
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return result; }
            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new FormatException("Expected property name at position " + i + ".");
                string key = ParseString(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("Expected ':' at position " + i + ".");
                i++;
                result[key] = ParseValue(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length) throw new FormatException("Unterminated object.");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return result; }
                throw new FormatException("Expected ',' or '}' at position " + i + ".");
            }
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            var result = new List<object>();
            i++; // [
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return result; }
            while (true)
            {
                result.Add(ParseValue(s, ref i));
                SkipWhitespace(s, ref i);
                if (i >= s.Length) throw new FormatException("Unterminated array.");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return result; }
                throw new FormatException("Expected ',' or ']' at position " + i + ".");
            }
        }

        private static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (true)
            {
                if (i >= s.Length) throw new FormatException("Unterminated string.");
                char ch = s[i++];
                if (ch == '"') return sb.ToString();
                if (ch != '\\') { sb.Append(ch); continue; }
                if (i >= s.Length) throw new FormatException("Unterminated escape.");
                char esc = s[i++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("Bad unicode escape.");
                        sb.Append((char)ushort.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("Bad escape '\\" + esc + "'.");
                }
            }
        }

        private static double ParseNumber(string s, ref int i)
        {
            int start = i;
            if (s[i] == '-') i++;
            while (i < s.Length && ((s[i] >= '0' && s[i] <= '9') || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            double value;
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new FormatException("Bad number at position " + start + ".");
            return value;
        }

        // ---------------------------------------------------------------- mapping

        public static string ToJson<T>(T value)
        {
            return Serialize(value);
        }

        public static T FromJson<T>(string json) where T : new()
        {
            object node = Parse(json);
            object mapped = FromNode(node, typeof(T));
            if (mapped == null) return default(T);
            return (T)mapped;
        }

        public static bool TryFromJson<T>(string json, out T value, out string error) where T : new()
        {
            try
            {
                value = FromJson<T>(json);
                error = null;
                return value != null;
            }
            catch (Exception ex)
            {
                value = default(T);
                error = ex.Message;
                return false;
            }
        }

        private static object FromNode(object node, Type targetType)
        {
            if (node == null) return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;

            if (targetType == typeof(string)) return Convert.ToString(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(bool)) return node is bool ? (bool)node : Convert.ToBoolean(node, CultureInfo.InvariantCulture);

            if (targetType.IsEnum)
            {
                if (node is string enumName)
                {
                    try { return Enum.Parse(targetType, enumName, true); }
                    catch { return Activator.CreateInstance(targetType); }
                }
                object numeric = Convert.ChangeType(node, Enum.GetUnderlyingType(targetType), CultureInfo.InvariantCulture);
                return Enum.ToObject(targetType, numeric);
            }

            if (targetType == typeof(int)) return Convert.ToInt32(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(long)) return Convert.ToInt64(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(float)) return Convert.ToSingle(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(double)) return Convert.ToDouble(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(decimal)) return Convert.ToDecimal(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(short)) return Convert.ToInt16(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(byte)) return Convert.ToByte(node, CultureInfo.InvariantCulture);
            if (targetType == typeof(uint)) return Convert.ToUInt32(node, CultureInfo.InvariantCulture);

            if (targetType.IsArray)
            {
                Type elementType = targetType.GetElementType();
                var source = node as List<object>;
                if (source == null) return Array.CreateInstance(elementType, 0);
                Array array = Array.CreateInstance(elementType, source.Count);
                for (int i = 0; i < source.Count; i++) array.SetValue(FromNode(source[i], elementType), i);
                return array;
            }

            if (targetType.IsGenericType && targetType.GetGenericTypeDefinition() == typeof(List<>))
            {
                Type elementType = targetType.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(targetType);
                var source = node as List<object>;
                if (source != null)
                {
                    for (int i = 0; i < source.Count; i++) list.Add(FromNode(source[i], elementType));
                }
                return list;
            }

            // Plain class: map public instance fields by name.
            var obj = Activator.CreateInstance(targetType);
            var dict = node as Dictionary<string, object>;
            if (dict == null) return obj;
            FieldInfo[] fields = targetType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.IsInitOnly || field.IsLiteral) continue;
                object raw;
                if (!dict.TryGetValue(field.Name, out raw)) continue;
                try
                {
                    field.SetValue(obj, FromNode(raw, field.FieldType));
                }
                catch (Exception)
                {
                    // Keep the field's default value if one value is malformed.
                }
            }
            return obj;
        }
    }
}
