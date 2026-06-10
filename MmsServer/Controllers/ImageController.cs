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

        public ImageController(ImageSessionManager sessionManager, ILogger<ImageController> logger,
            ApiLogStore logStore)
        {
            _sessionManager = sessionManager;
            _logger = logger;
            _logStore = logStore;
            _filters = new IImageFilter[]
                {
                    new InvertFilter(), new ContrastFilter(), new GaussianBlurFilter(), new EdgeEnhanceFilter(),
                    new FlipFilter(), new WaterFilter(), new BurkesFilter(), new KuwaharaFilter()
                }
                .ToDictionary(f => f.Name.ToLower(), f => f);
        }

        [HttpPost("upload")]
        public async Task<IActionResult> Upload(IFormFile file, [FromForm] string username)
        {
            if (file == null || file.Length == 0) return BadRequest("Fajl nedostaje.");
            if (string.IsNullOrWhiteSpace(username)) return BadRequest("Korisničko ime je obavezno.");
            if (file.Length > 20_971_520) return BadRequest("Max 20MB.");

            string ext = Path.GetExtension(file.FileName).ToLower(), mime = file.ContentType.ToLower();
            if (!new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".msi" }.Contains(ext) ||
                !new[] { "image/png", "image/jpg", "image/jpeg", "image/bmp", "image/gif", "application/octet-stream" }
                    .Contains(mime))
                return BadRequest("Nevalidan format.");

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                ms.Position = 0;

                var sessionImage = ext == ".msi"
                    ? ImageFormatService.GetSessionImageFromMsi(MsiImage.LoadFromStream(ms))
                    : ImageFormatService.GetSessionImageFromStandardFormat(ms);
                string id = _sessionManager.CreateSession(sessionImage);
                _logger.LogInformation($"Upload OK: {id}");
                FileLogger.Info("SERVER", username, "Upload", $"File={file.FileName}, SessionId={id}");
                return Ok(new UploadResponse { SessionId = id });
            }
            catch (Exception ex)
            {
                FileLogger.Error("SERVER", username, "Upload", ex.Message);
                return StatusCode(500, ex.Message);
            }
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
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [HttpPost("undo/{id}")]
        public IActionResult Undo(string id, [FromQuery] string username = "Anonymous") =>
            ExecuteSessionAction(id, username, "Undo", img =>
            {
                if (!img.Undo()) return BadRequest("Nema Undo stanja.");
                FileLogger.Info("SERVER", username, "Undo", $"SessionId={id}");
                return Ok("Undo OK.");
            });

        [HttpPost("redo/{id}")]
        public IActionResult Redo(string id, [FromQuery] string username = "Anonymous") =>
            ExecuteSessionAction(id, username, "Redo", img =>
            {
                if (!img.Redo()) return BadRequest("Nema Redo stanja.");
                FileLogger.Info("SERVER", username, "Redo", $"SessionId={id}");
                return Ok("Redo OK.");
            });

        [HttpGet("download/{id}")]
        public IActionResult Download(string id, [FromQuery] int comp = 0, [FromQuery] int channels = 3,
            [FromQuery] string username = "Anonymous")
        {
            if (channels != 1 && channels != 3) return BadRequest("Broj kanala mora biti 1 ili 3.");

            return ExecuteSessionAction(id, username, "Download", img =>
            {
                var ms = new MemoryStream();
                var compressionEnum = (MsiCompression)comp;
                ImageFormatService.ConvertSessionImageToMsi(img, compressionEnum, channels).SaveToStream(ms);
                ms.Position = 0;
                FileLogger.Info("SERVER", username, "Download", $"SessionId={id}, {compressionEnum}, {channels}ch");
                return File(ms, "application/octet-stream", $"img_{id}.msi");
            });
        }

        private IActionResult ExecuteSessionAction(string id, string username, string action,
            Func<SessionImage, IActionResult> handler)
        {
            try
            {
                return handler(_sessionManager.GetImage(id));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (Exception ex)
            {
                FileLogger.Error("SERVER", username, action, ex.Message);
                return StatusCode(500, ex.Message);
            }
        }
    }
}