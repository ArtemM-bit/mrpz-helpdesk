using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Support.Api.Data;
using Support.Api.DTOs;

namespace Support.Api.Controllers;

// Надає клієнту список працівників підтримки для призначення на заявки.
[ApiController]
[Route("api/users")]
public sealed class UsersController(ITicketRepository ticketRepository) : ControllerBase
{
    /// <summary>Повертає працівників підтримки, доступних для призначення на заявки.</summary>
    /// <remarks>Результат містить лише працівників підтримки та сортується за fullName за зростанням.</remarks>
    /// <response code="200">Масив працівників підтримки з полями id та fullName.</response>
    [HttpGet("support")]
    [ProducesResponseType(typeof(IReadOnlyList<SupportUserResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupportUserResponse>>> GetSupportEmployees(
        CancellationToken cancellationToken)
    {
        var employees = await ticketRepository.GetSupportEmployeesAsync(cancellationToken);
        return Ok(employees);
    }
}
