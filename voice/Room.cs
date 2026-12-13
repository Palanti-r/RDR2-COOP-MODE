using System;
using System.Diagnostics;
using System.Formats.Asn1;
using System.IO;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace CoopVoice
{
    internal sealed class Room
    {
        readonly string secret;
        readonly bool remote;
        public readonly int Port;
        public readonly string Address;

        public Room(string address, int port, string secret, bool remote)
        {
            if (port < 1 || port > 65535 || (!remote && string.IsNullOrEmpty(secret)))
                throw new ArgumentException("Invalid voice room");
            Address = address;
            Port = port;
            this.secret = secret;
            this.remote = remote;
        }

        string Derive(string purpose)
        {
            using var mac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            return BitConverter.ToString(mac.ComputeHash(Encoding.ASCII.GetBytes(purpose))).Replace("-", "");
        }

        public string Password => remote ? secret : Derive("Mumble login");
        string Subject(byte[] key) => "CN=" + Derive("Mumble server " + Convert.ToBase64String(key));

        public bool Verify(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
        {
            if (remote) return errors == SslPolicyErrors.None;
            if (certificate == null || certificate.Subject != Subject(certificate.GetPublicKey())) return false;
            using var peer = new X509Certificate2(certificate);
            return peer.NotBefore <= DateTime.Now && peer.NotAfter >= DateTime.Now;
        }

        static string Pem(string label, byte[] bytes) =>
            $"-----BEGIN {label}-----\n{Convert.ToBase64String(bytes, Base64FormattingOptions.InsertLineBreaks)}\n-----END {label}-----\n";

        void WriteIdentity(string directory)
        {
            #if NET48
            using var rsa = new RSACng(2048);
#else
            using var rsa = RSA.Create(2048);
#endif
            var parameters = rsa.ExportParameters(true);
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteInteger(0);
                foreach (var value in new[] { parameters.Modulus, parameters.Exponent, parameters.D, parameters.P,
                                              parameters.Q, parameters.DP, parameters.DQ, parameters.InverseQ })
                {
                    int offset = 0;
                    while (value[offset] == 0) offset++;
                    writer.WriteIntegerUnsigned(value.AsSpan(offset));
                }
            }
            File.WriteAllText(Path.Combine(directory, "key.pem"), Pem("RSA PRIVATE KEY", writer.Encode()));
            var algorithm = HashAlgorithmName.SHA256;
            var padding = RSASignaturePadding.Pkcs1;
            var key = new CertificateRequest("CN=Coop", rsa, algorithm, padding).PublicKey;
            var request = new CertificateRequest(Subject(key.EncodedKeyValue.RawData), rsa, algorithm, padding);
            var now = DateTimeOffset.UtcNow;
            using var cert = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(365));
            File.WriteAllText(Path.Combine(directory, "cert.pem"), Pem("CERTIFICATE", cert.RawData));
        }

        public void Host(string executable, WaitHandle stop)
        {
#if NET9_0_OR_GREATER
            string folder = Directory.CreateTempSubdirectory("rdr2-voice-").FullName;
#else
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RDR2Coop", "Voice", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
#endif
            try
            {
                VoiceTrace.Step("host_identity");
                WriteIdentity(folder);
                string config = Path.Combine(folder, "room.ini");
                File.WriteAllLines(config, new[] {
                    "host=" + Address, "port=" + Port, "serverpassword=" + Password, "users=4", "allowping=false",
                    "bonjour=false", "ice=", "database=room.sqlite", "sslCert=cert.pem", "sslKey=key.pem",
                    "logfile=room.log", "opusthreshold=0"
                });
                VoiceTrace.Step("host_start");
                using var server = Process.Start(new ProcessStartInfo(executable, "-fg -ini \"" + config + "\"") {
                    WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardError = true, RedirectStandardOutput = true
                });
                try
                {
                    server.BeginErrorReadLine();
                    server.BeginOutputReadLine();
                    if (stop.WaitOne(2000)) return;
                    if (server.HasExited) throw new IOException("Voice server stopped");
                    Console.WriteLine("serving");
                    while (!stop.WaitOne(250))
                        if (server.HasExited) throw new IOException("Voice server stopped");
                }
                finally
                {
                    if (!server.HasExited) server.Kill();
                    server.WaitForExit(3000);
                }
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
