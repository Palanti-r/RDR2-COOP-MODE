using System;
using System.Net.Sockets;
using System.Security.Authentication;

namespace CoopVoice
{
    // Only fixed codes cross the helper boundary. Never relay exception messages,
    // certificate contents, credentials, device names or server-provided text.
    internal static class VoiceTrace
    {
        static int attempts;
        static string previous;
        public static void Begin()
        {
            attempts++;
            Console.WriteLine("starting");
        }

        public static void Step(string code)
        {
            // A down server retries every four seconds. Repeat progress once a minute.
            if (attempts <= 1 || attempts % 15 == 0) Console.WriteLine("checkpoint " + code);
        }

        public static void Online()
        {
            attempts = 0;
            previous = null;
            Console.WriteLine("checkpoint online");
        }

        internal static string Reason(Exception error)
        {
            for (var e = error; e != null; e = e.InnerException)
            {
                if (e is SocketException socket) return socket.SocketErrorCode.ToString();
                if (e is AuthenticationException) return "certificate";
                if (e is TimeoutException) return "timeout";
            }
            return error.GetType().Name;
        }

        public static void Failed(string stage, Exception error)
        {
            string code = stage + " " + Reason(error);
            if (previous != code || attempts % 15 == 0)
                Console.WriteLine("fault " + code);
            previous = code;
        }
    }
}
