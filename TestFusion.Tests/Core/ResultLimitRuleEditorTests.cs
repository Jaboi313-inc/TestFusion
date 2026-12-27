using TestFusion.Core.Helpers;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class ResultLimitRuleEditorTests {
    [Fact]
    public void InsertBetweenRules_UsesMidpointAndPreviousStep() {
        var settings = ResultLimitSettings.CreateDefault();

        Assert.True(ResultLimitRuleEditor.Insert(settings, 1));
        Assert.Equal(50, settings.Rules[1].FromTotal);
        Assert.Equal(25, settings.Rules[1].Step);
        Assert.Equal(101, settings.Rules[2].FromTotal);
        Assert.Null(ResultLimitSettings.GetValidationErrorKey(settings));
    }

    [Fact]
    public void InsertAfterLastRule_UsesPreviousStep() {
        var settings = ResultLimitSettings.CreateDefault();
        var last = settings.Rules[^1];

        Assert.True(ResultLimitRuleEditor.Insert(settings, settings.Rules.Count));
        Assert.Equal(last.FromTotal + last.Step, settings.Rules[^1].FromTotal);
        Assert.Equal(last.Step, settings.Rules[^1].Step);
    }

    [Fact]
    public void MoveFirstRuleDown_RecalculatesThresholds() {
        var settings = ResultLimitSettings.CreateDefault();
        var first = settings.Rules[0];

        Assert.True(ResultLimitRuleEditor.Move(settings, 0, 1));
        Assert.Same(first, settings.Rules[1]);
        Assert.Equal(0, settings.Rules[0].FromTotal);
        Assert.Equal(125, first.FromTotal);
        Assert.Equal(25, first.Step);
        Assert.Null(ResultLimitSettings.GetValidationErrorKey(settings));
    }

    [Fact]
    public void MoveRuleToFirst_PreservesStepsAndUniqueThresholds() {
        var settings = ResultLimitSettings.CreateDefault();
        var second = settings.Rules[1];

        Assert.True(ResultLimitRuleEditor.Move(settings, 1, -1));
        Assert.Same(second, settings.Rules[0]);
        Assert.Equal(0, second.FromTotal);
        Assert.Equal(1, settings.Rules[1].FromTotal);
        Assert.Equal(25, settings.Rules[1].Step);
        Assert.Null(ResultLimitSettings.GetValidationErrorKey(settings));
    }

    [Fact]
    public void RemoveFirstRule_RestoresZeroThreshold() {
        var settings = ResultLimitSettings.CreateDefault();

        Assert.True(ResultLimitRuleEditor.Remove(settings, 0));
        Assert.Equal(0, settings.Rules[0].FromTotal);
        Assert.Equal(50, settings.Rules[0].Step);
        Assert.Null(ResultLimitSettings.GetValidationErrorKey(settings));
    }

    [Fact]
    public void InsertAtHighestThreshold_DoesNotOverflow() {
        var settings = new ResultLimitSettings {
            Rules = [
                new() { FromTotal = 0, Step = 25 },
                new() { FromTotal = int.MaxValue, Step = int.MaxValue }
            ]
        };

        Assert.True(ResultLimitRuleEditor.Insert(settings, settings.Rules.Count));
        Assert.Equal(int.MaxValue - 1, settings.Rules[1].FromTotal);
        Assert.Equal(int.MaxValue, settings.Rules[2].FromTotal);
        Assert.Null(ResultLimitSettings.GetValidationErrorKey(settings));
    }

    [Fact]
    public void InvalidMovesAndLastRemoval_LeaveRulesUnchanged() {
        var settings = new ResultLimitSettings { Rules = [new() { FromTotal = 0, Step = 25 }] };
        Assert.False(ResultLimitRuleEditor.Move(settings, 0, -1));
        Assert.False(ResultLimitRuleEditor.Move(settings, 0, 1));
        Assert.False(ResultLimitRuleEditor.Remove(settings, 0));
        Assert.Single(settings.Rules);
    }
}
