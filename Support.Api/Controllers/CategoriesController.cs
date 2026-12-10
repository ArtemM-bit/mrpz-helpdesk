using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Support.Api.Data;
using Support.Api.DTOs;

namespace Support.Api.Controllers;

// Надає клієнту доступні категорії для створення та фільтрації заявок.
[ApiController]
[Route("api/categories")]
public sealed class CategoriesController(ITicketRepository ticketRepository) : ControllerBase
{
    /// <summary>Повертає всі доступні категорії заявок.</summary>
    /// <remarks>Категорії сортуються за назвою за зростанням. Якщо записів немає, повертається порожній масив.</remarks>
    /// <response code="200">Масив категорій із полями ID та name.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var categories = await ticketRepository.GetCategoriesAsync(cancellationToken);
        return Ok(categories);
    }
}
