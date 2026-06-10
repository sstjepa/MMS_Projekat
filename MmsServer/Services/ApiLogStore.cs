using System.Collections.Concurrent;
using MmsShared;

namespace MmsServer.Services
{
    public class LogEntry
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string User { get; set; } = string.Empty;
        public string Operation { get; set; } = string.Empty;
        public long ExecutionTimeMs { get; set; }
    }

    public class ApiLogStore
    {
        private readonly ConcurrentBag<LogEntry> _logs = new ConcurrentBag<LogEntry>();

        public void AddLog(string user, string operation, long executionTimeMs)
        {
            _logs.Add(new LogEntry
            {
                User = user,
                Operation = operation,
                ExecutionTimeMs = executionTimeMs
            });

            FileLogger.Info("SERVER", user, operation, $"Time={executionTimeMs}ms");
        }

        public IEnumerable<LogEntry> GetAll()
        {
            return _logs.OrderByDescending(l => l.Timestamp);
        }
    }
}