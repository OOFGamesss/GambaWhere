using System;
using GambaWhere.Models;

namespace GambaWhere.Utility;

public static class ScheduleDates
{
    private const int DaysInWeek = 7;
    private const int DaysInFortnight = 14;
    private const int LastWeekOfMonth = 5;

    private static readonly TimeSpan LateStartGrace = TimeSpan.FromHours(6);

    public static DateTime OccurrenceToStart(
        DateTime scheduledFor, string recurrence, int? day, int? week, DateTime now)
    {
        var previous = PreviousOccurrence(scheduledFor, recurrence, day, week);
        if (previous == null)
            return scheduledFor;

        var lateStartDeadline = previous.Value + LateStartGrace;
        if (now > lateStartDeadline)
            return scheduledFor;

        return previous.Value;
    }

    public static DateTime? PreviousOccurrence(DateTime scheduledFor, string recurrence, int? day, int? week)
    {
        switch (recurrence)
        {
            case ScheduleRecurrence.Weekly:
                return scheduledFor.AddDays(-DaysInWeek);
            case ScheduleRecurrence.Fortnightly:
                return scheduledFor.AddDays(-DaysInFortnight);
            case ScheduleRecurrence.MonthlyDate:
                return PreviousMonthlyDate(scheduledFor, day ?? scheduledFor.Day);
            case ScheduleRecurrence.MonthlyWeekday:
                return PreviousMonthlyWeekday(
                    scheduledFor, day ?? ScheduleRecurrence.MondayBased(scheduledFor), week ?? 1);
            default:
                return null;
        }
    }

    private static DateTime PreviousMonthlyDate(DateTime scheduledFor, int day)
    {
        var monthStart = StartOfPreviousMonth(scheduledFor);
        var daysInMonth = ServerTime.DaysInMonth(monthStart.Year, monthStart.Month);
        var targetDay = Math.Min(day, daysInMonth);

        return monthStart.AddDays(targetDay - 1);
    }

    private static DateTime PreviousMonthlyWeekday(DateTime scheduledFor, int weekday, int week)
    {
        var monthStart = StartOfPreviousMonth(scheduledFor);
        var daysUntilWeekday = (weekday - ScheduleRecurrence.MondayBased(monthStart) + DaysInWeek) % DaysInWeek;
        var firstMatch = monthStart.AddDays(daysUntilWeekday);

        if (week < LastWeekOfMonth)
            return firstMatch.AddDays((week - 1) * DaysInWeek);

        var daysInMonth = ServerTime.DaysInMonth(monthStart.Year, monthStart.Month);
        var fullWeeksLeft = (daysInMonth - firstMatch.Day) / DaysInWeek;

        return firstMatch.AddDays(fullWeeksLeft * DaysInWeek);
    }

    private static DateTime StartOfPreviousMonth(DateTime moment)
    {
        var monthStart = ServerTime.ToUtc(moment.Year, moment.Month, 1, moment.Hour, moment.Minute);
        return monthStart.AddMonths(-1);
    }
}
