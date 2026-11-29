#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace HL7lite
{
    public abstract class MessageElement
    {
        protected string _value = string.Empty;
       
        
        public  string Value 
        { 
            get 
            {
                return _value == Encoding.PresentButNull ? null : _value; 
            }
            set 
            { 
                _value = value; 
                ProcessValue(); 
            }
        }

        private HL7Encoding _encoding;

        public HL7Encoding Encoding
        {
            get { return _encoding ?? (_encoding = new HL7Encoding()); }
            internal set { _encoding = value; }
        }

        // True while the value being processed comes from parsing a message rather than from
        // a caller. Parsed subcomponents keep their original text so they serialize unchanged.
        internal bool IsParsing { get; private set; }

        internal void SetParsedValue(string value)
        {
            IsParsing = true;
            try
            {
                Value = value;
            }
            finally
            {
                IsParsing = false;
            }
        }

        internal void SetChildValue(MessageElement child, string value)
        {
            if (IsParsing)
                child.SetParsedValue(value);
            else
                child.Value = value;
        }

        protected abstract void ProcessValue();

        public abstract string SerializeValue();


        public class RemoveDelimitersOptions
        {
            public bool SubComponent { get; set; }
            public bool Components { get; set; }
            public bool Fields { get; set; }

            public static RemoveDelimitersOptions All => new RemoveDelimitersOptions { SubComponent = true, Components = true, Fields = true }; 
        }


        public abstract void RemoveTrailingDelimiters(RemoveDelimitersOptions options);
    }
}
