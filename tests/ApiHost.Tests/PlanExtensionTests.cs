using ApiHost.Billing;

namespace ApiHost.Tests;

// How a library adds plan features and limits (PlanFeatures.Add, PlanLimits.Add). The lists are
// the app's, shared by every test, so these only add what's already there or is refused: adding
// a new one would change the plans on offer that BillingTests compares with the client's copy.
public class PlanExtensionTests
{
    [Fact]
    public void adding_a_feature_or_limit_that_exists_again_changes_nothing()
    {
        var features = PlanFeatures.Descriptions.Count;
        var limits = PlanLimits.All.Count;

        PlanFeatures.Add(PlanFeatures.TodoReminders, "Todo reminders");
        PlanLimits.Add(new LimitDefinition(PlanLimits.OpenTodos, LimitKinds.Count, "Open Todos"));

        Assert.Equal(features, PlanFeatures.Descriptions.Count);
        Assert.Equal(limits, PlanLimits.All.Count);
    }

    [Fact]
    public void a_name_that_exists_with_a_different_meaning_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => PlanFeatures.Add(PlanFeatures.TodoReminders, "Something else"));
        Assert.Throws<InvalidOperationException>(() => PlanLimits.Add(new LimitDefinition(PlanLimits.OpenTodos, LimitKinds.PerPeriod, "Open Todos")));
        Assert.Equal("Todo reminders", PlanFeatures.Descriptions[PlanFeatures.TodoReminders]);
    }

    [Fact]
    public void a_limit_must_be_counted_or_per_period()
    {
        Assert.Throws<ArgumentException>(() => PlanLimits.Add(new LimitDefinition($"Widgets{Guid.NewGuid():N}", "Forever", "Widgets")));
        Assert.DoesNotContain(PlanLimits.All, l => l.Kind == "Forever");
    }
}
