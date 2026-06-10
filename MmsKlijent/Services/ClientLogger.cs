using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace MmsKlijent.Services
{
    public static class ClientLogger
    {
        private static readonly HttpClient Http = new HttpClient();
        private static string _baseUrl = "http://localhost:5195";

        public static void Configure(string baseUrl)
        {
            if (!string.IsNullOrWhiteSpace(baseUrl)) _baseUrl = baseUrl.TrimEnd('/');
        }

        public static void LogInfo(string user, string action, string details) => Send(user, "INFO", action, details);

        public static void LogError(string user, string action, string error) => Send(user, "ERROR", action, error);

        private static void Send(string user, string level, string action, string details)
        {
            string username = string.IsNullOrWhiteSpace(user) ? "Anonymous" : user;
            _ = Task.Run(async () =>
            {
                try
                {
                    string payload = JsonSerializer.Serialize(new { username, level, action, details });
                    using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    await Http.PostAsync($"{_baseUrl}/api/log", content);
                }
                catch
                {
                }
            });
        }
    }
}