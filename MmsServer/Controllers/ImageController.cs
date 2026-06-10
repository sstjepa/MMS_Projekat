using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MmsServer.Models;
using MmsServer.Services;
using MmsShared;

namespace MmsServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ImageController : ControllerBase
    {
        private readonly ImageSessionManager _sessionManager;
        private readonly ILogger<ImageController> _logger;
        private readonly ApiLogStore _logStore;
        private readonly Dictionary<string, IImageFilter> _filters;

        public ImageController(ImageSessionManager sessionManager, ILogger<ImageController> logger, ApiLogStore logStore)
        {
            _sessionManager = sessionManager;
            _logger = logger;
            _logStore = logStore;
            _filters = new IImageFilter[] { new InvertFilter(), new ContrastFilter(), new GaussianBlurFilter(), new EdgeEnhanceFilter(), new FlipFilter(), new WaterFilter(), new BurkesFilter(), new KuwaharaFilter() }
                .ToDictionary(f => f.Name.ToLower(), f => f);
        }

        [HttpPost("upload")]
        public async Task<IActionResult> Upload(IFormFile file)
        {
            if (file == null || file.Length == 0) return BadRequest("Fajl nedostaje.");
            if (file.Length > 20_971_520) return BadRequest("Max 20MB.");

            string ext = Path.GetExtension(file.FileName).ToLower(), mime = file.ContentType.ToLower();
            if (!new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".msi" }.Contains(ext) || 
                !new[] { "image/png", "image/jpg", "image/jpeg", "image/bmp", "image/gif", "application/octet-stream" }.Contains(mime))
                return BadRequest("Nevalidan format.");

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                ms.Position = 0;

                var sessionImage = ext == ".msi" ? ImageFormatService.GetSessionImageFromMsi(MsiImage.LoadFromStream(ms)) : ImageFormatService.GetSessionImageFromStandardFormat(ms);
                string id = _sessionManager.CreateSession(sessionImage);
                _logger.LogInformation($"Upload OK: {id}");
                return Ok(new UploadResponse { SessionId = id });
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        [HttpPost("process/{id}")]
        public IActionResult Process(string id, [FromBody] BatchProcessRequest req)
        {
            try
            {
                var img = _sessionManager.GetImage(id);
                byte[] pixels = img.RgbPixels;
                var sw = new Stopwatch();

                foreach (var op in req.Operations)
                {
                    if (_filters.TryGetValue(op.FilterName.ToLower(), out var f))
                    {
                        sw.Restart();
                        pixels = f.Apply(pixels, img.Width, img.Height, op.Parameter);
                        sw.Stop();
                        _logStore.AddLog(req.Username, f.Name, sw.ElapsedMilliseconds);
                    }
                }

                img.SaveStateForUndo();
                img.RgbPixels = pixels;
                _sessionManager.UpdateImage(id, img);
                return Ok("Obrada uspešna.");
            }
            catch (KeyNotFoundException) { return NotFound(); }
        }

        [HttpPost("undo/{id}")]
        public IActionResult Undo(string id) => ExecuteSessionAction(id, img => img.Undo() ? Ok("Undo OK.") : BadRequest("Nema Undo stanja."));

        [HttpPost("redo/{id}")]
        public IActionResult Redo(string id) => ExecuteSessionAction(id, img => img.Redo() ? Ok("Redo OK.") : BadRequest("Nema Redo stanja."));

        [HttpGet("download/{id}")]
        public IActionResult Download(string id, [FromQuery] int comp = 0)
        {
            return ExecuteSessionAction(id, img =>
            {
                var ms = new MemoryStream();
                var compressionEnum = (MsiCompression)comp;
                _logStore.AddLog("Download", compressionEnum.ToString(), 0);
                ImageFormatService.ConvertSessionImageToMsi(img, compressionEnum).SaveToStream(ms);
                ms.Position = 0;
                return File(ms, "application/octet-stream", $"img_{id}.msi");
            });
        }

        private IActionResult ExecuteSessionAction(string id, Func<SessionImage, IActionResult> action)
        {
            try { return action(_sessionManager.GetImage(id)); }
            catch (KeyNotFoundException) { return NotFound(); }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }
    }
}
