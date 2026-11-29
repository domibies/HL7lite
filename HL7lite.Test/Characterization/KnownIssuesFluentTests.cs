using System;
using System.Globalization;
using HL7lite.Fluent;
using Xunit;

namespace HL7lite.Test.Characterization
{
    /// <summary>
    /// Pins known defects of the fluent API as they behave today. Each test names the intended
    /// behaviour; when the defect is fixed the test must be rewritten to assert it, not deleted.
    /// </summary>
    public class KnownIssuesFluentTests
    {
        private const string Text = "MSH|^~\\&|A|B|C|D|20240101||ADT^A01|ID1|P|2.5\rPID|1||ID1~ID2~ID3||Doe^John\r";

        private static FluentMessage Create()
        {
            var message = new Message(Text);
            message.ParseMessage();
            return new FluentMessage(message);
        }

        private static string[] Segments(FluentMessage fluent) =>
            fluent.UnderlyingMessage.SerializeMessage(false).Split(new[] { '\r' }, StringSplitOptions.RemoveEmptyEntries);

        private static string Pid(FluentMessage fluent) => Segments(fluent)[1];

        // Intended: a\T\b, the same as at component level.
        [Fact]
        public void SubComponentSet_WithDelimiter_IsEncodedTwice()
        {
            var fluent = Create();

            fluent.PID[8][1][1].Set("a&b");

            Assert.Equal("PID|1||ID1~ID2~ID3||Doe^John|||a\\E\\T\\E\\b", Pid(fluent));
        }

        // Guards behaviour that must not change.
        [Fact]
        public void ComponentSet_WithDelimiter_IsEncodedOnce()
        {
            var fluent = Create();

            fluent.PID[8][1].Set("a&b");

            Assert.Equal("PID|1||ID1~ID2~ID3||Doe^John|||a\\T\\b", Pid(fluent));
        }

        // Intended: Smith^John^M is stored as three components.
        [Fact]
        public void PathSetRaw_EncodesStructuralDelimiters()
        {
            var fluent = Create();

            fluent.Path("PID.5").SetRaw("Smith^John^M");

            Assert.Equal("PID|1||ID1~ID2~ID3||Smith\\S\\John\\S\\M", Pid(fluent));
        }

        // Intended: an index that does not fit is rejected and nothing is written.
        [Fact]
        public void PathSet_ComponentIndexOverflowingInt_OverwritesWholeField()
        {
            var fluent = Create();

            fluent.Path("PID.5.99999999999").Set("ZAP");

            Assert.Equal("PID|1||ID1~ID2~ID3||ZAP", Pid(fluent));
        }

        // Intended: no segment is created under an invented name.
        [Fact]
        public void InstanceOfMissingSegment_Set_AppendsPhantomSegment()
        {
            var fluent = Create();

            fluent.PID.Instance(5)[3].Set("X");

            var segments = Segments(fluent);
            Assert.Equal(3, segments.Length);
            Assert.Equal("PID_NONEXISTENT_5|||X", segments[2]);
        }

        // Intended: the second component of the first repetition is set.
        [Fact]
        public void ComponentSet_OnRepeatingField_ChangesNothing()
        {
            var fluent = Create();

            fluent.PID[3][2].Set("NEW");

            Assert.Equal("PID|1||ID1~ID2~ID3||Doe^John", Pid(fluent));
        }

        // Intended: NEW~ID2~ID3.
        [Fact]
        public void RepetitionOneSet_RemovesOtherRepetitions()
        {
            var fluent = Create();

            fluent.PID[3].Repetition(1).Set("NEW");

            Assert.Equal("PID|1||NEW||Doe^John", Pid(fluent));
        }

        // Guards behaviour that must not change.
        [Fact]
        public void RepetitionTwoSet_KeepsOtherRepetitions()
        {
            var fluent = Create();

            fluent.PID[3].Repetition(2).Set("NEW");

            Assert.Equal("PID|1||ID1~NEW~ID3||Doe^John", Pid(fluent));
        }

        [Theory]
        [InlineData("th-TH")]
        [InlineData("ar-SA")]
        public void SetDate_IgnoresCurrentCulture(string culture)
        {
            var fluent = Create();
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                fluent.PID[7].SetDate(new DateTime(1985, 3, 15));
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }

            Assert.Equal("19850315", fluent.PID[7].Raw);
        }

        // Intended: Raw is wire format (a\T\b); only ToString() decodes.
        [Fact]
        public void SubComponentRaw_ReturnsDecodedText()
        {
            var message = new Message(Text + "NTE|1||a\\T\\b&c\r");
            message.ParseMessage();
            var fluent = new FluentMessage(message);

            Assert.Equal("a&b", fluent["NTE"][3][1][1].Raw);
        }

        // Intended: one consistent rule for invalid indices across the hierarchy.
        [Fact]
        public void InvalidIndex_FieldThrows_ComponentDoesNot()
        {
            var fluent = Create();

            Assert.Throws<ArgumentOutOfRangeException>(() => fluent.PID[0]);
            Assert.False(fluent.PID[5][0].Exists);
        }

        // Intended: failure is observable (TrySet) while Set stays non-throwing.
        [Fact]
        public void PathSet_InvalidPath_FailsSilently()
        {
            var fluent = Create();

            fluent.Path("pid.3").Set("X");

            Assert.Equal("PID|1||ID1~ID2~ID3||Doe^John", Pid(fluent));
        }
    }
}
