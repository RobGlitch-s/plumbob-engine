using System.Globalization;

namespace Local.Generations;

internal sealed record Words(string Child, string Adult, string Age, string Day, string Days, string UntilGrownUp,
    string UntilOldAge, string Birthday, string OldAge, string Died, string FamilyTree, string Elder,
    string GrownUpTitle, string GrownUpNotice, string ElderTitle, string ElderNotice, string PensionNotice,
    string DiedNotice, string Cake, string Family, string Tale, string Hug, string Juggle)
{
    public bool Complete => new[] { Child, Adult, Age, Day, Days, UntilGrownUp, UntilOldAge, Birthday, OldAge, Died, FamilyTree, Elder, GrownUpTitle, GrownUpNotice, ElderTitle, ElderNotice, PensionNotice, DiedNotice, Cake, Family, Tale, Hug, Juggle }
        .All(text => !string.IsNullOrWhiteSpace(text)) &&
        Age.Contains("{stage}") && Age.Contains("{days}") && Days.Contains("{n}") && UntilGrownUp.Contains("{days}") &&
        UntilOldAge.Contains("{days}") && Died.Contains("{days}") &&
        GrownUpNotice.Contains("{name}") && ElderNotice.Contains("{name}") && PensionNotice.Contains("{name}") &&
        PensionNotice.Contains("{pay}") && DiedNotice.Contains("{name}");

    public string Count(int days) => days == 1 ? Day : Days.Replace("{n}", days.ToString(CultureInfo.InvariantCulture));

    public string Next(bool child, bool elder, int left) => elder
        ? OldAge
        : left == 1
            ? $"{Birthday}\n{Cake}"
            : left < 1
                ? Birthday
                : (child ? UntilGrownUp : UntilOldAge).Replace("{days}", Count(left));

    public string DiedAt(int days) => Died.Replace("{days}", Count(days));

    public string GrownUpMessage(string name) => GrownUpNotice.Replace("{name}", name);

    public string ElderMessage(string name, int pension) => (pension > 0 ? $"{ElderNotice} {PensionNotice}" : ElderNotice)
        .Replace("{pay}", pension.ToString(CultureInfo.InvariantCulture)).Replace("{name}", name);

    public string DiedMessage(string name) => DiedNotice.Replace("{name}", name);
}
