using ParkMark.BusinessLogic.Parking;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Проверяет входные данные <see cref="OccupancyQuestion"/>: вопрос администратора и ночной вопрос различаются по данным администратора.</summary>
public sealed class OccupancyQuestionTests
{
    /// <summary>Проверяет, что вопрос администратора сохраняет администратора и его действие.</summary>
    [Fact]
    public void AdminQuestionKeepsAdminAndAction()
    {
        var adminId = Guid.NewGuid();
        var actionId = Guid.NewGuid();

        var question = new OccupancyQuestion(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OccupancyQuestionKind.AdminRelease, TestSpots.NightDay,
            TestSpots.OccupiedAt, adminId, actionId);

        Assert.Equal(adminId, question.AdminId);
        Assert.Equal(actionId, question.AdminActionId);
        Assert.Equal(TestSpots.OccupiedAt, question.ExpectedOccupancyVersion);
    }

    /// <summary>Проверяет, что вопрос администратора без администратора или его действия не создаётся.</summary>
    [Fact]
    public void AdminQuestionRequiresAdminAndAction()
    {
        foreach (var (adminId, actionId) in new (Guid?, Guid?)[]
                 {
                     (null, Guid.NewGuid()), (Guid.NewGuid(), null), (Guid.Empty, Guid.NewGuid()), (Guid.NewGuid(), Guid.Empty)
                 })
        {
            Assert.Throws<ArgumentException>(() => new OccupancyQuestion(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OccupancyQuestionKind.AdminRelease, TestSpots.NightDay,
                TestSpots.OccupiedAt, adminId, actionId));
        }
    }

    /// <summary>Проверяет, что у ночного вопроса нет администратора и его действия.</summary>
    [Fact]
    public void NightQuestionHasNoAdmin()
    {
        Assert.Throws<ArgumentException>(() => new OccupancyQuestion(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OccupancyQuestionKind.Night, TestSpots.NightDay,
            TestSpots.OccupiedAt, Guid.NewGuid(), Guid.NewGuid()));
    }

    /// <summary>Проверяет, что вопрос без идентификатора, места или владельца не создаётся.</summary>
    [Fact]
    public void QuestionRequiresIds()
    {
        Assert.Throws<ArgumentException>(() => new OccupancyQuestion(
            Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), OccupancyQuestionKind.Night, TestSpots.NightDay, TestSpots.OccupiedAt));
        Assert.Throws<ArgumentException>(() => new OccupancyQuestion(
            Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), OccupancyQuestionKind.Night, TestSpots.NightDay, TestSpots.OccupiedAt));
        Assert.Throws<ArgumentException>(() => new OccupancyQuestion(
            Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, OccupancyQuestionKind.Night, TestSpots.NightDay, TestSpots.OccupiedAt));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OccupancyQuestion(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), (OccupancyQuestionKind)42, TestSpots.NightDay, TestSpots.OccupiedAt));
    }
}
