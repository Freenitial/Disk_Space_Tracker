using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

public class ConditionEvaluationTests
{
    [Theory]
    [InlineData(true, new[] { true, true, true }, true)]
    [InlineData(true, new[] { true, false, true }, false)]
    [InlineData(false, new[] { false, false, true }, true)]
    [InlineData(false, new[] { false, false, false }, false)]
    public void AllIsAnd_AnyIsOr(bool all, bool[] results, bool expected) =>
        ConditionEvaluation.AreMet(all, results.Select(static result => new Func<bool>(() => result)).ToList()).Should().Be(expected);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoCondition_IsMet(bool all) => ConditionEvaluation.AreMet(all, []).Should().BeTrue();

    // The first false settles All, the first true settles Any: what follows is not read.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WhatIsSettled_IsNotReadFurther(bool all, bool settling)
    {
        var read = new List<int>();
        ConditionEvaluation.AreMet(all,
        [
            () => { read.Add(1); return !settling; },
            () => { read.Add(2); return settling; },
            () => { read.Add(3); return settling; },
        ]).Should().Be(settling);
        read.Should().Equal(1, 2);
    }

    // A condition that throws is false, whatever the others are.
    [Fact]
    public void AConditionThatThrows_IsFalse()
    {
        Func<bool> broken = static () => throw new InvalidOperationException("boom");
        ConditionEvaluation.AreMet(true, [static () => true, broken]).Should().BeFalse();
        ConditionEvaluation.AreMet(false, [broken, static () => true]).Should().BeTrue();
    }
}
