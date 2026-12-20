using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Mappings;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Проверяет карту парковки <see cref="IParkingMapCoordinator"/>: этажи и места, что подходит пользователю и что его,
/// вместимость N, кого видит администратор и как выглядит скрытое закрепление.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ParkingMapCoordinatorTests(PostgresDatabase database)
{
    /// <summary>
    /// Проверяет, что карта показывает парковку, время сервера, этажи и места со статусом, признаком закрытия и
    /// метками места: постоянный GUID справочника, код и подпись.
    /// </summary>
    [Fact]
    public async Task MapShowsFloorsAndSpotsWithStatusClosureAndTags()
    {
        var disability = new ParkingSpot("A1", [SpotTag.Invalid]);
        var charging = new ParkingSpot("A2", [SpotTag.ElectricVehicleCharging]);
        var closed = new ParkingSpot("A3", initialStatus: SpotStatus.Unavailable);
        await using var host = await CoordinationTestHost.StartAsync(
            database, initialSpots: [disability, charging, closed]);
        var user = await host.RegisterAsync("EMP001");
        host.Time.Advance(TimeSpan.FromMinutes(7));

        var result = await host.GetMapAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var map = result.Data!;
        Assert.Equal(host.ParkingId, map.ParkingId);
        Assert.Equal(CoordinationTestHost.ParkingName, map.Name);
        Assert.Equal(CoordinationTestHost.StartTime.AddMinutes(7), map.ServerTime);
        var floor = Assert.Single(map.Floors);
        Assert.Equal("0", floor.Number);
        Assert.Equal(new[] { "A1", "A2", "A3" }, floor.Spots.Select(s => s.Number));
        Assert.Equal(
            new[] { new SpotPropertyView(
                LookupMapping.SpotTagId(SpotTag.Invalid), "Invalid", "Место для людей с инвалидностью") },
            floor.Spots[0].Properties);
        Assert.Equal(
            new[] { new SpotPropertyView(
                LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging), "ElectricVehicleCharging", "Зарядное место") },
            floor.Spots[1].Properties);
        Assert.Equal(SpotStatus.Free, floor.Spots[0].Status);
        Assert.True(floor.Spots[0].IsActive);
        Assert.Equal(SpotStatus.Unavailable, floor.Spots[2].Status);
        Assert.False(floor.Spots[2].IsActive);
    }

    /// <summary>
    /// Проверяет, что идентификатор метки места на карте — GUID строки справочника <c>spot_tag</c> в БД, у каждой
    /// метки свой и постоянный.
    /// </summary>
    [Fact]
    public async Task SpotTagIdIsTheGuidOfItsLookupRow()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid, SpotTag.ElectricVehicleCharging]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");
        Dictionary<string, Guid> rows;
        await using (var scope = host.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ParkMarkDbContext>();
            rows = (await context.Database
                    .SqlQuery<SpotTagRow>($"SELECT id AS \"Id\", code AS \"Code\" FROM spot_tag")
                    .ToListAsync())
                .ToDictionary(row => row.Code, row => row.Id);
        }

        var properties = (await host.GetSpotAsync(user.Id, spot.Id)).Properties;

        Assert.Equal(rows["invalid"], LookupMapping.SpotTagId(SpotTag.Invalid));
        Assert.Equal(rows["electric_vehicle_charging"], LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging));
        Assert.Equal(
            new[] { rows["invalid"], rows["electric_vehicle_charging"] },
            properties.Select(property => property.Id));
    }

    /// <summary>
    /// Проверяет (ВР11), что место с метками, добавленное на этаже к уже сохранённой парковке, после перечитывания
    /// несёт свои метки: карта их показывает, и место не подходит сотруднику без метки инвалидности.
    /// </summary>
    [Fact]
    public async Task SpotAddedToSavedParkingKeepsItsTags()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var user = await host.RegisterAsync("EMP001");

        var spotId = await host.AddSpotAsync(spot =>
        {
            spot.AddTag(SpotTag.Invalid);
            spot.AddTag(SpotTag.ElectricVehicleCharging);
        });

        var spot = await host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(
            new[] { LookupMapping.SpotTagId(SpotTag.Invalid), LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging) }
                .Order(),
            spot.Properties.Select(property => property.Id).Order());
        Assert.False(spot.AvailableForMe);
    }

    /// <summary>
    /// Проверяет (ВР11), что метки сохранённого места синхронизируются при каждом сохранении: снятая метка после
    /// перечитывания отсутствует, добавленная — есть.
    /// </summary>
    [Fact]
    public async Task TagChangesOfSavedSpotArePersisted()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");

        await host.SeedAsync(async services =>
        {
            var saved = await services.GetRequiredService<IParkingRepository>().GetParkingSpotByIdAsync(spot.Id)
                ?? throw new InvalidOperationException("Места нет в базе.");
            saved.RemoveTag(SpotTag.Invalid);
            saved.AddTag(SpotTag.ElectricVehicleCharging);
        });

        var reread = await host.GetSpotAsync(user.Id, spot.Id);
        Assert.Equal(
            new[] { LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging) },
            reread.Properties.Select(property => property.Id));
        Assert.True(reread.AvailableForMe);
    }

    /// <summary>
    /// Проверяет (ВР11), что транзакция, которая только прочитала место, при фиксации не возвращает метку, снятую
    /// параллельной транзакцией: записывается только своя правка меток, а не всё прочитанное.
    /// </summary>
    [Fact]
    public async Task TagRemovedConcurrentlyIsNotRestoredByTransactionThatOnlyReadTheSpot()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");
        await using var reader = host.CreateScope();
        var unitOfWork = reader.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync();
        await reader.ServiceProvider.GetRequiredService<IParkingRepository>().GetByIdAsync(host.ParkingId);

        await host.SeedAsync(async services =>
            (await services.GetRequiredService<IParkingRepository>().GetParkingSpotByIdAsync(spot.Id))!
                .RemoveTag(SpotTag.Invalid));
        var commit = await unitOfWork.CommitAsync();

        Assert.Equal(CommitResult.Succeeded, commit);
        Assert.Empty((await host.GetSpotAsync(user.Id, spot.Id)).Properties);
    }

    /// <summary>
    /// Проверяет (ВР11), что повторное чтение места в той же транзакции не отменяет ещё не сохранённую правку его
    /// меток: снятая метка после фиксации отсутствует.
    /// </summary>
    [Fact]
    public async Task RereadingSpotInSameTransactionKeepsUnsavedTagChange()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");

        await host.SeedAsync(async services =>
        {
            var parkings = services.GetRequiredService<IParkingRepository>();
            (await parkings.GetParkingSpotByIdAsync(spot.Id))!.RemoveTag(SpotTag.Invalid);
            await parkings.GetByIdAsync(host.ParkingId);
        });

        Assert.Empty((await host.GetSpotAsync(user.Id, spot.Id)).Properties);
    }

    /// <summary>
    /// Проверяет (ВР11), что сценарий над местом с меткой — «Занял» — сохраняет место, не трогая его меток.
    /// </summary>
    [Fact]
    public async Task OccupyingTaggedSpotKeepsItsTags()
    {
        var spot = new ParkingSpot("A1", [SpotTag.ElectricVehicleCharging]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");

        await host.OccupyAsync(user.Id, spot.Id);

        var occupied = await host.GetSpotAsync(user.Id, spot.Id);
        Assert.Equal(SpotStatus.Occupied, occupied.Status);
        Assert.Equal(
            new[] { LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging) },
            occupied.Properties.Select(property => property.Id));
    }

    /// <summary>
    /// Проверяет, что по каждому месту видно, подходит ли оно пользователю по меткам и свободно ли, а N — число
    /// подходящих мест.
    /// </summary>
    [Fact]
    public async Task MapShowsWhichSpotsSuitMeAndMyCapacity()
    {
        var disability = new ParkingSpot("A1", [SpotTag.Invalid]);
        var charging = new ParkingSpot("A2", [SpotTag.ElectricVehicleCharging]);
        var plain = new ParkingSpot("A3");
        var closed = new ParkingSpot("A4", initialStatus: SpotStatus.Unavailable);
        await using var host = await CoordinationTestHost.StartAsync(
            database, initialSpots: [disability, charging, plain, closed]);
        var user = await host.RegisterAsync("EMP001");
        var disabled = await host.RegisterAsync("EMP002");
        await host.CallAsync<IAccountCoordinator, ScenarioResult>(accounts =>
            accounts.ChangeOwnTagAsync(disabled.Id, UserTag.Disability, enable: true, CancellationToken.None));
        var other = await host.RegisterAsync("EMP003");
        await host.OccupyAsync(other.Id, plain.Id);

        var userMap = (await host.GetMapAsync(user.Id)).Data!;
        var disabledMap = (await host.GetMapAsync(disabled.Id)).Data!;

        Assert.Equal(new[] { false, true, false, false }, Suitability(userMap));
        Assert.Equal(1, userMap.AvailableForMe);
        Assert.Equal(new[] { true, true, false, false }, Suitability(disabledMap));
        Assert.Equal(2, disabledMap.AvailableForMe);
    }

    /// <summary>Проверяет, что своё занятое место отмечено как моё и показано в моём состоянии.</summary>
    [Fact]
    public async Task MapShowsMyOccupiedSpot()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var user = await host.RegisterAsync("EMP001");
        var spotId = await host.AddSpotAsync();
        var otherSpotId = await host.AddSpotAsync();
        await host.OccupyAsync(user.Id, spotId);

        var map = (await host.GetMapAsync(user.Id)).Data!;

        var spots = map.Floors.SelectMany(f => f.Spots).ToDictionary(s => s.Id);
        Assert.True(spots[spotId].IsMine);
        Assert.False(spots[otherSpotId].IsMine);
        var mine = map.My.OccupiedSpot;
        Assert.NotNull(mine);
        Assert.Equal(spotId, mine.SpotId);
        Assert.Equal("1-1", mine.Number);
        Assert.Equal("1", mine.FloorNumber);
        Assert.Equal(SpotStatus.Occupied, mine.Status);
    }

    /// <summary>Проверяет, что без занятого места моё состояние пустое.</summary>
    [Fact]
    public async Task MapWithoutOccupiedSpotShowsNoSpotOfMine()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var user = await host.RegisterAsync("EMP001");
        await host.AddSpotAsync();

        var map = (await host.GetMapAsync(user.Id)).Data!;

        Assert.Null(map.My.OccupiedSpot);
        Assert.DoesNotContain(map.Floors.SelectMany(f => f.Spots), s => s.IsMine);
    }

    /// <summary>Проверяет, что кто и с какого момента занимает место, видит администратор, а сотрудник — нет.</summary>
    [Fact]
    public async Task OnlyAdminSeesWhoOccupiesSpotAndSince()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var occupant = await host.RegisterAsync("EMP001", firstName: "Пётр", lastName: "Сидоров");
        var employee = await host.RegisterAsync("EMP002");
        var admin = await host.RegisterAsync("ADM001");
        var spotId = await host.AddSpotAsync();
        await host.OccupyAsync(occupant.Id, spotId);

        var seenByAdmin = await host.GetSpotAsync(admin.Id, spotId);
        var seenByEmployee = await host.GetSpotAsync(employee.Id, spotId);
        var seenByOccupant = await host.GetSpotAsync(occupant.Id, spotId);

        Assert.Equal(
            new OccupantView(occupant.Id, "EMP001", "Сидоров Пётр", CoordinationTestHost.StartTime),
            seenByAdmin.Occupant);
        Assert.Null(seenByEmployee.Occupant);
        Assert.Null(seenByOccupant.Occupant);
        Assert.Equal(SpotStatus.Occupied, seenByEmployee.Status);
    }

    /// <summary>
    /// Проверяет, что место со скрытым закреплением чужой брони показано забронированным, но остаётся свободным и
    /// подходящим, входит в N, а чья это бронь, сотрудник не видит (ADR 0003).
    /// </summary>
    [Fact]
    public async Task SpotWithHiddenHoldIsBookedButStaysFree()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var holder = await host.RegisterAsync("EMP001");
        var user = await host.RegisterAsync("EMP002");
        var spotId = await host.AddSpotAsync();
        await host.AddBookingAsync(holder.Id, booking => booking.HoldSpot(spotId));

        var map = (await host.GetMapAsync(user.Id)).Data!;

        var spot = Assert.Single(map.Floors.SelectMany(f => f.Spots));
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.True(spot.IsBooked);
        Assert.Null(spot.HeldBooking);
        Assert.True(spot.AvailableForMe);
        Assert.Null(spot.Occupant);
        Assert.Equal(1, map.AvailableForMe);
    }

    /// <summary>Проверяет, что карту пользователя, которого больше нет, не показывают.</summary>
    [Fact]
    public async Task MapOfMissingUserIsRefusedAsUnauthenticated()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);

        var result = await host.GetMapAsync(Guid.NewGuid());

        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }

    private sealed record SpotTagRow(Guid Id, string Code);

    private static bool[] Suitability(ParkingMapView map) =>
        map.Floors.SelectMany(f => f.Spots).OrderBy(s => s.Number).Select(s => s.AvailableForMe).ToArray();
}
