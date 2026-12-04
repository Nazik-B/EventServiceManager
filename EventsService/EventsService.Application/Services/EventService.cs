using System.ComponentModel.DataAnnotations;
using EventsService.Domain.Entities;
using EventsService.Application.Dto;
using EventsService.Domain.Exceptions;
using EventsService.Application.Abstractions;
using EventsService.Application.Caching;
using EventsService.Application.Repositories;
using Microsoft.Extensions.Options;

namespace EventsService.Application.Services;

public class EventService : IEventService
{
    private const int TopEventsCount = 10;

    private readonly IEventRepository _eventRepository;
    private readonly ICacheService _cache;
    private readonly CacheOptions _cacheOptions;

    public EventService(
        IEventRepository eventRepository,
        ICacheService cache,
        IOptions<CacheOptions> cacheOptions)
    {
        _eventRepository = eventRepository;
        _cache = cache;
        _cacheOptions = cacheOptions.Value;
    }

    public async Task<PaginatedResult<EventResponse>> GetAllAsync(
        string? title,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize)
    {
        if (page < 1)
        {
            page = 1;
        }

        if (pageSize < 1)
        {
            pageSize = 10;
        }

        var result = await _eventRepository.GetPagedAsync(
            title,
            from,
            to,
            page,
            pageSize);

        return new PaginatedResult<EventResponse>
        {
            TotalCount = result.TotalCount,
            Items = result.Items.Select(MapToResponse).ToList(),
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<EventResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var key = CacheKeys.Event(id);

        var cached = await _cache.GetAsync<EventResponse>(key, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var eventItem = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (eventItem is null)
        {
            return null;
        }

        var response = MapToResponse(eventItem);
        await _cache.SetAsync(key, response, TimeSpan.FromSeconds(_cacheOptions.EventTtlSeconds), cancellationToken);

        return response;
    }

    public async Task<IReadOnlyList<EventResponse>> GetTopAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAsync<List<EventResponse>>(CacheKeys.TopEvents, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var items = await _eventRepository.GetTopBySalesAsync(TopEventsCount, cancellationToken);
        var response = items.Select(MapToResponse).ToList();

        await _cache.SetAsync(CacheKeys.TopEvents, response, TimeSpan.FromSeconds(_cacheOptions.TopEventsTtlSeconds), cancellationToken);

        return response;
    }

    public async Task<EventResponse> CreateAsync(CreateEventRequest request)
    {
        ValidateDates(request.StartAt, request.EndAt);

        var eventItem = Event.Create(
            Guid.NewGuid(),
            request.Title,
            request.Description,
            request.StartAt!.Value,
            request.EndAt!.Value,
            request.TotalSeats!.Value);

        await _eventRepository.AddAsync(eventItem);
        await _eventRepository.SaveChangesAsync();

        // events:top10 is not invalidated: the ranking refreshes by TTL only.
        return MapToResponse(eventItem);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateEventRequest request)
    {
        var existing = await _eventRepository.GetByIdTrackedAsync(id);

        if (existing is null)
        {
            return false;
        }

        ValidateDates(request.StartAt, request.EndAt);

        existing.Title = request.Title;
        existing.Description = request.Description;
        existing.StartAt = request.StartAt!.Value;
        existing.EndAt = request.EndAt!.Value;

        await _eventRepository.SaveChangesAsync();
        await InvalidateEventAsync(id);

        return true;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var existing = await _eventRepository.GetByIdTrackedAsync(id);

        if (existing is null)
        {
            return false;
        }

        _eventRepository.Delete(existing);
        await _eventRepository.SaveChangesAsync();
        await InvalidateEventAsync(id);

        return true;
    }

    public async Task<bool> TryReserveSeatAsync(Guid eventId)
    {
        var eventItem = await _eventRepository.GetByIdTrackedAsync(eventId);

        if (eventItem is null)
        {
            throw new NotFoundException(
                $"Event with id {eventId} was not found");
        }

        var reserved = eventItem.TryReserveSeats();

        if (reserved)
        {
            await _eventRepository.SaveChangesAsync();
            await InvalidateEventAsync(eventId);
        }

        return reserved;
    }

    public async Task<bool> ReleaseSeatAsync(Guid eventId)
    {
        var eventItem = await _eventRepository.GetByIdTrackedAsync(eventId);

        if (eventItem is null)
        {
            return false;
        }

        eventItem.ReleaseSeats();

        await _eventRepository.SaveChangesAsync();
        await InvalidateEventAsync(eventId);

        return true;
    }

    private async Task InvalidateEventAsync(Guid id)
    {
        await _cache.RemoveAsync(CacheKeys.Event(id));
    }

    private static EventResponse MapToResponse(Event eventItem) => new()
    {
        Id = eventItem.Id,
        Title = eventItem.Title,
        Description = eventItem.Description,
        StartAt = eventItem.StartAt,
        EndAt = eventItem.EndAt,
        TotalSeats = eventItem.TotalSeats,
        AvailableSeats = eventItem.AvailableSeats
    };

    private static void ValidateDates(DateTime? startAt, DateTime? endAt)
    {
        if (startAt.HasValue && endAt.HasValue && endAt <= startAt)
        {
            throw new ValidationException(
                "EndAt must be later than StartAt");
        }
    }
}