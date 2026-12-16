using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>
/// Смена своей метки. Активное состояние пользователя — действующая бронь или занятое место — берётся из снимка
/// парковки, поэтому здесь же проверяется, какие брони и места снимок считает активными.
/// </summary>
public sealed partial class AccountCoordinatorTests
{
    /// <summary>Как подготовить бронь пользователя в тесте.</summary>
    public enum SeededBooking
    {
        /// <summary>Ждёт прибытия.</summary>
        Waiting,

        /// <summary>Ждёт ответа на предложение продления.</summary>
        ExtensionOffered,

        /// <summary>Место назначено по прибытии.</summary>
        Assigned,

        /// <summary>Отменена пользователем.</summary>
        Cancelled,

        /// <summary>Истекла.</summary>
        Expired
    }

    /// <summary>Проверяет, что поставленная метка видна в профиле.</summary>
    [Theory]
    [InlineData(UserTag.Disability)]
    [InlineData(UserTag.ElectricVehicle)]
    public async Task EnablingOwnTagShowsItInProfile(UserTag tag)
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await ChangeOwnTagAsync(user.Id, tag, enable: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { tag }, (await GetProfileAsync(user.Id)).Data?.Tags);
    }

    /// <summary>Проверяет, что снятая метка пропадает из профиля.</summary>
    [Fact]
    public async Task DisablingOwnTagRemovesItFromProfile()
    {
        var user = await _host.RegisterAsync("EMP001");
        await ChangeOwnTagAsync(user.Id, UserTag.ElectricVehicle, enable: true);

        var result = await ChangeOwnTagAsync(user.Id, UserTag.ElectricVehicle, enable: false);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Empty((await GetProfileAsync(user.Id)).Data!.Tags);
    }

    /// <summary>
    /// Проверяет, что при действующей брони — ожидающей прибытия, ждущей ответа о продлении или назначенной — метку
    /// сменить нельзя.
    /// </summary>
    [Theory]
    [InlineData(SeededBooking.Waiting)]
    [InlineData(SeededBooking.ExtensionOffered)]
    [InlineData(SeededBooking.Assigned)]
    public async Task ChangingTagWithActiveBookingIsRefusedAsActiveState(SeededBooking state)
    {
        var user = await _host.RegisterAsync("EMP001");
        await AddBookingAsync(user.Id, state);

        var result = await ChangeOwnTagAsync(user.Id, UserTag.Disability, enable: true);

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.ActiveState, result.Error?.Code);
        Assert.Empty((await GetProfileAsync(user.Id)).Data!.Tags);
    }

    /// <summary>Проверяет, что завершённая бронь не мешает сменить метку.</summary>
    [Theory]
    [InlineData(SeededBooking.Cancelled)]
    [InlineData(SeededBooking.Expired)]
    public async Task EndedBookingDoesNotBlockTagChange(SeededBooking state)
    {
        var user = await _host.RegisterAsync("EMP001");
        await AddBookingAsync(user.Id, state);

        var result = await ChangeOwnTagAsync(user.Id, UserTag.Disability, enable: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
    }

    /// <summary>Проверяет, что пока пользователь занимает место, в том числе «под вопросом», метку сменить нельзя.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangingTagWhileOccupyingSpotIsRefusedAsActiveState(bool questioned)
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync(spot =>
        {
            spot.Occupy(user.Id, CoordinationTestHost.StartTime, []);
            if (questioned)
                spot.MarkQuestioned(CoordinationTestHost.StartTime);
        });

        var result = await ChangeOwnTagAsync(user.Id, UserTag.ElectricVehicle, enable: true);

        Assert.Equal(CoordinationErrorCodes.ActiveState, result.Error?.Code);
    }

    /// <summary>Проверяет, что бронь и занятое место другого пользователя не мешают сменить свою метку.</summary>
    [Fact]
    public async Task OtherUsersActiveStateDoesNotBlockTagChange()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await AddBookingAsync(other.Id, SeededBooking.Waiting);
        await _host.AddSpotAsync(spot => spot.Occupy(other.Id, CoordinationTestHost.StartTime, []));

        var result = await ChangeOwnTagAsync(user.Id, UserTag.ElectricVehicle, enable: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
    }

    /// <summary>Проверяет, что метку, которая уже в нужном состоянии, можно «сменить» и при активном состоянии.</summary>
    [Fact]
    public async Task SettingTagThatIsAlreadySetSucceedsEvenWithActiveState()
    {
        var user = await _host.RegisterAsync("EMP001");
        await ChangeOwnTagAsync(user.Id, UserTag.Disability, enable: true);
        await AddBookingAsync(user.Id, SeededBooking.Waiting);

        var result = await ChangeOwnTagAsync(user.Id, UserTag.Disability, enable: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { UserTag.Disability }, (await GetProfileAsync(user.Id)).Data?.Tags);
    }

    /// <summary>Проверяет, что смена метки несуществующего пользователя отклоняется как неаутентифицированная.</summary>
    [Fact]
    public async Task ChangingTagOfMissingUserIsRefusedAsUnauthenticated()
    {
        var result = await ChangeOwnTagAsync(Guid.NewGuid(), UserTag.Disability, enable: true);

        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }

    private Task<ScenarioResult> ChangeOwnTagAsync(Guid userId, UserTag tag, bool enable) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult>(
            accounts => accounts.ChangeOwnTagAsync(userId, tag, enable, CancellationToken.None));

    private async Task AddBookingAsync(Guid userId, SeededBooking state)
    {
        var spotId = state == SeededBooking.Assigned ? await _host.AddSpotAsync() : Guid.Empty;
        await _host.AddBookingAsync(userId, booking =>
        {
            switch (state)
            {
                case SeededBooking.ExtensionOffered:
                    booking.OfferExtension();
                    break;
                case SeededBooking.Assigned:
                    booking.AssignOnArrival(spotId, booking.CreatedAt);
                    break;
                case SeededBooking.Cancelled:
                    booking.Cancel(BookingEndReason.UserRequested, booking.CreatedAt);
                    break;
                case SeededBooking.Expired:
                    booking.Expire(booking.CreatedAt);
                    break;
            }
        });
    }
}
