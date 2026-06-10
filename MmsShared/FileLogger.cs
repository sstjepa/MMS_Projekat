namespace MmsShared
{
    public static class FileLogger
    {
        private static readonly Lock Lock = new Lock();
        
        public static string LogFilePath { get; set; } =
            Path.Combine(Path.GetTempPath(), "MMS_Projekat", "log.txt");

        public static void Info(string source, string user, string action, string details) =>
            Write(source, "INFO", user, action, details);

        public static void Error(string source, string user, string action, string details) =>
            Write(source, "ERROR", user, action, details);

        private static void Write(string source, string level, string user, string action, string details)
        {
            try
            {
                lock (Lock)
                {
                    string? dir = Path.GetDirectoryName(LogFilePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                    string who = string.IsNullOrWhiteSpace(user) ? "Anonymous" : user;
                    string line =
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] [{level}] [User={who}] {action} | {details}{Environment.NewLine}";
                    File.AppendAllText(LogFilePath, line);
                }
            }
            catch
            {
                // Greške logovanja se ignorišu da ne sruše aplikaciju.
            }
        }
    }
}