using System.Globalization;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Salles libres : calculées à partir des séances de l'emploi du temps en vigueur (semaines A / B, cours sur
/// plusieurs créneaux, cours communs), des jours sans cours et des signalements « en fait occupée ».
/// L'heure de référence est toujours celle de la faculté (Africa/Tunis), jamais celle de l'appareil.
/// </summary>
internal sealed partial class RoomService(
    TimetableDbContext db,
    IClassTimetableStore timetables,
    IRoomDayCache cache,
    IGroupLookup groups,
    IOptions<EduPageOptions> options,
    TimeProvider clock,
    ILogger<RoomService> logger) : IRoomCatalog
{
    // ======================= Lecture =======================

    public async Task<RoomsNowResponse> NowAsync(Guid userId, bool verified, CancellationToken ct)
    {
        var (date, time) = LocalNow();
        var version = await timetables.GetCurrentAsync(ct);
        if (version is null)
        {
            return new RoomsNowResponse(RoomDayStatus.NotSynced, date, Hhmm(time), null, null, null, [], [], false);
        }

        var periods = Periods(version);
        var closures = await ClosuresAsync(date, date, ct);
        var (status, period, closure) = RoomAvailability.StateAt(date, time, version.ValidFrom, version.ValidTo, periods, closures);
        var periodDto = period is null ? null : ToDto(period);
        if (status != RoomDayStatus.Open || period is null)
        {
            return new RoomsNowResponse(status, date, Hhmm(time), status == RoomDayStatus.BeforeHours ? periodDto : null, closure,
                version.FetchedAt, [], [], false);
        }

        var rooms = await VisibleRoomsAsync(ct);
        var occupancy = await OccupancyAsync(version, date, ct);
        var reports = await ReportsAsync(date, period.Number, ct);
        var favorites = await FavoritesAsync(userId, ct);
        var subjects = await SubjectsAtAsync(version, date, period, ct);

        var free = new List<FreeRoomDto>();
        var favs = new List<FavoriteRoomDto>();
        foreach (var room in rooms)
        {
            var count = reports.Count(r => r.RoomKey == room.Key);
            var timetableFree = RoomAvailability.IsFree(occupancy, room.Key, [period.Number]);
            var isFree = timetableFree && count < RoomAvailability.ReportsToMarkBusy;
            var until = RoomAvailability.FreeUntil(occupancy, room.Key, period, periods);
            if (isFree)
            {
                free.Add(new FreeRoomDto(ToDto(room), until is { } u ? Hhmm(u) : null, count,
                    reports.Any(r => r.RoomKey == room.Key && r.UserId == userId), favorites.Contains(room.Key)));
            }

            if (favorites.Contains(room.Key))
            {
                favs.Add(isFree
                    ? new FavoriteRoomDto(ToDto(room), true, until is { } fu ? Hhmm(fu) : null, null)
                    : new FavoriteRoomDto(ToDto(room), false,
                        timetableFree ? Hhmm(period.End) : Hhmm(RoomAvailability.BusyUntil(occupancy, room.Key, period, periods)),
                        timetableFree ? "Signalée occupée" : subjects.GetValueOrDefault(room.Key)));
            }
        }

        // Les plus longtemps libres d'abord (jusqu'à la fin de la journée en tête), puis par nom.
        var ordered = free
            .OrderByDescending(r => r.FreeUntil is null)
            .ThenByDescending(r => r.FreeUntil, StringComparer.Ordinal)
            .ThenBy(r => r.Room.Name, StringComparer.Ordinal)
            .ToList();
        return new RoomsNowResponse(RoomDayStatus.Open, date, Hhmm(time), periodDto, null, version.FetchedAt,
            favs.OrderBy(f => f.Room.Name, StringComparer.Ordinal).ToList(), ordered, verified && period.Start <= time);
    }

    public async Task<RoomsSearchResponse> SearchAsync(Guid userId, DateOnly date, int from, int to, string? building, RoomType? type,
        int? minCapacity, CancellationToken ct)
    {
        var version = await timetables.GetCurrentAsync(ct);
        if (version is null)
        {
            return new RoomsSearchResponse(RoomDayStatus.NotSynced, date, [], null, null, []);
        }

        var periods = Periods(version);
        var selected = periods.Where(p => p.Number >= Math.Min(from, to) && p.Number <= Math.Max(from, to)).ToList();
        if (selected.Count == 0)
        {
            throw new RoomException(400, "invalid_periods", "Créneaux inconnus.");
        }

        var closures = await ClosuresAsync(date, date, ct);
        var (status, _, closure) = RoomAvailability.StateAt(date, selected[0].Start, version.ValidFrom, version.ValidTo, periods, closures);
        var dtoPeriods = selected.Select(ToDto).ToList();
        if (status is RoomDayStatus.NoClassDay or RoomDayStatus.OutOfPeriod or RoomDayStatus.Closed)
        {
            return new RoomsSearchResponse(status, date, dtoPeriods, closure, version.FetchedAt, []);
        }

        var occupancy = await OccupancyAsync(version, date, ct);
        var favorites = await FavoritesAsync(userId, ct);
        var numbers = selected.Select(p => p.Number).ToList();
        var rooms = (await VisibleRoomsAsync(ct))
            .Where(r => building is null || string.Equals(r.EffectiveBuilding, building, StringComparison.OrdinalIgnoreCase))
            .Where(r => type is null || r.EffectiveType == type)
            .Where(r => minCapacity is null || (r.Capacity ?? 0) >= minCapacity)
            .Where(r => RoomAvailability.IsFree(occupancy, r.Key, numbers))
            .Select(r =>
            {
                var until = RoomAvailability.FreeUntil(occupancy, r.Key, selected[^1], periods);
                return new FreeRoomDto(ToDto(r), until is { } u ? Hhmm(u) : null, 0, false, favorites.Contains(r.Key));
            })
            .OrderByDescending(r => r.IsFavorite).ThenByDescending(r => r.FreeUntil is null)
            .ThenByDescending(r => r.FreeUntil, StringComparer.Ordinal).ThenBy(r => r.Room.Name, StringComparer.Ordinal)
            .ToList();
        return new RoomsSearchResponse(RoomDayStatus.Open, date, dtoPeriods, null, version.FetchedAt, rooms);
    }

    public async Task<RoomFiltersResponse> FiltersAsync(CancellationToken ct)
    {
        var (today, _) = LocalNow();
        var version = await timetables.GetCurrentAsync(ct);
        var rooms = await VisibleRoomsAsync(ct);
        var buildings = rooms.Select(r => r.EffectiveBuilding).OfType<string>().Distinct().Order(StringComparer.Create(new CultureInfo("fr-FR"), false)).ToList();
        var types = rooms.Select(r => r.EffectiveType).Distinct().Order().ToList();
        return new RoomFiltersResponse(buildings, types, version is null ? [] : Periods(version).Select(ToDto).ToList(),
            version?.ValidFrom, version?.ValidTo, today, version?.FetchedAt,
            rooms.OrderBy(r => r.Name, StringComparer.Create(new CultureInfo("fr-FR"), true)).Select(ToDto).ToList());
    }

    public async Task<RoomDetailResponse> DetailAsync(Guid userId, bool verified, string key, DateOnly? week, CancellationToken ct)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Key == key && !r.Hidden, ct)
            ?? throw new RoomException(404, "room_not_found", "Salle introuvable.");
        var (today, time) = LocalNow();
        var version = await timetables.GetCurrentAsync(ct)
            ?? throw new RoomException(404, "timetable_not_synced", "L'emploi du temps n'est pas encore disponible.");

        var periods = Periods(version);
        var monday = WeekParity.MondayOf(week ?? today);
        var parity = WeekParity.Of(monday, version.WeekAnchor, version.ParityInverted);
        var closures = await ClosuresAsync(monday, monday.AddDays(5), ct);
        var sessions = await RoomSessionsAsync(version.Id, key, ct);
        var classNames = (await groups.ListSelectableAsync(ct)).ToDictionary(g => g.EdupageId, g => g.FullName, StringComparer.Ordinal);

        var days = Enumerable.Range(0, 6).Select(i =>
        {
            var date = monday.AddDays(i);
            var inPeriod = (version.ValidFrom is null || date >= version.ValidFrom) && (version.ValidTo is null || date <= version.ValidTo);
            var closure = closures.FirstOrDefault(c => c.Covers(date))?.Label;
            var ofDay = inPeriod && closure is null
                ? sessions.Where(s => s.Day == i + 1 && s.Weeks.Includes(parity)).OrderBy(s => s.StartTime)
                    .Select(s => new RoomSessionDto(Hhmm(s.StartTime), Hhmm(s.EndTime), s.StartPeriod, s.EndPeriod, s.Subject, s.Kind, s.Teachers,
                        s.Classes.Select(c => classNames.GetValueOrDefault(c.ClassEdupageId) ?? c.ClassEdupageId).Distinct().Order(StringComparer.Ordinal).ToList(),
                        s.Weeks))
                    .ToList()
                : [];
            return new RoomDayDto(date, i + 1, inPeriod && closure is null, closure, ofDay);
        }).ToList();

        // Maintenant : la salle est-elle libre, et peut-on la signaler ?
        var todayClosures = await ClosuresAsync(today, today, ct);
        var (status, period, _) = RoomAvailability.StateAt(today, time, version.ValidFrom, version.ValidTo, periods, todayClosures);
        var nowDto = new RoomNowDto(status, period is null ? null : ToDto(period), false, 0, false, false);
        if (status == RoomDayStatus.Open && period is not null)
        {
            var occupancy = await OccupancyAsync(version, today, ct);
            var reports = (await ReportsAsync(today, period.Number, ct)).Where(r => r.RoomKey == key).ToList();
            var timetableFree = RoomAvailability.IsFree(occupancy, key, [period.Number]);
            nowDto = new RoomNowDto(status, ToDto(period), timetableFree && reports.Count < RoomAvailability.ReportsToMarkBusy, reports.Count,
                reports.Any(r => r.UserId == userId), verified && timetableFree && period.Start <= time);
        }

        var isFavorite = await db.RoomFavorites.AnyAsync(f => f.UserId == userId && f.RoomKey == key, ct);
        return new RoomDetailResponse(ToDto(room), isFavorite, version.FetchedAt, monday, parity, today, periods.Select(ToDto).ToList(), days, nowDto);
    }

    // ======================= Favoris et signalements =======================

    public async Task SetFavoriteAsync(Guid userId, string key, bool on, CancellationToken ct)
    {
        var existing = await db.RoomFavorites.FirstOrDefaultAsync(f => f.UserId == userId && f.RoomKey == key, ct);
        if (on && existing is null)
        {
            if (!await db.Rooms.AnyAsync(r => r.Key == key && !r.Hidden, ct)) throw new RoomException(404, "room_not_found", "Salle introuvable.");
            if (await db.RoomFavorites.CountAsync(f => f.UserId == userId, ct) >= RoomAvailability.MaxFavorites)
            {
                throw new RoomException(409, "too_many_favorites", $"{RoomAvailability.MaxFavorites} salles épinglées au plus.");
            }

            db.RoomFavorites.Add(new RoomFavoriteRecord { UserId = userId, RoomKey = key, CreatedAt = clock.GetUtcNow() });
        }
        else if (!on && existing is not null)
        {
            db.RoomFavorites.Remove(existing);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// « En fait occupée » : uniquement pendant le créneau en cours, pour une salle libre selon l'emploi du temps ;
    /// vaut jusqu'à la fin du créneau ; 10 par compte et par jour ; un seul par compte, salle et créneau.
    /// </summary>
    public async Task<RoomNowDto> ReportAsync(Guid userId, string key, CancellationToken ct)
    {
        var (date, time) = LocalNow();
        var version = await timetables.GetCurrentAsync(ct) ?? throw new RoomException(409, "timetable_not_synced", "Emploi du temps indisponible.");
        if (!await db.Rooms.AnyAsync(r => r.Key == key && !r.Hidden, ct)) throw new RoomException(404, "room_not_found", "Salle introuvable.");
        var periods = Periods(version);
        var (status, period, _) = RoomAvailability.StateAt(date, time, version.ValidFrom, version.ValidTo, periods, await ClosuresAsync(date, date, ct));
        if (status != RoomDayStatus.Open || period is null || period.Start > time)
        {
            throw new RoomException(409, "no_current_period", "On ne peut signaler une salle que pendant un créneau de cours.");
        }

        var occupancy = await OccupancyAsync(version, date, ct);
        if (!RoomAvailability.IsFree(occupancy, key, [period.Number]))
        {
            throw new RoomException(409, "room_busy", "Cette salle est déjà occupée selon l'emploi du temps.");
        }

        var already = await db.RoomReports.AnyAsync(r => r.RoomKey == key && r.UserId == userId && r.Date == date && r.Period == period.Number, ct);
        if (!already)
        {
            if (await db.RoomReports.CountAsync(r => r.UserId == userId && r.Date == date, ct) >= RoomAvailability.DailyReportsPerUser)
            {
                throw new RoomException(429, "report_limit", $"{RoomAvailability.DailyReportsPerUser} signalements par jour au plus.");
            }

            db.RoomReports.Add(new RoomReportRecord
            {
                Id = Guid.CreateVersion7(clock.GetUtcNow()), RoomKey = key, UserId = userId, Date = date, Period = period.Number,
                CreatedAt = clock.GetUtcNow(), ExpiresAt = ToUtc(date, period.End),
            });
            await db.SaveChangesAsync(ct);
            LogReported(key, period.Number);
        }

        var count = await db.RoomReports.CountAsync(r => r.RoomKey == key && r.Date == date && r.Period == period.Number && r.ExpiresAt > clock.GetUtcNow(), ct);
        return new RoomNowDto(status, ToDto(period), count < RoomAvailability.ReportsToMarkBusy, count, true, true);
    }

    public async Task CancelReportAsync(Guid userId, string key, CancellationToken ct)
    {
        var (date, _) = LocalNow();
        await db.RoomReports.Where(r => r.RoomKey == key && r.UserId == userId && r.Date == date && r.ExpiresAt > clock.GetUtcNow())
            .ExecuteDeleteAsync(ct);
    }

    // ======================= Administration =======================

    public async Task<IReadOnlyList<AdminRoomDto>> AdminListAsync(CancellationToken ct)
    {
        var version = await timetables.GetCurrentAsync(ct);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (version is not null)
        {
            foreach (var s in await db.Sessions.AsNoTracking().Where(s => s.VersionId == version.Id).Select(s => s.Rooms).ToListAsync(ct))
            {
                foreach (var key in s.Select(RoomNames.Key).Distinct()) counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }

        return (await db.Rooms.AsNoTracking().ToListAsync(ct))
            .OrderBy(r => r.Name, StringComparer.Create(new CultureInfo("fr-FR"), true))
            .Select(r => new AdminRoomDto(r.Key, r.Name, r.EdupageId, r.AutoBuilding, r.AutoType, r.AutoFloor, r.Building, r.Type, r.Floor,
                r.Capacity, r.Hidden, r.AdminUpdatedAt, r.AdminUpdatedBy, counts.GetValueOrDefault(r.Key), r.LastSeenAt))
            .ToList();
    }

    public async Task UpdateAsync(string key, UpdateRoomRequest request, string adminName, CancellationToken ct)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Key == key, ct) ?? throw new RoomException(404, "room_not_found", "Salle introuvable.");
        if (request.Capacity is < 0 or > 2000) throw new RoomException(400, "invalid_capacity", "Capacité invalide.");
        if (request.Floor is < -3 or > 30) throw new RoomException(400, "invalid_floor", "Étage invalide.");
        room.Building = string.IsNullOrWhiteSpace(request.Building) ? null : request.Building.Trim();
        room.Type = request.Type;
        room.Floor = request.Floor;
        room.Capacity = request.Capacity;
        room.Hidden = request.Hidden;
        room.AdminUpdatedAt = clock.GetUtcNow();
        room.AdminUpdatedBy = adminName;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Revient aux valeurs déduites du nom (la capacité et le masquage sont conservés).</summary>
    public async Task ResetAsync(string key, string adminName, CancellationToken ct)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Key == key, ct) ?? throw new RoomException(404, "room_not_found", "Salle introuvable.");
        room.Building = null;
        room.Type = null;
        room.Floor = null;
        room.AdminUpdatedAt = clock.GetUtcNow();
        room.AdminUpdatedBy = adminName;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Met à jour le catalogue depuis EduPage (table « classrooms ») et les salles citées par les séances.
    /// Clé = nom normalisé : une nouvelle année (nouveaux identifiants EduPage) garde favoris, corrections et
    /// signalements. Seules les valeurs déduites (Auto…) sont recalculées.
    /// </summary>
    public async Task<int> SyncCatalogAsync(IEnumerable<(string? EdupageId, string KeyName, string DisplayName)> rooms, bool complete, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var incoming = rooms.Where(r => !string.IsNullOrWhiteSpace(r.KeyName))
            .GroupBy(r => RoomNames.Key(r.KeyName)).Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First());
        var existing = await db.Rooms.Where(r => incoming.Keys.Contains(r.Key)).ToDictionaryAsync(r => r.Key, ct);
        foreach (var (key, (edupageId, _, name)) in incoming)
        {
            var guess = RoomRules.Guess(name);
            if (!existing.TryGetValue(key, out var room))
            {
                room = new RoomRecord { Key = key, FirstSeenAt = now };
                db.Rooms.Add(room);
            }

            room.Name = RoomNames.Display(name);
            room.EdupageId = edupageId;
            room.AutoBuilding = guess.Building;
            room.AutoType = guess.Type;
            room.AutoFloor = guess.Floor;
            room.LastSeenAt = now;
        }

        await db.SaveChangesAsync(ct);
        if (complete)
        {
            // Fiches disparues d'EduPage : retirées, sauf si l'admin les a corrigées ou si quelqu'un les a épinglées.
            var keys = incoming.Keys.ToList();
            await db.Rooms.Where(r => !keys.Contains(r.Key) && r.AdminUpdatedAt == null && !db.RoomFavorites.Any(f => f.RoomKey == r.Key))
                .ExecuteDeleteAsync(ct);
        }

        return incoming.Count;
    }

    /// <summary>Catalogue vide (flag activé après la dernière synchro) : construit à partir des séances en vigueur.</summary>
    private async Task EnsureCatalogAsync(CancellationToken ct)
    {
        if (await db.Rooms.AnyAsync(ct)) return;
        var version = await timetables.GetCurrentAsync(ct);
        if (version is null) return;
        var names = (await db.Sessions.AsNoTracking().Where(s => s.VersionId == version.Id).Select(s => s.Rooms).ToListAsync(ct))
            .SelectMany(r => r).Distinct().Select(n => ((string?)null, n, n));
        await SyncCatalogAsync(names, complete: false, ct);
    }

    // ======================= Jours sans cours =======================

    public async Task<IReadOnlyList<ClosureDto>> ListClosuresAsync(CancellationToken ct) =>
        (await db.Closures.AsNoTracking().OrderBy(c => c.StartDate).ToListAsync(ct))
            .Select(c => new ClosureDto(c.Id, c.Label, c.StartDate, c.EndDate, c.CreatedBy, c.CreatedAt)).ToList();

    public async Task<ClosureDto> AddClosureAsync(ClosureRequest request, string adminName, CancellationToken ct)
    {
        var label = (request.Label ?? string.Empty).Trim();
        if (label.Length is < 3 or > 120) throw new RoomException(400, "invalid_label", "Donne un libellé (3 à 120 caractères).");
        if (request.EndDate < request.StartDate) throw new RoomException(400, "invalid_dates", "La date de fin précède la date de début.");
        if (request.EndDate.DayNumber - request.StartDate.DayNumber > 120) throw new RoomException(400, "invalid_dates", "120 jours au plus.");
        var record = new ClosureRecord
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()), Label = label, StartDate = request.StartDate, EndDate = request.EndDate,
            CreatedBy = adminName, CreatedAt = clock.GetUtcNow(),
        };
        db.Closures.Add(record);
        await db.SaveChangesAsync(ct);
        return new ClosureDto(record.Id, record.Label, record.StartDate, record.EndDate, record.CreatedBy, record.CreatedAt);
    }

    public async Task<bool> DeleteClosureAsync(Guid id, CancellationToken ct) =>
        await db.Closures.Where(c => c.Id == id).ExecuteDeleteAsync(ct) > 0;

    // ======================= Utilitaires =======================

    private (DateOnly Date, TimeOnly Time) LocalNow()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), options.Value.Sync.ResolveTimeZone());
        return (DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime));
    }

    private DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var zone = options.Value.Sync.ResolveTimeZone();
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    private static IReadOnlyList<DayPeriod> Periods(TimetableVersionInfo version) =>
        version.Periods.Select(p => new DayPeriod(p.Number, p.Start, p.End)).OrderBy(p => p.Start).ToList();

    private async Task<List<RoomRecord>> VisibleRoomsAsync(CancellationToken ct)
    {
        await EnsureCatalogAsync(ct);
        return await db.Rooms.AsNoTracking().Where(r => !r.Hidden).ToListAsync(ct);
    }

    private async Task<List<Closure>> ClosuresAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        (await db.Closures.AsNoTracking().Where(c => c.StartDate <= to && c.EndDate >= from).ToListAsync(ct))
            .Select(c => new Closure(c.Id, c.Label, c.StartDate, c.EndDate)).ToList();

    private async Task<HashSet<string>> FavoritesAsync(Guid userId, CancellationToken ct) =>
        (await db.RoomFavorites.AsNoTracking().Where(f => f.UserId == userId).Select(f => f.RoomKey).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

    private async Task<List<RoomReportRecord>> ReportsAsync(DateOnly date, int period, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.RoomReports.AsNoTracking().Where(r => r.Date == date && r.Period == period && r.ExpiresAt > now).ToListAsync(ct);
    }

    /// <summary>Occupation d'une journée (cache Redis par version et par date ; Redis en panne : calcul en base).</summary>
    private async Task<IReadOnlyDictionary<string, SortedSet<int>>> OccupancyAsync(TimetableVersionInfo version, DateOnly date, CancellationToken ct)
    {
        var cached = await cache.GetAsync(version.Id, date);
        if (cached is not null)
        {
            return cached.ToDictionary(kv => kv.Key, kv => new SortedSet<int>(kv.Value), StringComparer.Ordinal);
        }

        var dayOfWeek = ((int)date.DayOfWeek + 6) % 7 + 1; // lundi = 1
        var rows = await db.Sessions.AsNoTracking().Where(s => s.VersionId == version.Id && s.Day == dayOfWeek)
            .Select(s => new { s.StartPeriod, s.EndPeriod, s.Weeks, s.Rooms }).ToListAsync(ct);
        var uses = rows.Select(r => new RoomUse(r.StartPeriod, r.EndPeriod, r.Weeks, r.Rooms.Select(RoomNames.Key).Distinct().ToList()));
        var occupancy = RoomAvailability.Occupancy(uses, WeekParity.Of(date, version.WeekAnchor, version.ParityInverted));
        await cache.SetAsync(version.Id, date, occupancy.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.Ordinal));
        return occupancy;
    }

    /// <summary>Matière en cours dans chaque salle occupée (affichée pour les favoris).</summary>
    private async Task<Dictionary<string, string>> SubjectsAtAsync(TimetableVersionInfo version, DateOnly date, DayPeriod period, CancellationToken ct)
    {
        var dayOfWeek = ((int)date.DayOfWeek + 6) % 7 + 1;
        var parity = WeekParity.Of(date, version.WeekAnchor, version.ParityInverted);
        var rows = await db.Sessions.AsNoTracking()
            .Where(s => s.VersionId == version.Id && s.Day == dayOfWeek && s.StartPeriod <= period.Number && s.EndPeriod >= period.Number)
            .Select(s => new { s.Subject, s.Weeks, s.Rooms }).ToListAsync(ct);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var r in rows.Where(r => r.Weeks.Includes(parity)))
        {
            foreach (var key in r.Rooms.Select(RoomNames.Key)) result.TryAdd(key, r.Subject);
        }

        return result;
    }

    private async Task<List<TimetableSessionRecord>> RoomSessionsAsync(Guid versionId, string key, CancellationToken ct)
    {
        var all = await db.Sessions.AsNoTracking().Include(s => s.Classes).Where(s => s.VersionId == versionId && s.Rooms.Count > 0).ToListAsync(ct);
        return all.Where(s => s.Rooms.Any(r => RoomNames.Key(r) == key)).ToList();
    }

    private static RoomDto ToDto(RoomRecord r) => new(r.Key, r.Name, r.EffectiveBuilding, r.EffectiveType, r.EffectiveFloor, r.Capacity);

    private static RoomPeriodDto ToDto(DayPeriod p) => new(p.Number, Hhmm(p.Start), Hhmm(p.End));

    private static string Hhmm(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

    [LoggerMessage(Level = LogLevel.Information, Message = "Salle {Room} signalée occupée (créneau {Period}).")]
    private partial void LogReported(string room, int period);
}
