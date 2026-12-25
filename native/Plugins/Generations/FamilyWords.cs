namespace Local.Generations;

internal sealed record FamilyWords(string Height, string Collar, string Day, string Money, string Snack,
    string Story, string Hug, string Juggle)
{
    internal static FamilyWords For(int language) => language switch
    {
        3 => new("Voyons si tu as grandi", "Remettre ton col en place", "Raconte-moi ta journée", "Donner de l’argent de poche",
            "Dépenser son argent de poche pour un goûter", "Demander une histoire", "Demander un câlin", "Apprends-moi à jongler"),
        4 => new("Wie groß bist du geworden?", "Kragen richten", "Erzähl mir von deinem Tag", "Taschengeld geben",
            "Vom Taschengeld naschen", "Um eine Geschichte bitten", "Um eine Umarmung bitten", "Zeig mir, wie man jongliert"),
        5 => new("Vediamo quanto sei cresciuto", "Sistemare il colletto", "Raccontami la tua giornata", "Dare la paghetta",
            "Spendere la paghetta per una merenda", "Chiedere una storia", "Chiedere un abbraccio", "Insegnami a fare il giocoliere"),
        6 => new("A ver cuánto has crecido", "Arreglarte el cuello", "Cuéntame qué tal el día", "Dar la paga",
            "Gastar la paga en una merienda", "Pedir un cuento", "Pedir un abrazo", "Enséñame a hacer malabares"),
        7 => new("Eens kijken hoe groot je bent", "Kraagje rechtzetten", "Vertel eens over je dag", "Zakgeld geven",
            "Van je zakgeld snoepen", "Om een verhaal vragen", "Om een knuffel vragen", "Leer me jongleren"),
        8 => new("Se, hvor stor du er blevet", "Rette på kraven", "Fortæl om din dag", "Give lommepenge",
            "Købe en snack for lommepenge", "Bed om en historie", "Bed om et kram", "Lær mig at jonglere"),
        9 => new("Se vad du har vuxit", "Rätta till kragen", "Berätta om din dag", "Ge veckopeng",
            "Köp ett mellanmål för veckopengen", "Be om en saga", "Be om en kram", "Lär mig jonglera"),
        10 => new("Se så stor du har blitt", "Rette på kragen", "Fortell om dagen din", "Gi lommepenger",
            "Kjøp snacks for lommepengene", "Be om en historie", "Be om en klem", "Lær meg å sjonglere"),
        11 => new("Katsotaan, paljonko olet kasvanut", "Suorista kaulus", "Kerro päivästäsi", "Anna taskurahaa",
            "Osta välipala taskurahalla", "Pyydä tarinaa", "Pyydä halausta", "Opeta minut jongleeraamaan"),
        14 => new("Olha como você cresceu", "Arrumar a gola", "Conte como foi seu dia", "Dar mesada",
            "Comprar um lanche com a mesada", "Pedir uma história", "Pedir um abraço", "Me ensine a fazer malabarismo"),
        _ => new("Measure Height", "Fix Collar", "Ask About Day", "Give Allowance",
            "Buy Snack (§5)", "Ask for Story", "Ask for Hug", "Ask for Juggling Lesson")
    };
}
