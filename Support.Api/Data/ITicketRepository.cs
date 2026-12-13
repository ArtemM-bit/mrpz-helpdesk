using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Data;

// Контракт доступу до заявок, користувачів і коментарів для сервісів та контролерів.
public interface ITicketRepository
{
    // Додає заявку і зберігає її.
    Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default);

    // Завантажує заявку для читання за її ID.
    Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    // Завантажує заявку для подальшої зміни та збереження.
    Task<Ticket?> GetForAssignmentAsync(Guid id, CancellationToken cancellationToken = default);

    // Повертає список за фільтрами і напрямком сортування.
    Task<IReadOnlyList<Ticket>> SearchAsync(
        TicketSearchRequest search,
        CancellationToken cancellationToken = default);

    // Повертає всі категорії у форматі відповіді, відсортовані за назвою.
    Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CategoryResponse>>([]);

    // Повертає працівників підтримки за ID і повним іменем, відсортованих за ім'ям.
    Task<IReadOnlyList<SupportUserResponse>> GetSupportEmployeesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SupportUserResponse>>([]);

    // Повертає зведення для всіх категорій, включно з порожніми.
    Task<IReadOnlyList<CategoryStatisticsResponse>> GetCategoryStatisticsAsync(
        CancellationToken cancellationToken = default);

    // Повертає зведення для всіх визначених статусів, включно зі статусами без заявок.
    Task<IReadOnlyList<StatusStatisticsResponse>> GetStatusStatisticsAsync(
        CancellationToken cancellationToken = default);

    // Відбирає прострочені заявки відносно переданого часу. Типова реалізація повертає порожній список.
    Task<IReadOnlyList<Ticket>> GetOverdueAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Ticket>>([]);

    // Шукає користувача за ID для призначення або визначення автора.
    Task<User?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default);

    // Додає коментар і зберігає його.
    Task AddCommentAsync(TicketComment comment, CancellationToken cancellationToken = default);

    // Читає коментарі до вказаної заявки.
    Task<IReadOnlyList<TicketComment>> GetCommentsByTicketIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default);

    // Записує накопичені зміни сутностей.
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
