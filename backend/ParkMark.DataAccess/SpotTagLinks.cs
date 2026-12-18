using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Enities;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess;

/// <summary>
/// Метки мест в таблице <c>parking_spot_tag</c> для одного контекста БД (ВР11). Помнит, какие метки каждого места
/// прочитаны в текущей транзакции, и перед сохранением записывает только разницу между ними и метками модели места: так
/// сохраняются метки места, добавленного к уже сохранённой парковке, и снятые метки, а метки, которые транзакция не
/// меняла, не перезаписываются — правка параллельной транзакции не теряется. Место, чьи метки транзакция не читала,
/// не трогается.
/// </summary>
internal sealed class SpotTagLinks(ParkMarkDbContext context)
{
    private readonly Dictionary<Guid, HashSet<SpotTag>> _loaded = [];

    /// <summary>
    /// Переносит метки мест из БД в модели мест и запоминает их. Место, метки которого уже прочитаны в этой
    /// транзакции, не перечитывается: его ещё не сохранённая правка меток остаётся в модели.
    /// </summary>
    public async Task LoadAsync(IEnumerable<ParkingSpot> spots, CancellationToken ct)
    {
        var unread = spots.Where(spot => !_loaded.ContainsKey(spot.Id)).ToArray();
        if (unread.Length == 0)
            return;

        var spotIds = unread.Select(spot => spot.Id).ToArray();
        var links = await context.Set<ParkingSpotTag>()
            .AsNoTracking()
            .Where(link => spotIds.Contains(link.SpotId))
            .Select(link => new { link.SpotId, link.SpotTagId })
            .ToListAsync(ct);
        var tagsBySpot = links.ToLookup(link => link.SpotId, link => link.SpotTagId);

        foreach (var spot in unread)
        {
            var tagsFromDb = tagsBySpot[spot.Id].ToHashSet();
            foreach (var tag in spot.SpotTags.Except(tagsFromDb).ToArray())
                spot.RemoveTag(tag);

            foreach (var tag in tagsFromDb)
                spot.AddTag(tag);

            _loaded[spot.Id] = tagsFromDb;
        }
    }

    /// <summary>
    /// Готовит к сохранению правки меток отслеживаемых мест: у нового места — все его метки, у прочитанного — разница
    /// с прочитанными метками, у удалённого — снятие прочитанных. Связь, которую за это время изменила другая
    /// транзакция, отклонит фиксацию, и сценарий повторится на свежих данных.
    /// </summary>
    public void StageChanges()
    {
        foreach (var entry in context.ChangeTracker.Entries<ParkingSpot>().ToArray())
        {
            var spot = entry.Entity;
            IReadOnlySet<SpotTag> before;
            if (entry.State == EntityState.Added)
                before = new HashSet<SpotTag>();
            else if (_loaded.TryGetValue(spot.Id, out var loaded))
                before = loaded;
            else
                continue;

            IReadOnlySet<SpotTag> after = entry.State == EntityState.Deleted
                ? new HashSet<SpotTag>()
                : spot.SpotTags.ToHashSet();
            context.Set<ParkingSpotTag>().RemoveRange(before.Except(after).Select(tag => Link(spot.Id, tag)));
            context.Set<ParkingSpotTag>().AddRange(after.Except(before).Select(tag => Link(spot.Id, tag)));
        }
    }

    /// <summary>Забывает прочитанные метки: транзакция закончилась, следующая читает их заново.</summary>
    public void Reset() => _loaded.Clear();

    private static ParkingSpotTag Link(Guid spotId, SpotTag tag) => new() { SpotId = spotId, SpotTagId = tag };
}
