using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Xunit;

namespace HL7lite.Test.Characterization
{
    /// <summary>
    /// Pins known defects of the legacy API as they behave today. Each test names the intended
    /// behaviour; when the defect is fixed the test must be rewritten to assert it, not deleted.
    /// </summary>
    public class KnownIssuesCoreTests
    {
        private const string Header = "MSH|^~\\&|A|B|C|D|20240101||ADT^A01|ID1|P|2.5\r";

        private static Message Parse(string body, bool serializeCheck = true)
        {
            var message = new Message(Header + body);
            message.ParseMessage(serializeCheck);
            return message;
        }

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

        // Intended: a lone trailing escape character is kept as literal text.
        [Fact]
        public void Decode_TrailingEscapeCharacter_ThrowsIndexOutOfRange()
        {
            Assert.Throws<IndexOutOfRangeException>(() => new HL7Encoding().Decode("abc\\"));
        }

        // Intended: the message parses and the field round-trips unchanged.
        [Fact]
        public void Parse_FieldEndingInEscapeCharacter_Fails()
        {
            Assert.Throws<HL7Exception>(() => Parse("NTE|1||abc\\\r"));
        }

        // Intended: \X0D0A\ decodes to the two characters CR LF.
        [Fact]
        public void Decode_MultiByteHexEscape_YieldsSingleCharacter()
        {
            var decoded = new HL7Encoding().Decode("a\\X0D0A\\b");

            Assert.Equal(3, decoded.Length);
            Assert.Equal((char)0x0D0A, decoded[1]);
        }

        // Intended: invalid hex is preserved verbatim instead of throwing.
        [Fact]
        public void Decode_InvalidHexEscape_ThrowsFormatException()
        {
            Assert.Throws<FormatException>(() => new HL7Encoding().Decode("a\\Xzz\\b"));
        }

        // Intended: unknown escape sequences are preserved verbatim, including the escape characters.
        [Fact]
        public void Decode_UnknownEscapeSequences_LoseEscapeCharacters()
        {
            Assert.Equal("a.spbZabcc", new HL7Encoding().Decode("a\\.sp\\b\\Zabc\\c"));
        }

        // Intended: messages containing formatting escapes such as \.sp\ parse and round-trip.
        [Fact]
        public void Parse_UnknownEscapeSequence_FailsRoundTripCheck()
        {
            Assert.Throws<HL7Exception>(() => Parse("NTE|1||line1\\.sp\\line2\r"));
        }

        // Intended: the serialized segment equals the original.
        [Fact]
        public void Parse_UnknownEscapeSequence_WithoutCheck_AltersData()
        {
            var message = Parse("NTE|1||line1\\.sp\\line2\r", serializeCheck: false);

            Assert.Equal("NTE|1||line1.spline2", message.SerializeMessage(false).Split('\r')[1]);
        }

        // Pinned on purpose: literal "<B>" text is written as the highlight escape. Changing this
        // would alter 1.x wire output, so it stays unless explicitly decided otherwise.
        [Fact]
        public void SetValue_LiteralHighlightMarkup_IsEncodedAsHighlightEscape()
        {
            var message = Parse("NTE|1||x\r");

            message.SetValue("NTE.3", "if a<B> then");

            Assert.Equal("NTE|1||if a\\H\\ then", message.SerializeMessage(false).Split('\r')[1]);
        }

        // Intended: -05:30.
        [Fact]
        public void ParseDateTime_NegativeOffsetWithMinutes_HasWrongSign()
        {
            MessageHelper.ParseDateTime("20240101120000-0530", out TimeSpan offset);

            Assert.Equal(new TimeSpan(-4, -30, 0), offset);
        }

        // Pinned on purpose: only years 1900-2099 are accepted.
        [Fact]
        public void ParseDateTime_YearBefore1900_ReturnsNull()
        {
            Assert.Null(MessageHelper.ParseDateTime("18500101"));
        }

        // Intended: null input returns null (or throws only when throwException is true).
        [Fact]
        public void ParseDateTime_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => MessageHelper.ParseDateTime(null));
        }

        // Intended: HL7 timestamps always use the Gregorian calendar ("20261129100000").
        [Fact]
        public void LongDateWithFractionOfSecond_ThaiCulture_UsesBuddhistYear()
        {
            var formatted = WithCulture("th-TH", () => MessageHelper.LongDateWithFractionOfSecond(new DateTime(2026, 11, 29, 10, 0, 0)));

            Assert.Equal("25691129100000", formatted);
        }

        // Intended: the error text is encoded, so it cannot add fields or segments.
        [Fact]
        public void GetNACK_ErrorMessageWithDelimiters_InjectsFieldsAndSegments()
        {
            var nack = Parse("PID|1\r").GetNACK("AE", "oops|x\rZZZ|injected");

            var segments = nack.SerializeMessage(false).Split(new[] { '\r' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(3, segments.Length);
            Assert.Equal("MSA|AE|ID1|oops|x", segments[1]);
            Assert.Equal("ZZZ|injected", segments[2]);
        }

        // Intended: HL7Exception for an out-of-range field index.
        [Fact]
        public void PutValue_FieldIndexOverflowingInt_ThrowsArgumentOutOfRange()
        {
            var message = Parse("PID|1||123\r");

            Assert.Throws<ArgumentOutOfRangeException>(() => message.PutValue("PID.99999999999", "x"));
        }

        // Intended: indices above a configurable limit are rejected instead of allocating.
        [Fact]
        public void PutValue_LargeFieldIndex_CreatesAllIntermediateFields()
        {
            var message = Parse("PID|1||123\r");

            message.PutValue("PID.5000", "x");

            Assert.Equal(5000, message.DefaultSegment("PID").GetAllFields().Count);
        }

        // Intended: an element created without an encoding is usable (default encoding).
        [Fact]
        public void Field_DefaultConstructor_ValueThrowsNullReference()
        {
            Assert.Throws<NullReferenceException>(() => new Field().Value);
        }

        // Intended: GetHashCode never throws.
        [Fact]
        public void Message_WithoutContent_GetHashCodeThrowsNullReference()
        {
            Assert.Throws<NullReferenceException>(() => new Message().GetHashCode());
        }

        // Intended: messages with more than 32,767 segments parse.
        [Fact]
        public void Parse_MoreThanShortMaxSegments_Fails()
        {
            var text = new StringBuilder(Header);
            for (int i = 0; i < 33000; i++)
                text.Append("NTE|").Append(i.ToString(CultureInfo.InvariantCulture)).Append('\r');

            Assert.Throws<HL7Exception>(() => new Message(text.ToString()).ParseMessage());
        }

        // Intended: the message names the problem without echoing message content (patient data).
        [Fact]
        public void Parse_InvalidSegment_ExceptionMessageContainsSegmentContent()
        {
            var ex = Assert.Throws<HL7Exception>(() => Parse("pid|1||SYNTHETIC-ID-123\r"));

            Assert.Contains("SYNTHETIC-ID-123", ex.Message);
        }

        // Intended: wrapped failures keep the original exception and ToString() keeps the stack trace.
        [Fact]
        public void HL7Exception_HasNoInnerExceptionAndNoStackTraceInToString()
        {
            var ex = Assert.Throws<HL7Exception>(() => Parse("NTE|1||abc\\\r"));

            Assert.Null(ex.InnerException);
            Assert.DoesNotContain(" at ", ex.ToString());
        }

        // Pinned on purpose: a single MSH segment without a terminator is rejected.
        [Fact]
        public void Parse_SingleSegmentWithoutTerminator_Fails()
        {
            var ex = Assert.Throws<HL7Exception>(() => new Message(Header.TrimEnd('\r')).ParseMessage());

            Assert.Equal(HL7Exception.BAD_MESSAGE, ex.ErrorCode);
        }

        // Intended: a leading byte-order mark is ignored.
        [Fact]
        public void Parse_LeadingByteOrderMark_Fails()
        {
            Assert.Throws<HL7Exception>(() => new Message("﻿" + Header).ParseMessage());
        }

        // Guards behaviour that must not change: 1.x wire output for the standard escapes.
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

        // Guards behaviour that must not change: every sample message re-serializes byte for byte.
        [Theory]
        [InlineData("Sample-ADT-9287901.txt")]
        [InlineData("Sample-ADT-MSGID12349876.txt")]
        [InlineData("Sample-ORM-3149.txt")]
        public void SampleMessages_RoundTrip(string fileName)
        {
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, fileName)).TrimStart('﻿');
            var message = new Message(text);

            message.ParseMessage();

            var expected = MessageHelper.SplitMessage(text);
            var actual = MessageHelper.SplitMessage(message.SerializeMessage(false));
            Assert.Equal(expected, actual);
        }
    }
}
