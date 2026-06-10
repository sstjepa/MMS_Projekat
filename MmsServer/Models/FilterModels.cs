namespace MmsServer.Models
{
    public class FilterOperation
    {
        public string FilterName { get; set; } = string.Empty;
        public float Parameter { get; set; }
    }

    public class BatchProcessRequest
    {
        public List<FilterOperation> Operations { get; set; } = new List<FilterOperation>();
        public string Username { get; set; } = "Anonymous";
    }

    public class UploadResponse
    {
        public string SessionId { get; set; } = string.Empty;
    }

    public class ClientLogRequest
    {
        public string Username { get; set; } = "Anonymous";
        public string Level { get; set; } = "INFO";
        public string Action { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
    }
}