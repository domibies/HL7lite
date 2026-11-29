using System.Globalization;
using System.Text;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace HL7lite
{
    public class HL7Encoding
    {
        public char FieldDelimiter { get; set; } = '|'; // \F\
        public char ComponentDelimiter { get; set; } = '^'; // \S\
        public char RepeatDelimiter { get; set; } = '~';  // \R\
        public char EscapeCharacter { get; set; } = '\\'; // \E\
        public char SubComponentDelimiter { get; set; } = '&'; // \T\
        public string SegmentDelimiter { get; set; } = "\r";
        public string PresentButNull { get; set; } = "\"\"";
        public string AllDelimiters => "" + FieldDelimiter + ComponentDelimiter + RepeatDelimiter + EscapeCharacter + SubComponentDelimiter;

        public HL7Encoding()
        {
        }

        public void EvaluateDelimiters(string delimiters)
        {
            this.FieldDelimiter = delimiters[0];
            this.ComponentDelimiter = delimiters[1];
            this.RepeatDelimiter = delimiters[2];
            this.EscapeCharacter = delimiters[3];
            this.SubComponentDelimiter = delimiters[4];
        }

        public void EvaluateSegmentDelimiter(string message)
        {
            string[] delimiters = new[] { "\r\n", "\n\r", "\r", "\n" };

            foreach (var delim in delimiters)
            {
                if (message.Contains(delim))
                {
                    this.SegmentDelimiter = delim;
                    return;
                }
            }

            throw new HL7Exception("Segment delimiter not found in message", HL7Exception.BAD_MESSAGE);
        }

        // Encoding methods based on https://github.com/elomagic/hl7inspector

        public  string Encode(string val)
        {
            if (val == null)
                return PresentButNull;

            if (string.IsNullOrWhiteSpace(val))
                return val;

            var sb = new StringBuilder();

            for (int i = 0; i < val.Length; i++) 
            {
                char c = val[i];

                bool continueEncoding = true;
                if (c == '<')
                {
                    continueEncoding = false;
                    // special case <B>
                    if (val.Length >= i + 3 && val[i + 1] == 'B' && val[i + 2] == '>')
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("H");
                        sb.Append(this.EscapeCharacter);
                        i += 2; // +1 in loop
                    }
                    // special case </B>
                    else if (val.Length >= i + 4 && val[i + 1] == '/' && val[i + 2] == 'B' && val[i + 3] == '>')
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("N");
                        sb.Append(this.EscapeCharacter);
                        i += 3; // +1 in loop
                    }
                    // special case <BR>
                    else if (val.Length >= i + 4 && val[i + 1] == 'B' && val[i + 2] == 'R' && val[i + 3] == '>')
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append(".br");
                        sb.Append(this.EscapeCharacter);
                        i += 3; // +1 in loop
                    }
                    else
                        continueEncoding = true;
                }
                if (continueEncoding)
                {
                    if (c == this.ComponentDelimiter)
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("S");
                        sb.Append(this.EscapeCharacter);
                    }
                    else if (c == this.EscapeCharacter)
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("E");
                        sb.Append(this.EscapeCharacter);
                    }
                    else if (c == this.FieldDelimiter)
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("F");
                        sb.Append(this.EscapeCharacter);
                    }
                    else if (c == this.RepeatDelimiter)
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("R");
                        sb.Append(this.EscapeCharacter);
                    }
                    else if (c == this.SubComponentDelimiter)
                    {
                        sb.Append(this.EscapeCharacter);
                        sb.Append("T");
                        sb.Append(this.EscapeCharacter);
                    }
                    else if (c == 10 || c == 13) // All other non-visible characters will be preserved
                    {
                        string v = string.Format("{0:X2}", (int)c);

                        if ((v.Length % 2) != 0) // make number of digits even, this test would only be needed for values > 0xFF
                            v = "0" + v;

                        sb.Append(this.EscapeCharacter);
                        sb.Append("X");
                        sb.Append(v);
                        sb.Append(this.EscapeCharacter);
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
            }

            return sb.ToString();
        }

        public string Decode(string encodedValue)
        {
            if (string.IsNullOrWhiteSpace(encodedValue))
                return encodedValue;

            var result = new StringBuilder();

            for (int i = 0; i < encodedValue.Length; i++)
            {
                char c = encodedValue[i];

                if (c != this.EscapeCharacter)
                {
                    result.Append(c);
                    continue;
                }

                int li = encodedValue.IndexOf(this.EscapeCharacter, i + 1);

                if (li == -1)
                {
                    // Unterminated escape sequence: the escape character is literal text
                    result.Append(c);
                    continue;
                }

                string seq = encodedValue.Substring(i + 1, li - i - 1);
                i = li;

                if (seq.Length == 0)
                    continue;

                switch (seq)
                {
                    case "H": // Start higlighting
                        result.Append("<B>");
                        break;
                    case "N": // normal text (end highlighting)
                        result.Append("</B>");
                        break;
                    case "F": // field separator
                        result.Append(this.FieldDelimiter);
                        break;
                    case "S": // component separator
                        result.Append(this.ComponentDelimiter);
                        break;
                    case "T": // subcomponent separator
                        result.Append(this.SubComponentDelimiter);
                        break;
                    case "R": // repetition separator
                        result.Append(this.RepeatDelimiter);
                        break;
                    case "E": // escape character
                        result.Append(this.EscapeCharacter);
                        break;
                    case ".br":
                        result.Append("<BR>");
                        break;
                    default:
                        // Hex data decodes to one character per byte; anything else (formatting
                        // commands, locally defined sequences, malformed hex) is kept verbatim
                        if (!TryDecodeHex(seq, result))
                            result.Append(this.EscapeCharacter).Append(seq).Append(this.EscapeCharacter);
                        break;
                }
            }

            return result.ToString();
        }

        private static bool TryDecodeHex(string seq, StringBuilder result)
        {
            if (seq[0] != 'X' || seq.Length < 3 || seq.Length % 2 == 0)
                return false;

            var decoded = new char[(seq.Length - 1) / 2];

            for (int i = 0; i < decoded.Length; i++)
            {
                if (!byte.TryParse(seq.Substring(1 + i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte value))
                    return false;

                decoded[i] = (char)value;
            }

            result.Append(decoded);
            return true;
        }
    }
}
