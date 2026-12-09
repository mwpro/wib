using FluentAssertions;
using Wib.Domain.Chores;
using Wib.Domain.Members;

namespace Wib.UnitTests.Chores;

public class ChoreOnTimeBonusTests
{
    // 10:00 UTC is midday in Warsaw, far from any calendar-day boundary.
    private static readonly DateTime CreatedAt = new(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(3, 1)]  // Fresh ("Przed czasem")
    [InlineData(5, 1)]  // Fresh, 71%
    [InlineData(6, 2)]  // Due Soon ("W terminie"), 86%
    [InlineData(7, 2)]  // Due Soon, the due day itself
    [InlineData(8, 1)]  // Overdue
    [InlineData(12, 1)] // Neglected
    public void Complete_ShouldAddBonusOnlyWhenDueSoon(int daysAfterPrevious, int expectedPoints)
    {
        // Arrange
        var member = A.Member().Build();
        var chore = A.Chore().WithPoints(1).WithCadenceDays(7).CreatedAt(CreatedAt).Build();
        var previous = CreatedAt.AddDays(20);
        chore.Complete(member, previous);
        var balanceBefore = member.WalletBalance;

        // Act
        var completion = chore.Complete(member, previous.AddDays(daysAfterPrevious));

        // Assert
        completion.PointsAwarded.Should().Be(expectedPoints);
        member.WalletBalance.Should().Be(balanceBefore + expectedPoints);
    }

    [Fact]
    public void Complete_OnTime_ShouldAddFlatBonusRegardlessOfChorePoints()
    {
        // Arrange
        var member = A.Member().Build();
        var chore = A.Chore().WithPoints(5).WithCadenceDays(7).CreatedAt(CreatedAt).Build();

        // Act
        var completion = chore.Complete(member, CreatedAt.AddDays(7));

        // Assert
        completion.UrgencyAtCompletion.Should().Be(FreshnessUrgency.DueSoon);
        completion.PointsAwarded.Should().Be(6);
        member.WalletBalance.Should().Be(6);
    }

    [Fact]
    public void Complete_DailyChoreNextDay_ShouldEarnBonus()
    {
        // Arrange
        var member = A.Member().Build();
        var chore = A.Chore().WithCadenceDays(1).CreatedAt(CreatedAt).Build();
        chore.Complete(member, CreatedAt.AddDays(1));

        // Act
        var completion = chore.Complete(member, CreatedAt.AddDays(2));

        // Assert
        completion.UrgencyAtCompletion.Should().Be(FreshnessUrgency.DueSoon);
        completion.PointsAwarded.Should().Be(2);
    }

    [Fact]
    public void Complete_SameDayRepeat_ShouldEarnBasePointsOnly()
    {
        // Arrange
        var member = A.Member().Build();
        var chore = A.Chore().WithCadenceDays(1).CreatedAt(CreatedAt).Build();
        chore.Complete(member, CreatedAt.AddDays(1));

        // Act
        var completion = chore.Complete(member, CreatedAt.AddDays(1).AddHours(2));

        // Assert
        completion.PointsAwarded.Should().Be(1);
    }

    [Fact]
    public void Complete_Unscheduled_ShouldEarnBasePointsOnly()
    {
        // Arrange
        var member = A.Member().Build();
        var chore = A.Chore().WithPoints(3).Unscheduled().CreatedAt(CreatedAt).Build();

        // Act
        var completion = chore.Complete(member, CreatedAt.AddDays(30));

        // Assert
        completion.PointsAwarded.Should().Be(3);
    }

    [Theory]
    [InlineData(FreshnessUrgency.Fresh, 4)]
    [InlineData(FreshnessUrgency.DueSoon, 5)]
    [InlineData(FreshnessUrgency.Overdue, 4)]
    [InlineData(FreshnessUrgency.Neglected, 4)]
    [InlineData(FreshnessUrgency.Unscheduled, 4)]
    public void PointsFor_ShouldAddBonusOnlyForDueSoon(FreshnessUrgency urgency, int expected)
    {
        var chore = A.Chore().WithPoints(4).CreatedAt(CreatedAt).Build();

        chore.PointsFor(urgency).Should().Be(expected);
    }
}
