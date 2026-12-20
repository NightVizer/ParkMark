using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Hosting;

internal static class DatabasePreparation
{
    /// <summary>Этажи демо-парковки: наземный и два подземных.</summary>
    private static readonly string[] DemoFloorNumbers = ["1", "-1", "-2"];

    /// <summary>Мест на этаже: столько позиций на схеме этажа фронтенда.</summary>
    private const int DemoSpotsPerFloor = 99;

    /// <summary>Зарядные места схемы этажа фронтенда.</summary>
    private static readonly int[] DemoChargingSpots = [7, 8, 9, 70, 71, 72];

    /// <summary>Места для людей с инвалидностью на схеме этажа фронтенда.</summary>
    private static readonly int[] DemoDisabilitySpots = [25, 26, 51, 52];

    /// <summary>Общие места схемы этажа фронтенда.</summary>
    private static readonly int[] DemoMutualSpots =
        [.. Enumerable.Range(64, 5), .. Enumerable.Range(75, 7), .. Enumerable.Range(95, 5)];

    public static async Task RunAsync(IServiceProvider services, IConfiguration configuration, bool seedDemoParking)
    {
        var parkingId = configuration.GetValue<Guid>("Coordination:ParkingId");
        if (seedDemoParking && parkingId == Guid.Empty)
            throw new InvalidOperationException("Для создания демо-парковки задайте Coordination:ParkingId.");

        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ParkMarkDbContext>();
        await database.Database.MigrateAsync();

        if (seedDemoParking)
        {
            // Сохранение через единицу работы: только она записывает метки мест (зарядное, для людей с инвалидностью).
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var parkings = scope.ServiceProvider.GetRequiredService<IParkingRepository>();
            await unitOfWork.BeginAsync();
            try
            {
                await database.Database.ExecuteSqlRawAsync("LOCK TABLE parking IN SHARE ROW EXCLUSIVE MODE");
                if (await parkings.GetWithoutSpotsAsync(parkingId) is null)
                {
                    var floors = DemoFloorNumbers.Select(number => new Floor(parkingId, number, CreateDemoSpots()));
                    await parkings.AddAsync(new Parking("Демо-парковка ParkMark", "Asia/Krasnoyarsk",
                        "Адрес запасной парковки не задан", floors, id: parkingId));
                }
            }
            catch
            {
                await unitOfWork.RollbackAsync();
                throw;
            }

            if (await unitOfWork.CommitAsync() != CommitResult.Succeeded)
                throw new InvalidOperationException("Не удалось сохранить демо-парковку.");
        }

        Console.WriteLine("Миграции ParkMark применены.");
    }

    /// <summary>Места одного этажа демо-парковки «1»…«99», метки и статусы мест — как на схеме этажа фронтенда.</summary>
    private static IEnumerable<ParkingSpot> CreateDemoSpots() =>
        Enumerable.Range(1, DemoSpotsPerFloor).Select(number => new ParkingSpot(
            number.ToString(CultureInfo.InvariantCulture),
            DemoChargingSpots.Contains(number) ? [SpotTag.ElectricVehicleCharging]
                : DemoDisabilitySpots.Contains(number) ? [SpotTag.Invalid]
                : [],
            DemoMutualSpots.Contains(number) ? SpotStatus.Mutual : SpotStatus.Free));
}
