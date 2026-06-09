namespace MmsKlijent.Models
{
    public class FilterOperation
    {
        public string FilterName { get; set; } = string.Empty;
        public float Parameter { get; set; }
    }

    public class BatchProcessRequest
    {
        public List<FilterOperation> Operations { get; set; } = new List<FilterOperation>();
        public string Username { get; set; } = "KlijentWPF";
    }
    
    public class UploadResponse
    {
        public string SessionId { get; set; } = string.Empty;
    }
}
