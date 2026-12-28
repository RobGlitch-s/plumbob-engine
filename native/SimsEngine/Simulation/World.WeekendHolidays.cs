using SimsEngine.Content;
using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{
    public bool WeekendHolidays { get; set; }

    internal bool IsDayOff(int offset = 0)
    {
        if (FanSeasons is { } seasons)
        {
            if (!seasons.Options.Holidays) return false;
            var calendar = FanSeasonsCalendar.Read(this, seasons.Options, offset);
            if (calendar.Controller) return calendar.DaysToHoliday == 0;
        }
        else if (!WeekendHolidays) return false;
        int day = this[SimulationGlobal.DaysRunning] + 1 + offset;
        return day > 0 && (day - 1) % 7 is 5 or 6;
    }

    internal bool NeighborHasDayOff(StackFrame caller)
    {
        if (caller.Table is not BehaviorScope scope ||
            scope.SemiGlobal?.Find(ResourceType.Bhav, 8238)?.Label != "Test - person at work?" ||
            NeighborManagerEntry(caller.StackObject) is not { } neighbor) return false;
        var job = neighbor.PersonData[(int)PersonData.JobType];
        short level = job == -1 ? (short)0 : neighbor.PersonData[(int)PersonData.JobPromotionLevel];
        if (job == 0 || CareerHost?.JobData(job, level, 12) is not { } start) return false;
        return IsDayOff(this[SimulationGlobal.Hour] < start ? -1 : 0);
    }

    internal bool? WeekendSchedule(StackFrame caller, XObject portal, ushort routine)
    {
        if (!WeekendHolidays || FanSeasons is not null || portal.TypeRecord?.Key != YouthInteractions.CarPortal ||
            this[SimulationGlobal.SimlessBuildMode] != 0) return null;
        int hour = this[SimulationGlobal.Hour];
        switch (routine)
        {
            case 4115 or 4117 when IsDayOff():
            case 4125 when IsDayOff(hour >= 22 ? 1 : 0):
                return true;
            case 4106 when IsDayOff(hour == 23 ? 1 : 0):
                return false;
            case 4127 when IsDayOff(hour == 0 ? -1 : 0):
                if (ObjectByStackObject(portal, caller.StackObject) is XPerson worker)
                    PayHoliday(worker, hour);
                return false;
            default:
                return null;
        }
    }

    private void PayHoliday(XPerson worker, int hour)
    {
        var job = worker[PersonData.JobType];
        var level = worker[PersonData.JobPromotionLevel];
        var today = this[SimulationGlobal.DayOfMonth];
        if (job <= 0 || worker[PersonData.LastDayAtWork] == today || worker[PersonData.IsPersonAtWorkSchool] != 0 ||
            worker[PersonData.IsGhost] != 0 || worker.TypeRecord is not { } type || !ActivePersonRecordKeys.Contains(type.Key) ||
            CareerHost?.JobData(job, level, 12) is not { } start || (start + 1) % 24 != hour ||
            CareerHost.JobData(job, level, 1) is not { } salary || FamilyBudget is null) return;
        worker[PersonData.LastDayAtWork] = today;
        if (salary > 0) FamilyBudget.AlterFamilyBudget(1, -salary);
    }
}
