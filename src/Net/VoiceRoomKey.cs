using System;
using System.Security.Cryptography;
using System.Text;

namespace RDR2Coop.Net
{
    public static class VoiceRoomKey
    {
        public static string Derive(string password, int gamePort)
        {
            if (string.IsNullOrEmpty(password)) return "";
            using (var mac = new HMACSHA256(Encoding.UTF8.GetBytes(password)))
                return Convert.ToBase64String(mac.ComputeHash(Encoding.ASCII.GetBytes("RDR2Coop Voice " + gamePort)));
        }
    }
}
