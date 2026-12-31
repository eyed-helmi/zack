using System;

namespace Zack
{
    static class JsonTests
    {
        static string Edit(string text, Action<JsonDoc> edit)
        {
            var doc = new JsonDoc(text);
            edit(doc);
            return doc.Text;
        }

        [Test]
        public static void ReplacesOnlyTheValue()
        {
            string text = "{\n  // keep me\n  \"a\": 1, /* and me */\n  \"b\": [1, 2,],\n}\n";
            Check.Equal(text.Replace("\"a\": 1", "\"a\": 5"), Edit(text, d => d.Set("5", "a")));
        }

        [Test]
        public static void AddsBelowTheLastEntry()
        {
            Check.Equal("{\n  \"a\": 1,\n  \"b\": 2\n}", Edit("{\n  \"a\": 1\n}", d => d.Set("2", "b")));
        }

        [Test]
        public static void KeepsCommentNextToItsEntry()
        {
            Check.Equal("{\n  \"a\": 1, // one\n  \"b\": 2\n}", Edit("{\n  \"a\": 1 // one\n}", d => d.Set("2", "b")));
            Check.Equal("{\n  \"a\": 1, // one\n  \"b\": 2\n}", Edit("{\n  \"a\": 1, // one\n}", d => d.Set("2", "b")));
        }

        [Test]
        public static void AddsToSingleLineObject()
        {
            Check.Equal("{ \"a\": 1, \"b\": 2 }", Edit("{ \"a\": 1 }", d => d.Set("2", "b")));
        }

        [Test]
        public static void FillsEmptyObjectButKeepsComment()
        {
            Check.Equal("{\n    \"d\":\n    {\n        // hi\n        \"a\": 1\n    }\n}",
                Edit("{\n    \"d\":\n    {\n        // hi\n    }\n}", d => d.Set("1", "d", "a")));
        }

        [Test]
        public static void CreatesMissingParents()
        {
            Check.Equal("{\r\n    \"a\": {\r\n        \"b\": {\r\n            \"c\": true\r\n        }\r\n    }\r\n}",
                Edit("{}", d => d.Set("true", "a", "b", "c")));
        }

        [Test]
        public static void AdoptsTabsAndLineEndings()
        {
            Check.Equal("{\r\n\t\"a\": 1,\r\n\t\"b\": {\r\n\t\t\"c\": 2\r\n\t}\r\n}",
                Edit("{\r\n\t\"a\": 1\r\n}", d => d.Set("2", "b", "c")));
        }

        [Test]
        public static void RemovesFirstMiddleAndLast()
        {
            const string text = "{\n  \"a\": 1,\n  \"b\": 2,\n  \"c\": 3\n}";
            Check.Equal("{\n  \"b\": 2,\n  \"c\": 3\n}", Edit(text, d => d.Remove("a")));
            Check.Equal("{\n  \"a\": 1,\n  \"c\": 3\n}", Edit(text, d => d.Remove("b")));
            Check.Equal("{\n  \"a\": 1,\n  \"b\": 2\n}", Edit(text, d => d.Remove("c")));
        }

        [Test]
        public static void RemovesFromASingleLine()
        {
            Check.Equal("{ \"b\": 2 }", Edit("{ \"a\": 1, \"b\": 2 }", d => d.Remove("a")));
            Check.Equal("{ \"a\": 1 }", Edit("{ \"a\": 1, \"b\": 2 }", d => d.Remove("b")));
            Check.Equal("{ }", Edit("{ \"a\": 1 }", d => d.Remove("a")));
        }

        [Test]
        public static void RemovingNothingChangesNothing()
        {
            Check.Equal("{ \"a\": 1 }", Edit("{ \"a\": 1 }", d => d.Remove("x", "y")));
        }

        [Test]
        public static void AppendsToArrays()
        {
            Check.Equal("{\n  \"s\": [\n    1,\n    2\n  ]\n}", Edit("{\n  \"s\": [\n    1\n  ]\n}", d => d.Append("2", "s")));
            Check.Equal("{\n  \"s\": [\n    2\n  ]\n}", Edit("{\n  \"s\": []\n}", d => d.Append("2", "s")));
        }

        [Test]
        public static void ReadsEscapes()
        {
            Check.Equal("C:\\a \"b\" \u00e9", new JsonDoc("[\"C:\\\\a \\\"b\\\" \\u00e9\"]").Find(0).AsString());
            Check.Equal("[\"a\\\\b\\\"\"]", "[" + JsonDoc.Quote("a\\b\"") + "]");
        }

        [Test]
        public static void ReportsTheLineOfAMistake()
        {
            try
            {
                new JsonDoc("{\n  \"a\": 1\n  \"b\": 2\n}");
            }
            catch (FormatException e)
            {
                Check.Equal("Line 3: expected ',' or '}'", e.Message);
                return;
            }
            throw new Exception("should not parse");
        }

        [Test]
        public static void RejectsBrokenFiles()
        {
            foreach (string text in new[] { "", "{", "{\"a\"", "{\"a\": }", "{} x", "[\"a", "{\"a\": tru}", "[1 2]", "/*" })
                Check.Throws<FormatException>(() => new JsonDoc(text));
        }
    }
}
