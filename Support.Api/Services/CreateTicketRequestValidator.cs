using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Перевіряє дані для створення заявки та готує нормалізований запит.
public sealed class CreateTicketRequestValidator(SupportDbContext dbContext)
{
    // Перевіряє довжину тексту, наявність категорії та допустимість пріоритету за один виклик.
    public async Task<CreateTicketRequestValidationResult> ValidateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, List<string>>();
        // обрізання пробілів по краях.
        var title = request.Title?.Trim();
        var description = request.Description?.Trim();
        // перевіряємо довжину
        if (string.IsNullOrEmpty(title))
        {
            AddError(nameof(CreateTicketRequest.Title), "Заголовок є обов'язковим.");
        }
        else if (title.Length > 150)
        {
            AddError(nameof(CreateTicketRequest.Title), "Заголовок має містити не більше 150 символів.");
        }

        if (string.IsNullOrEmpty(description))
        {
            AddError(nameof(CreateTicketRequest.Description), "Опис є обов'язковим.");
        }
        else if (description.Length > 4000)
        {
            AddError(nameof(CreateTicketRequest.Description), "Опис має містити не більше 4000 символів.");
        }

        // AnyAsync повертає true, якщо в БД є хоча б одна категорія з переданим ID.
        if (!await dbContext.Categories.AnyAsync(category => category.Id == request.CategoryId, cancellationToken))
        {
            AddError(nameof(CreateTicketRequest.CategoryId), "Вказано невідому категорію.");
        }

        if (!Enum.IsDefined(request.Priority))
        {
            AddError(nameof(CreateTicketRequest.Priority), "Вказано непідтримуваний пріоритет.");
        }

        var fieldErrors = errors.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.ToArray());
        // Повертаємо очищений запит лише тоді, коли всі поля пройшли перевірку.
        var normalizedRequest = fieldErrors.Count == 0
            ? request with { Title = title!, Description = description! }
            : null;

        return new CreateTicketRequestValidationResult(normalizedRequest, fieldErrors);

        // Додає повідомлення до списку помилок відповідного поля.
        void AddError(string field, string message)
        {
            if (!errors.TryGetValue(field, out var messages))
            {
                messages = [];
                errors.Add(field, messages);
            }

            messages.Add(message);
        }
    }
}

// Підсумок перевірки: нормалізований запит у разі успіху або помилки за полями.
public sealed record CreateTicketRequestValidationResult(
    CreateTicketRequest? NormalizedRequest,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
