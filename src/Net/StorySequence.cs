using System;
using System.Globalization;

namespace RDR2Coop.Net
{
    // One instance per stream. Older marker and cutscene parsers ignore the
    // extra line, including on an empty marker list or an end notice.
    internal sealed class StorySequence
    {
        const string Prefix = "\nseq ";
        public const int MaxSuffix = 15;
        uint _sent, _received;

        public string Stamp(string body)
        {
            if (++_sent == 0) ++_sent;
            return body + Prefix + _sent.ToString(CultureInfo.InvariantCulture);
        }

        public void ResetReceiver() => _received = 0;

        public bool Accept(string text)
        {
            int at = text.LastIndexOf(Prefix, StringComparison.Ordinal);
            if (at < 0) return _received == 0;
            if (!uint.TryParse(text.Substring(at + Prefix.Length), NumberStyles.None,
                CultureInfo.InvariantCulture, out uint seq) || seq == 0 ||
                (_received != 0 && !Protocol.NewerSnapshot(seq, _received))) return false;
            _received = seq;
            return true;
        }
    }
}
