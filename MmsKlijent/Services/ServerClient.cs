using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MmsKlijent.Models;

namespace MmsKlijent.Services
{
    public class ServerClient
    {
        private readonly HttpClient _httpClient;

        public ServerClient(string baseUrl)
        {
            _httpClient = new HttpClient();
            _httpClient.BaseAddress = new Uri(baseUrl);
        }

        public async Task<string> UploadImageAsync(string filePath, string username)
        {
            using var content = new MultipartFormDataContent();
            await using var fileStream = File.OpenRead(filePath);

            var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");

            content.Add(streamContent, "file", Path.GetFileName(filePath));
            content.Add(new StringContent(username ?? string.Empty), "username");

            var response = await _httpClient.PostAsync("api/image/upload", content);
            response.EnsureSuccessStatusCode();

            var responseString = await response.Content.ReadAsStringAsync();
            var uploadResponse = JsonSerializer.Deserialize<UploadResponse>(responseString,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return uploadResponse?.SessionId ?? throw new Exception("Neuspelo čitanje ID-a sesije.");
        }

        public async Task ProcessImageAsync(string sessionId, BatchProcessRequest request)
        {
            var jsonContent = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"api/image/process/{sessionId}", jsonContent);

            response.EnsureSuccessStatusCode();
        }

        public async Task UndoAsync(string sessionId, string username = "Anonymous")
        {
            var response =
                await _httpClient.PostAsync($"api/image/undo/{sessionId}?username={Uri.EscapeDataString(username)}",
                    null);
            response.EnsureSuccessStatusCode();
        }

        public async Task RedoAsync(string sessionId, string username = "Anonymous")
        {
            var response =
                await _httpClient.PostAsync($"api/image/redo/{sessionId}?username={Uri.EscapeDataString(username)}",
                    null);
            response.EnsureSuccessStatusCode();
        }

        public async Task<Stream> DownloadImageAsync(string sessionId, int compressionType, int channels = 3,
            string username = "Anonymous")
        {
            // Compression: 0=None, 2=Huffman, 4=MPEG2 Downsampling | Channels: 1=Grayscale, 3=Color
            var response = await _httpClient.GetAsync(
                $"api/image/download/{sessionId}?comp={compressionType}&channels={channels}&username={Uri.EscapeDataString(username)}");
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStreamAsync();
        }
    }
}