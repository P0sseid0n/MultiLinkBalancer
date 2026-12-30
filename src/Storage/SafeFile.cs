// Gravação que uma queda de energia não deixa pela metade: escreve num arquivo temporário ao lado, espera ele chegar ao
// disco e só então o põe no lugar do antigo, numa troca única. No lugar fica o arquivo antigo ou o novo, inteiros.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MultiLink.Storage
{
    static class SafeFile
    {
        const int ReplaceExisting = 1, WriteThrough = 8; // MOVEFILE_*
        const int SwapAttempts = 5, SwapRetryMs = 50; // antivírus ou backup lendo o arquivo impede a troca por instantes

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string from, string to, int flags);

        public static void WriteAllText(string path, string text)
        {
            var temporary = path + ".tmp";
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(file, Encoding.UTF8))
            {
                writer.Write(text);
                writer.Flush();
                file.Flush(true); // até o disco, não só até o cache do Windows
            }
            for (int attempt = 1; !MoveFileEx(temporary, path, ReplaceExisting | WriteThrough); attempt++)
            {
                var error = new Win32Exception(Marshal.GetLastWin32Error());
                if (attempt == SwapAttempts) throw error;
                Thread.Sleep(SwapRetryMs);
            }
        }
    }
}
