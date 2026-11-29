#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace HL7lite
{
    public class SubComponent : MessageElement
    {
        public SubComponent()
        {
        }

        public SubComponent(string val, HL7Encoding encoding)
        {
            this.Encoding = encoding;
            this.Value = val;
        }

        // The text this subcomponent was parsed from, kept so that unmodified content
        // serializes exactly as received (escape sequences are not always reversible)
        private string _parsedText;
        private string _parsedDelimiters;

        internal SubComponent(string val, string parsedText, HL7Encoding encoding) : this(val, encoding)
        {
            _parsedText = parsedText;
            _parsedDelimiters = encoding.AllDelimiters;
        }

        protected override void ProcessValue()
        {
            _parsedText = null;
        }

        public override string SerializeValue()
        {
            if (_parsedText != null && _parsedDelimiters == Encoding.AllDelimiters)
                return _parsedText;

            return Encoding.Encode(Value);
        }

        public override void RemoveTrailingDelimiters(RemoveDelimitersOptions options)
        {
        }

    }
}
