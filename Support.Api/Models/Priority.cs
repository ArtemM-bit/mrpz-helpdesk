namespace Support.Api.Models;

// Рівні терміновості. Порядок визначає числові значення від Low (0) до Critical (3), які використовує API.
public enum Priority
{
    Low,
    Medium,
    High,
    Critical
}
