using Microsoft.AspNetCore.Mvc;
using MmsServer.Models;
using MmsServer.Services;
using MmsShared;

namespace MmsServer.Controllers
{
    [ApiController]
    [Route("api")]
    public class SystemController : ControllerBase
    {
        private readonly ApiLogStore _logStore;

        public SystemController(ApiLogStore logStore)
        {
            _logStore = logStore;
        }

        [HttpGet("logs")]
        public IActionResult GetLogs()
        {
            return Ok(_logStore.GetAll());
        }

        [HttpPost("log")]
        public IActionResult AddClientLog([FromBody] ClientLogRequest req)
        {
            if (req == null) return BadRequest("Telo zahteva nedostaje.");

            if (string.Equals(req.Level, "ERROR", StringComparison.OrdinalIgnoreCase))
                FileLogger.Error("CLIENT", req.Username, req.Action, req.Details);
            else
                FileLogger.Info("CLIENT", req.Username, req.Action, req.Details);

            return Ok();
        }

        [HttpGet("health")]
        public IActionResult GetHealth()
        {
            return Ok(new { status = "ok", timeUtc = DateTime.UtcNow });
        }
    }
}