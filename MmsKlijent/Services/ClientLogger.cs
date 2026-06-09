using System.IO;

namespace MmsKlijent.Services
{
    public static class ClientLogger
    {
        private static readonly string LogFilePath = "klijent_log.txt";

        public static void LogInfo(string action, string details)
        {
            try
            {
                string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [INFO] {action} | {details}\n";
                File.AppendAllText(LogFilePath, logLine);
            }
            catch
            {
                // Ignorišemo greške logovanja da ne bi klijentu srušile aplikaciju
            }
        }
        
        public static void LogError(string action, string error)
        {
            try
            {
                string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [ERROR] {action} | {error}\n";
                File.AppendAllText(LogFilePath, logLine);
            }
            catch
            {
            }
        }
    }
}
