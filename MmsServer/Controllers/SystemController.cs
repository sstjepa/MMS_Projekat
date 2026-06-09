using Microsoft.AspNetCore.Mvc;
using MmsServer.Services;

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

        [HttpGet("health")]
        public IActionResult GetHealth()
        {
            return Ok(new { status = "ok", timeUtc = DateTime.UtcNow });
        }
    }
}
