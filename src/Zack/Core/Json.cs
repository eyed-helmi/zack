using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Zack
{
    enum JsonKind { Object, Array, String, Number, Literal }

    class JsonNode
    {
        public JsonKind Kind;
        public int Start;
        public int End;
        public string Key;
        public int KeyStart;
        public string Value;
        public List<JsonNode> Children = new List<JsonNode>();

        public int EntryStart
        {
            get { return Key == null ? Start : KeyStart; }
        }

        public JsonNode Child(object key)
        {
            if (key is int)
            {
                int index = (int)key;
                return Kind == JsonKind.Array && index < Children.Count ? Children[index] : null;
            }
            return Kind == JsonKind.Object ? Children.LastOrDefault(c => c.Key == (string)key) : null;
        }

        public string AsString()
        {
            return Kind == JsonKind.String ? Value : null;
        }

        public double? AsNumber()
        {
            double number;
            if (Kind == JsonKind.Number && double.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                return number;
            return null;
        }

        public bool? AsBool()
        {
            if (Kind != JsonKind.Literal || Value == "null") return null;
            return Value == "true";
        }
    }

    /// <summary>
    /// Edits JSON in place. Windows Terminal allows comments and trailing commas in
    /// settings.json, and people hand-edit that file, so everything we don't touch
    /// has to come out exactly as it went in.
    /// </summary>
    class JsonDoc
    {
        string unit;
        string newline;

        public string Text { get; private set; }
        public JsonNode Root { get; private set; }

        public JsonDoc(string text)
        {
            newline = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            unit = GuessIndent(text);
            Load(text);
        }

        public JsonNode Find(params object[] path)
        {
            JsonNode node = Root;
            foreach (object key in path)
            {
                if (node == null) return null;
                node = node.Child(key);
            }
            return node;
        }

        /// <summary>
        /// Sets the value at path and creates missing objects on the way.
        /// Multi-line values use \n and \t, both get adapted to the file's own style.
        /// </summary>
        public void Set(string json, params object[] path)
        {
            JsonNode node = Root;
            for (int i = 0; i < path.Length; i++)
            {
                JsonNode child = node.Child(path[i]);
                bool last = i == path.Length - 1;
                bool container = child != null && (child.Kind == JsonKind.Object || child.Kind == JsonKind.Array);

                if (child == null || (!last && !container))
                {
                    for (int j = path.Length - 1; j > i; j--)
                        json = "{\n\t" + Quote((string)path[j]) + ": " + json.Replace("\n", "\n\t") + "\n}";

                    if (child == null) Insert(node, (string)path[i], json);
                    else Replace(child, json);
                    return;
                }
                node = child;
            }
            Replace(node, json);
        }

        public void Append(string json, params object[] arrayPath)
        {
            JsonNode array = Find(arrayPath);
            if (array == null || array.Kind != JsonKind.Array)
                Set("[\n\t" + json.Replace("\n", "\n\t") + "\n]", arrayPath);
            else
                Insert(array, null, json);
        }

        public void Remove(params object[] path)
        {
            JsonNode child = Find(path);
            if (child == null || path.Length == 0) return;
            JsonNode parent = Find(path.Take(path.Length - 1).ToArray());

            int start = child.EntryStart;
            int end = child.End;
            int orphanComma = -1;

            int next = SkipTrivia(Text, end);
            if (Text[next] == ',')
            {
                end = next + 1;
            }
            else
            {
                int index = parent.Children.IndexOf(child);
                if (index > 0) orphanComma = SkipTrivia(Text, parent.Children[index - 1].End);
            }

            int lineStart = LineStart(start);
            int lineEnd = end;
            while (lineEnd < Text.Length && (Text[lineEnd] == ' ' || Text[lineEnd] == '\t' || Text[lineEnd] == '\r')) lineEnd++;

            if (IsBlank(lineStart, start) && lineEnd < Text.Length && Text[lineEnd] == '\n')
            {
                start = lineStart;
                end = lineEnd + 1;
            }
            else if (orphanComma < 0)
            {
                while (Text[end] == ' ') end++;
            }
            else if (IsBlank(orphanComma + 1, start))
            {
                start = orphanComma;
                orphanComma = -1;
            }

            string text = Text.Remove(start, end - start);
            if (orphanComma >= 0) text = text.Remove(orphanComma, 1);
            Load(text);
        }

        public static string Quote(string value)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        void Load(string text)
        {
            Root = new JsonParser(text).Parse();
            Text = text;
        }

        void Replace(JsonNode node, string json)
        {
            string value = Format(json, IndentOf(node.EntryStart));
            Load(Text.Substring(0, node.Start) + value + Text.Substring(node.End));
        }

        void Insert(JsonNode parent, string key, string json)
        {
            string entry = key == null ? json : Quote(key) + ": " + json;

            if (parent.Children.Count == 0)
            {
                int close = parent.End - 1;
                int end = close;
                while (char.IsWhiteSpace(Text[end - 1])) end--;

                string outer = IndentOf(parent.Start);
                string inner = outer + unit;
                Load(Text.Substring(0, end) + newline + inner + Format(entry, inner) + newline + outer + Text.Substring(close));
                return;
            }

            JsonNode last = parent.Children[parent.Children.Count - 1];
            string indent = IndentOf(last.EntryStart);

            if (!IsBlank(LineStart(last.EntryStart), last.EntryStart))
            {
                Load(Text.Insert(last.End, ", " + Format(entry, indent)));
                return;
            }

            int comma = SkipTrivia(Text, last.End);
            bool hasComma = Text[comma] == ',';
            int at = AfterLineComment(hasComma ? comma + 1 : last.End);

            string text = Text.Insert(at, newline + indent + Format(entry, indent));
            if (!hasComma) text = text.Insert(last.End, ",");
            Load(text);
        }

        string Format(string json, string indent)
        {
            return json.Replace("\t", unit).Replace("\n", newline + indent);
        }

        int LineStart(int position)
        {
            return position == 0 ? 0 : Text.LastIndexOf('\n', position - 1) + 1;
        }

        string IndentOf(int position)
        {
            int start = LineStart(position);
            int end = start;
            while (end < Text.Length && (Text[end] == ' ' || Text[end] == '\t')) end++;
            return Text.Substring(start, end - start);
        }

        bool IsBlank(int from, int to)
        {
            return string.IsNullOrWhiteSpace(Text.Substring(from, to - from));
        }

        // A comment behind the last entry belongs to that entry, so new ones go below it.
        int AfterLineComment(int position)
        {
            int p = position;
            while (p < Text.Length && (Text[p] == ' ' || Text[p] == '\t')) p++;
            if (string.CompareOrdinal(Text, p, "//", 0, 2) != 0) return position;
            while (p < Text.Length && Text[p] != '\n' && Text[p] != '\r') p++;
            return p;
        }

        internal static int SkipTrivia(string text, int p)
        {
            while (p < text.Length)
            {
                if (char.IsWhiteSpace(text[p]) || text[p] == '\uFEFF')
                {
                    p++;
                }
                else if (string.CompareOrdinal(text, p, "//", 0, 2) == 0)
                {
                    while (p < text.Length && text[p] != '\n') p++;
                }
                else if (string.CompareOrdinal(text, p, "/*", 0, 2) == 0)
                {
                    int end = text.IndexOf("*/", p + 2, StringComparison.Ordinal);
                    p = end < 0 ? text.Length : end + 2;
                }
                else
                {
                    break;
                }
            }
            return p;
        }

        static string GuessIndent(string text)
        {
            foreach (string line in text.Split('\n'))
            {
                string content = line.TrimStart(' ', '\t');
                if (content.Length < line.Length && content.StartsWith("\""))
                    return line.Substring(0, line.Length - content.Length);
            }
            return "    ";
        }
    }

    class JsonParser
    {
        readonly string text;
        int p;

        public JsonParser(string text)
        {
            this.text = text;
        }

        public JsonNode Parse()
        {
            JsonNode root = ReadValue();
            Skip();
            if (p < text.Length) throw Error("unexpected text after the end");
            return root;
        }

        void Skip()
        {
            p = JsonDoc.SkipTrivia(text, p);
        }

        char Peek()
        {
            Skip();
            if (p >= text.Length) throw Error("unexpected end of file");
            return text[p];
        }

        JsonNode ReadValue()
        {
            char c = Peek();
            if (c == '{') return ReadContainer(JsonKind.Object, '}');
            if (c == '[') return ReadContainer(JsonKind.Array, ']');

            var node = new JsonNode { Start = p };
            if (c == '"')
            {
                node.Kind = JsonKind.String;
                node.Value = ReadString();
            }
            else
            {
                while (p < text.Length && (char.IsLetterOrDigit(text[p]) || "+-.".IndexOf(text[p]) >= 0)) p++;
                node.Value = text.Substring(node.Start, p - node.Start);
                if (node.Value == "true" || node.Value == "false" || node.Value == "null") node.Kind = JsonKind.Literal;
                else node.Kind = JsonKind.Number;

                if (node.Kind == JsonKind.Number && node.AsNumber() == null)
                {
                    p = node.Start;
                    throw Error("unexpected value");
                }
            }
            node.End = p;
            return node;
        }

        JsonNode ReadContainer(JsonKind kind, char close)
        {
            var node = new JsonNode { Kind = kind, Start = p++ };
            while (Peek() != close)
            {
                int keyStart = p;
                string key = null;
                if (kind == JsonKind.Object)
                {
                    if (text[p] != '"') throw Error("expected a quoted name");
                    key = ReadString();
                    if (Peek() != ':') throw Error("expected ':'");
                    p++;
                }

                JsonNode child = ReadValue();
                child.Key = key;
                child.KeyStart = keyStart;
                node.Children.Add(child);

                if (Peek() == ',') p++;
                else if (text[p] != close) throw Error("expected ',' or '" + close + "'");
            }
            node.End = ++p;
            return node;
        }

        string ReadString()
        {
            var sb = new StringBuilder();
            p++;
            while (true)
            {
                if (p >= text.Length || text[p] == '\n') throw Error("text is missing its closing quote");
                char c = text[p++];
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }

                if (p >= text.Length) throw Error("unexpected end of file");
                c = text[p++];
                switch (c)
                {
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        int code;
                        if (p + 4 > text.Length || !int.TryParse(text.Substring(p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            throw Error("broken \\u escape");
                        sb.Append((char)code);
                        p += 4;
                        break;
                    default: sb.Append(c); break;
                }
            }
        }

        FormatException Error(string message)
        {
            int line = text.Take(Math.Min(p, text.Length)).Count(c => c == '\n') + 1;
            return new FormatException("Line " + line + ": " + message);
        }
    }
}
