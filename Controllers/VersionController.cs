using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace roadwork_portal_service.Controllers
{
    /// <summary>Provides the installed API build version without accessing the database.</summary>
    [ApiController]
    [Route("version")]
    [AllowAnonymous]
    public sealed class VersionController : ControllerBase
    {
        /// <summary>Returns the version of the running assembly, including its patch component.</summary>
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Get()
        {
            var version = typeof(VersionController).Assembly.GetName().Version;
            return Ok(new { version = version?.ToString(3) });
        }
    }
}
