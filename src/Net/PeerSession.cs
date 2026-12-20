using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace RDR2Coop.Net
{
    public sealed partial class Ini
    {
        internal void UsePeer(bool host, string password)
        {
            _values["Coop.RunServer"] = "No";
            _values["Coop.Server"] = "127.0.0.1";
            _values["Coop.Port"] = PeerSession.Port.ToString();
            _values["Coop.Password"] = password;
            _values["Coop.PreferHost"] = host ? "Yes" : "No";
            _values["Voice.ServerMode"] = "Local";
            _values["Voice.Port"] = PeerSession.VoicePort.ToString();
        }
    }

    // One session per installation. The launcher owns the handle for the
    // duration of play. A crash closes it too. Never rewrite saved profiles.
    public static class PeerSession
    {
        public const int Port = 27460, VoicePort = 64738;
        static string FileName(string ini) => ini + ".peer";
        public static IDisposable Start(string ini, bool host, string password)
        {
            var stream = new FileStream(FileName(ini), FileMode.CreateNew, FileAccess.Write,
                FileShare.Read, 4096, FileOptions.DeleteOnClose);
            try
            {
                var bytes = Encoding.ASCII.GetBytes((host ? "H" : "G") + password);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
                return stream;
            }
            catch { stream.Dispose(); throw; }
        }

        public static void Apply(string path, Ini settings)
        {
            try
            {
                using (var stream = new FileStream(FileName(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length != 33) return;
                    using (var reader = new StreamReader(stream, Encoding.ASCII))
                    {
                        string ticket = reader.ReadToEnd();
                        if (Regex.IsMatch(ticket, @"\A[HG][0-9A-F]{32}\z"))
                            settings.UsePeer(ticket[0] == 'H', ticket.Substring(1));
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
