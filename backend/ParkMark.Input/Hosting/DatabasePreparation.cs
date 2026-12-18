using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Hosting;

internal static class DatabasePreparation
{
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
            await using var transaction = await database.Database.BeginTransactionAsync();
            await database.Database.ExecuteSqlRawAsync("LOCK TABLE parking IN SHARE ROW EXCLUSIVE MODE");
            if (!await database.Parkings.AnyAsync(parking => parking.Id == parkingId))
            {
                var floor = new Floor(parkingId, "1", [new ParkingSpot("A1"), new ParkingSpot("A2"), new ParkingSpot("A3")]);
                database.Parkings.Add(new Parking("Демо-парковка ParkMark", "Asia/Krasnoyarsk",
                    "Адрес запасной парковки не задан", [floor], id: parkingId));
                await database.SaveChangesAsync();
            }

            await transaction.CommitAsync();
        }

        Console.WriteLine("Миграции ParkMark применены.");
    }
}
