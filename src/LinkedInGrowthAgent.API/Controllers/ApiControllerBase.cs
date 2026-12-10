using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;

namespace LinkedInGrowthAgent.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult<ApiResponse<T>> OkResponse<T>(T data, string message = "Success")
    {
        var cid = HttpContext.Items["CorrelationId"]?.ToString();
        return Ok(ApiResponse<T>.Ok(data, message, cid));
    }
}
