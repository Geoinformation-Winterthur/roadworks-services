using Microsoft.AspNetCore.Mvc;

namespace roadwork_portal_service.Controllers;

/// <summary>Disables the former experimental OpenID endpoint.</summary>
[ApiController]
[Route("Account/[controller]")]
public sealed class OpenIdLoginController : ControllerBase
{
    /// <summary>The test login endpoint is intentionally unavailable.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Login()
    {
        // Do not accept, validate, log or echo any submitted identity token.
        return NotFound();
    }
}
