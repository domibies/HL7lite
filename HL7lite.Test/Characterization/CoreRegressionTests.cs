using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Xunit;

namespace HL7lite.Test.Characterization
{
    /// <summary>
    /// Regression tests for defects of the legacy API fixed in 2.0, plus behaviours that are
    /// pinned on purpose because changing them would alter 1.x results.
    /// </summary>
    public class CoreRegressionTests
    {
        private const string Header = "MSH|^~\\&|A|B|C|D|20240101||ADT^A01|ID1|P|2.5\r";

        private static Message Parse(string body, bool serializeCheck = true)
        {
            var message = new Message(Header + body);
            message.ParseMessage(serializeCheck);
            return message;
        }

        private static string SecondSegment(Message message) => message.SerializeMessage(false).Split('\r')[1];

        private static T WithCulture<T>(string name, Func<T> action)
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(name);
                return action();
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }

        // --- Escape sequences ---------------------------------------------------------------

        [Theory]
        [InlineData("abc\\", "abc\\")]                       // lone trailing escape character
        [InlineData("a\\bc", "a\\bc")]                       // unterminated escape
        [InlineData("a\\X0D0A\\b", "a\r\nb")]                // hex data, one character per byte
        [InlineData("a\\X41\\b", "aAb")]
        [InlineData("a\\Xzz\\b", "a\\Xzz\\b")]               // invalid hex is kept verbatim
        [InlineData("a\\X123\\b", "a\\X123\\b")]             // odd number of hex digits
        [InlineData("a\\.sp\\b\\Zabc\\c", "a\\.sp\\b\\Zabc\\c")] // formatting and local sequences
        [InlineData("a\\C2842\\b", "a\\C2842\\b")]
        public void Decode_NonStandardEscapes(string encoded, string expected)
        {
            Assert.Equal(expected, new HL7Encoding().Decode(encoded));
        }

        [Theory]
        [InlineData("a|b", "a\\F\\b")]
        [InlineData("a^b", "a\\S\\b")]
        [InlineData("a~b", "a\\R\\b")]
        [InlineData("a\\b", "a\\E\\b")]
        [InlineData("a&b", "a\\T\\b")]
        [InlineData("a\rb", "a\\X0D\\b")]
        [InlineData("a\nb", "a\\X0A\\b")]
        public void Encode_Decode_StandardEscapes_RoundTrip(string plain, string encoded)
        {
            var encoding = new HL7Encoding();

            Assert.Equal(encoded, encoding.Encode(plain));
            Assert.Equal(plain, encoding.Decode(encoded));
        }

        [Theory]
        [InlineData("NTE|1||abc\\")]                 // field ending in the escape character
        [InlineData("NTE|1||line1\\.sp\\line2")]     // formatting command
        [InlineData("NTE|1||a\\X0D0A\\b")]           // multi-byte hex
        [InlineData("NTE|1||a\\X41\\b")]             // hex for a printable character
        [InlineData("NTE|1||a\\Zlocal\\b^c\\Xzz\\d&e\\")]
        public void Parse_NonStandardEscapes_RoundTripUnchanged(string segment)
        {
            var message = Parse(segment + "\r");

            Assert.Equal(segment, SecondSegment(message));
        }

        [Fact]
        public void Parse_UnknownEscapeSequence_ValueKeepsSequence()
        {
            var message = Parse("NTE|1||line1\\.sp\\line2\r");

            Assert.Equal("line1\\.sp\\line2", message.GetValue("NTE.3"));
        }

        [Fact]
        public void SetValue_AfterParse_SerializesNewValueEncoded()
        {
            var message = Parse("NTE|1||line1\\.sp\\line2\r");

            message.SetValue("NTE.3", "C:\\temp");

            Assert.Equal("NTE|1||C:\\E\\temp", SecondSegment(message));
        }

        [Fact]
        public void DeepCopy_KeepsNonStandardEscapes()
        {
            var message = Parse("NTE|1||line1\\.sp\\line2\r");

            var copy = message.DefaultSegment("NTE").DeepCopy();

            Assert.Equal("NTE|1||line1\\.sp\\line2", copy.SerializeValue());
        }

        // Pinned on purpose: literal "<B>" text is written as the highlight escape. Changing this
        // would alter 1.x wire output.
        [Fact]
        public void SetValue_LiteralHighlightMarkup_IsEncodedAsHighlightEscape()
        {
            var message = Parse("NTE|1||x\r");

            message.SetValue("NTE.3", "if a<B> then");

            Assert.Equal("NTE|1||if a\\H\\ then", SecondSegment(message));
        }

        // --- Dates ----------------------------------------------------------------------------

        [Theory]
        [InlineData("20240101120000-0530", -5, -30)]
        [InlineData("20240101120000+0530", 5, 30)]
        [InlineData("20240101120000-0500", -5, 0)]
        [InlineData("20240101120000", 0, 0)]
        public void ParseDateTime_Offset(string text, int hours, int minutes)
        {
            MessageHelper.ParseDateTime(text, out TimeSpan offset);

            Assert.Equal(new TimeSpan(hours, minutes, 0), offset);
        }

        // Pinned on purpose: only years 1900-2099 are accepted.
        [Fact]
        public void ParseDateTime_YearBefore1900_ReturnsNull()
        {
            Assert.Null(MessageHelper.ParseDateTime("18500101"));
        }

        [Fact]
        public void ParseDateTime_Null_ReturnsNullOrThrowsOnRequest()
        {
            Assert.Null(MessageHelper.ParseDateTime(null));
            Assert.Throws<FormatException>(() => MessageHelper.ParseDateTime(null, true));
        }

        [Theory]
        [InlineData("th-TH")]
        [InlineData("ar-SA")]
        [InlineData("tr-TR")]
        public void LongDateWithFractionOfSecond_IgnoresCurrentCulture(string culture)
        {
            var formatted = WithCulture(culture, () => MessageHelper.LongDateWithFractionOfSecond(new DateTime(2026, 11, 29, 10, 0, 0)));

            Assert.Equal("20261129100000", formatted);
        }

        [Fact]
        public void AddSegmentMSH_ThaiCulture_WritesGregorianTimestamp()
        {
            var year = WithCulture("th-TH", () =>
            {
                var message = new Message();
                message.AddSegmentMSH("A", "B", "C", "D", null, "ADT^A01", "1", "P", "2.5");
                return message.GetValue("MSH.7").Substring(0, 4);
            });

            Assert.InRange(int.Parse(year, CultureInfo.InvariantCulture), 2000, 2200);
        }

        // --- Injection ------------------------------------------------------------------------

        [Fact]
        public void GetNACK_ErrorMessageWithDelimiters_IsEncoded()
        {
            var nack = Parse("PID|1\r").GetNACK("AE", "oops|x\rZZZ|injected");

            var segments = nack.SerializeMessage(false).Split(new[] { '\r' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(2, segments.Length);
            Assert.Equal("MSA|AE|ID1|oops\\F\\x\\X0D\\ZZZ\\F\\injected", segments[1]);
            Assert.Equal("oops|x\rZZZ|injected", nack.GetValue("MSA.3"));
        }

        [Theory]
        [InlineData("A|X")]
        [InlineData("A\rZZZ|1")]
        [InlineData("A\nB")]
        public void AddSegmentMSH_ValueWithSeparatorOrLineBreak_IsRejected(string sendingApplication)
        {
            var message = new Message();

            var ex = Assert.Throws<HL7Exception>(() => message.AddSegmentMSH(sendingApplication, "B", "C", "D", null, "ADT^A01", "1", "P", "2.5"));

            Assert.Equal(HL7Exception.INVALID_REQUEST, ex.ErrorCode);
            Assert.Empty(message.Segments());
        }

        // --- Limits ---------------------------------------------------------------------------

        [Theory]
        [InlineData("PID.99999999999")]
        [InlineData("PID.10001")]
        [InlineData("PID.3(10001)")]
        [InlineData("PID.0")]
        public void PutValue_FieldIndexOutOfRange_ThrowsHL7Exception(string path)
        {
            var message = Parse("PID|1||123\r");

            Assert.Throws<HL7Exception>(() => message.PutValue(path, "x"));
            Assert.Equal("PID|1||123", SecondSegment(message));
        }

        [Fact]
        public void PutValue_FieldIndexAtLimit_CreatesFields()
        {
            var message = Parse("PID|1||123\r");

            message.PutValue("PID.10000", "x");

            Assert.Equal(10000, message.DefaultSegment("PID").GetAllFields().Count);
        }

        [Fact]
        public void EnsureRepetition_AboveLimit_ThrowsHL7Exception()
        {
            var field = Parse("PID|1||123\r").DefaultSegment("PID").Fields(3);

            Assert.Throws<HL7Exception>(() => field.EnsureRepetition(10001));
            Assert.False(field.HasRepetitions);
        }

        [Fact]
        public void Parse_MoreThanShortMaxSegments_KeepsOrder()
        {
            var text = new StringBuilder(Header);
            for (int i = 0; i < 40000; i++)
                text.Append("NTE|").Append(i.ToString(CultureInfo.InvariantCulture)).Append('\r');
            var message = new Message(text.ToString());

            message.ParseMessage();

            var segments = message.Segments();
            Assert.Equal(40001, segments.Count);
            Assert.Equal("39999", segments[40000].Fields(1).Value);
            Assert.Equal(short.MaxValue, message.SegmentCount);
        }

        [Fact]
        public void AddNewSegment_AfterRemove_IsLast()
        {
            var message = Parse("PID|1\rNTE|1\rNTE|2\r");
            message.RemoveSegment("PID");

            message.AddNewSegment(new Segment("PID", message.Encoding));

            var segments = message.Segments();
            Assert.Equal("PID", segments[segments.Count - 1].Name);
            Assert.Equal(4, message.SegmentCount);
        }

        [Fact]
        public void ExtractMessages_ReturnsFramedMessages()
        {
            var messages = MessageHelper.ExtractMessages("junk\x0BMSH|1\rPID|1\r\x1C\x0D\x0BMSH|2\r\x1C\x0Dtrailing\x0Bunterminated");

            Assert.Equal(new[] { "MSH|1\rPID|1\r", "MSH|2\r" }, messages);
        }

        [Fact]
        public void ExtractMessages_ManyStartBytesWithoutTerminator_IsLinear()
        {
            var input = new string('\x0B', 200000);
            var watch = Stopwatch.StartNew();

            var messages = MessageHelper.ExtractMessages(input);

            Assert.Empty(messages);
            Assert.True(watch.ElapsedMilliseconds < 2000, "took " + watch.ElapsedMilliseconds + " ms");
        }

        // --- Robustness -----------------------------------------------------------------------

        [Fact]
        public void Field_DefaultConstructor_UsesDefaultEncoding()
        {
            var field = new Field();

            Assert.Equal(string.Empty, field.Value);
            Assert.Equal('|', field.Encoding.FieldDelimiter);
        }

        [Fact]
        public void Message_WithoutContent_GetHashCodeIsZero()
        {
            Assert.Equal(0, new Message().GetHashCode());
        }

        [Fact]
        public void Parse_LeadingByteOrderMark_IsIgnored()
        {
            var message = new Message("\uFEFF" + Header);

            message.ParseMessage();

            Assert.Equal("ID1", message.MessageControlID);
        }

        [Fact]
        public void Parse_InvalidSegment_ExceptionMessageHasNoMessageContent()
        {
            var ex = Assert.Throws<HL7Exception>(() => Parse("pid|1||SYNTHETIC-ID-123\r"));

            Assert.DoesNotContain("SYNTHETIC-ID-123", ex.Message);
            Assert.Contains("segment 2", ex.Message);
            Assert.Equal(HL7Exception.BAD_MESSAGE, ex.ErrorCode);
        }

        [Fact]
        public void HL7Exception_WrappingAFailure_KeepsInnerException()
        {
            var message = Parse("PID|1||123\r");

            var ex = Assert.Throws<HL7Exception>(() => message.GetValue("PID.3.9"));

            Assert.NotNull(ex.InnerException);
        }

        // Pinned on purpose: existing callers and tests rely on this exact format.
        [Fact]
        public void HL7Exception_ToString_IsCodeAndMessage()
        {
            Assert.Equal("Parsing Error : failed", new HL7Exception("failed", HL7Exception.PARSING_ERROR, new FormatException()).ToString());
        }

        // Pinned on purpose: a single MSH segment without a terminator is rejected.
        [Fact]
        public void Parse_SingleSegmentWithoutTerminator_Fails()
        {
            var ex = Assert.Throws<HL7Exception>(() => new Message(Header.TrimEnd('\r')).ParseMessage());

            Assert.Equal(HL7Exception.BAD_MESSAGE, ex.ErrorCode);
        }

        [Theory]
        [InlineData("Sample-ADT-9287901.txt")]
        [InlineData("Sample-ADT-MSGID12349876.txt")]
        [InlineData("Sample-ORM-3149.txt")]
        public void SampleMessages_RoundTrip(string fileName)
        {
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, fileName)).TrimStart('\uFEFF');
            var message = new Message(text);

            message.ParseMessage();

            var expected = MessageHelper.SplitMessage(text);
            var actual = MessageHelper.SplitMessage(message.SerializeMessage(false));
            Assert.Equal(expected, actual);
        }
    }
}
