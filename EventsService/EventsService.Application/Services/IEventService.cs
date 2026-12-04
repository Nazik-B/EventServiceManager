using EventsService.Application.Dto;

namespace EventsService.Application.Services;

public interface IEventService
{
    Task<PaginatedResult<EventResponse>> GetAllAsync(
        string? title,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize);

    Task<EventResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EventResponse>> GetTopAsync(CancellationToken cancellationToken = default);

    Task<EventResponse> CreateAsync(CreateEventRequest request);

    Task<bool> UpdateAsync(Guid id, UpdateEventRequest request);

    Task<bool> DeleteAsync(Guid id);

    Task<bool> TryReserveSeatAsync(Guid eventId);

    Task<bool> ReleaseSeatAsync(Guid eventId);
}