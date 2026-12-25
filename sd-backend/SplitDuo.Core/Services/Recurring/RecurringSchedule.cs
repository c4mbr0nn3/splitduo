using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Enums;

namespace SplitDuo.Core.Services.Recurring;

/// <summary>
/// Template-level scheduling rules shared by template resume and group unarchive, so that both
/// skip missed periods the same way.
/// </summary>
public static class RecurringSchedule
{
    /// <summary>
    /// The first occurrence strictly after today, or today+1 when the schedule has no future
    /// occurrence.
    /// </summary>
    public static DateOnly ComputeSkipBoundary(RecurringExpenseTemplate template, DateOnly today)
    {
        var spec = new RecurrenceEvaluator.RecurrenceSpec(
            (RecurrenceMode)template.RecurrenceModeId, template.Weekdays,
            template.DayOfMonth, template.Interval, template.AnchorDate, template.EndDate);

        var tenYearsAhead = today.AddYears(10);
        var windowEnd = template.EndDate is { } endDate && endDate < tenYearsAhead ? endDate : tenYearsAhead;

        return RecurrenceEvaluator.GetOccurrences(spec, today.AddDays(1), windowEnd)
                   .Cast<DateOnly?>()
                   .FirstOrDefault()
               ?? today.AddDays(1);
    }
}
