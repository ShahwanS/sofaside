using Sofaside.Core.Hours;

namespace Sofaside.Core.Tests;

public class HoursLedgerTests
{
    [Fact]
    public void Adds_only_time_counted_after_the_store_last_reported()
    {
        var ledger = HoursLedger.Empty.Report(Hours(100), countedBySofaside: Hours(3));

        Assert.Equal(Hours(100), ledger.Total(Hours(3)));
        Assert.Equal(Hours(104), ledger.Total(Hours(7)));
    }

    [Fact]
    public void A_store_that_already_includes_our_time_does_not_double_it()
    {
        var ledger = HoursLedger.Empty.Report(Hours(100), Hours(0)).Report(Hours(102), Hours(2));

        Assert.Equal(Hours(102), ledger.Total(Hours(2)));
    }

    [Fact]
    public void A_store_that_missed_an_offline_session_does_not_erase_it()
    {
        var ledger = HoursLedger.Empty.Report(Hours(100), Hours(0)).Report(Hours(101), Hours(5));

        Assert.Equal(Hours(105), ledger.Total(Hours(5)));
    }

    [Fact]
    public void The_same_report_twice_changes_nothing()
    {
        var ledger = HoursLedger.Empty.Report(Hours(100), Hours(0));

        Assert.Same(ledger, ledger.Report(Hours(100), Hours(4)));
    }

    private static TimeSpan Hours(double hours) => TimeSpan.FromHours(hours);
}
