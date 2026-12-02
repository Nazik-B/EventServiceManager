using EventsService.Application.Repositories;
using EventsService.Domain.Entities;

namespace EventsService.Tests;

public sealed class SpyEventRepository : IEventRepository
{
    public int GetByIdCalls { get; private set; }
    public int GetTopCalls { get; private set; }
    public CancellationToken? GetByIdToken { get; private set; }
    public CancellationToken? GetTopToken { get; private set; }

    public Task<Event?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        GetByIdCalls++;
        GetByIdToken = cancellationToken;
        return Task.FromResult<Event?>(null);
    }

    public Task<IReadOnlyList<Event>> GetTopBySalesAsync(int count, CancellationToken cancellationToken = default)
    {
        GetTopCalls++;
        GetTopToken = cancellationToken;
        return Task.FromResult<IReadOnlyList<Event>>(Array.Empty<Event>());
    }

    public Task<(IReadOnlyList<Event> Items, int TotalCount)> GetPagedAsync(
        string? title, DateTime? from, DateTime? to, int page, int pageSize)
        => throw new NotSupportedException();

    public Task<Event?> GetByIdTrackedAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task AddAsync(Event eventItem) => throw new NotSupportedException();

    public void Delete(Event eventItem) => throw new NotSupportedException();

    public Task<int> SaveChangesAsync() => throw new NotSupportedException();
}