namespace SimsEngine.Simulation;

public sealed record FanSeasonsCalendar(
    FanSeason Season,
    int DayInSeason,
    int SeasonLength,
    bool Forced,
    bool Controller,
    bool SeasonsOff,
    bool HolidaysOff,
    bool HolidayForced,
    int DaysToHoliday,
    bool NextHolidayForced,
    int DaysToHalloween,
    int DaysToWinterLights,
    FanSeason NextSeason,
    int DaysToNextSeason)
{
    private const int RotationBase = 4096;

    public string Describe()
    {
        static string In(int days) => days == 0 ? "today" : days == 1 ? "tomorrow" : $"in {days} days";
        var lines = new List<string> { SeasonsOff ? "It is always summer here." : $"{Season}, day {DayInSeason} of {SeasonLength}" };
        if (!SeasonsOff && DaysToHalloween >= 0) lines.Add("Halloween " + In(DaysToHalloween));
        else if (!SeasonsOff && DaysToWinterLights >= 0) lines.Add("Winter Lights " + In(DaysToWinterLights));
        if (HolidaysOff) lines.Add("No weekend holidays.");
        else if (Controller)
            lines.Add(DaysToHoliday < 0
                ? "No more days off this season."
                : ((DaysToHoliday == 0 ? HolidayForced : NextHolidayForced) ? "Holiday " : "Weekend ") + In(DaysToHoliday));
        if (!SeasonsOff && !Forced) lines.Add($"{NextSeason} begins {In(DaysToNextSeason)}");
        return string.Join("\n", lines);
    }
    private const int Week = 7;

    public static FanSeasonsCalendar Read(SimulationWorld world, FanSeasonsOptions options, int dayOffset = 0)
    {
        var controller = world.WalkOrder
            .Where(static item => item.TypeRecord?.Key == unchecked((int)FanSeasons.ControllerGuid) && item.Attributes.Length >= 44)
            .MinBy(static item => item.Id);
        int daysRunning = world[SimulationGlobal.DaysRunning];
        int day = daysRunning, length = options.SeasonLength, forced = -1, forceDay = 0, forceSpan = 1, halloweenDay = 0;
        if (controller is not null)
        {
            var a = controller.Attributes;
            day += a[41];
            length = a[3];
            forceDay = a[43];
            if (a.Length > 49) forceSpan = a[49];
            if (a.Length > 54) halloweenDay = a[54];
            if (a[0] is >= 0 and < 4 || a[0] >= RotationBase) forced = a[0];
            else if (a[31] >= 0)
            {
                if (a[8] > 0)
                {
                    day = a[6] + Math.Max(0, daysRunning - a[7]);
                    length = a[8];
                    forced = a[9];
                }
                else forced = a[31];
            }
        }
        if (!options.Seasons) forced = (int)FanSeason.Summer;
        if (!options.Holidays) forceDay = 0;
        length = Math.Max(1, length);
        day = Math.Max(1, day + dayOffset);

        var dayInSeason = (day - 1) % length + 1;
        var season = SeasonOf(day, length, forced);
        var hasController = controller is not null;
        var holiday = hasController && options.Holidays && IsHoliday(day, length, forceDay, forceSpan);
        var toHoliday = -1;
        if (hasController && options.Holidays)
            for (int i = 0; i < Week; i++)
                if (IsHoliday(day + i, length, forceDay, forceSpan)) { toHoliday = i; break; }

        int toHalloween = -1, toWinterLights = -1;
        if (hasController && options.Seasons)
        {
            for (int i = 0; i <= length - dayInSeason; i++)
                if (IsHalloween(day + i, length, forced, halloweenDay)) { toHalloween = i; break; }
            if (season == (int)FanSeason.Winter && options.Holidays)
                toWinterLights = dayInSeason + toHoliday <= length ? toHoliday : -1;
            else if (season == (int)FanSeason.Winter)
                for (int i = 0; dayInSeason + i <= length; i++)
                    if (IsWeekend(day + i, length)) { toWinterLights = i; break; }
        }

        var toNext = length - dayInSeason + 1;
        var next = (season + 1) % 4;
        if (forced >= RotationBase)
            for (int j = 0; j < 6; j++)
            {
                var candidate = SeasonOf(day + toNext + j * length, length, forced);
                if (candidate == season) continue;
                next = candidate;
                toNext += j * length;
                break;
            }

        return new FanSeasonsCalendar((FanSeason)season, dayInSeason, length, RotationKind(forced) == 1, hasController,
            !options.Seasons, !options.Holidays, holiday && !IsWeekend(day, length), toHoliday,
            toHoliday > 0 && !IsWeekend(day + toHoliday, length), toHalloween, toWinterLights, (FanSeason)next, toNext);
    }

    internal static bool IsWeekend(int day, int length) =>
        (length == 3 ? day - 1 : (day - 1) % length) % Week is 5 or 6;

    private static bool IsHoliday(int day, int length, int forceDay, int forceSpan) =>
        IsWeekend(day, length) || (forceDay > 0 && day >= forceDay && day < forceDay + Math.Max(1, forceSpan));

    private static int RotationSlot(int rotation, int index)
    {
        var slots = rotation % RotationBase;
        while (index-- > 0) slots /= 4;
        return slots % 4;
    }

    private static int RotationKind(int forced)
    {
        if (forced is >= 0 and < 4) return 1;
        if (forced < RotationBase) return 0;
        for (int i = 1; i < forced / RotationBase; i++)
            if (RotationSlot(forced, i) != RotationSlot(forced, 0)) return 2;
        return 1;
    }

    private static int SeasonOf(int day, int length, int forced)
    {
        if (forced is >= 0 and < 4) return forced;
        var block = Math.Max(0, day - 1) / length;
        return forced >= RotationBase ? RotationSlot(forced, block % Math.Max(1, forced / RotationBase)) : block % 4;
    }

    private static bool IsHalloween(int day, int length, int forced, int halloweenDay)
    {
        var lastAutumnDay = SeasonOf(day, length, forced) == (int)FanSeason.Autumn && (day - 1) % length == length - 1 &&
            RotationKind(forced) switch
            {
                1 => (day - 1) / length % 4 == 1,
                2 => SeasonOf(day + 1, length, forced) != (int)FanSeason.Autumn,
                _ => true,
            };
        return lastAutumnDay || (halloweenDay > 0 && day == halloweenDay);
    }
}
