namespace SimsEngine.Simulation;

public static class PersonAgeCategory
{
    public static bool IsChild(short age) => age != 0 && age < 18;
    public static bool IsAdult(short age) => age == 0 || age >= 18;

    public static bool IsPet(XPerson person) =>
        person.AnimatorBodyStringMode >= 2 || (person[PersonData.Gender] & 6) != 0;

    public static bool IsChild(XPerson person) => !IsPet(person) && IsChild(person[PersonData.PersonAge]);

    public static char VoiceCode(XPerson person) =>
        IsChild(person) ? 'k' : (person[PersonData.Gender] & 1) != 0 ? 'f' : 'm';
}
