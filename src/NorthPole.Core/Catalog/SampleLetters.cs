using System.Text.RegularExpressions;

namespace NorthPole.Core.Catalog;

public sealed record LetterDraft(string FirstName, string CityId, string Wish);

/// <summary>Background letters that keep the workshop busy between real visitors.</summary>
public static class SampleLetters
{
    private static readonly string[] Names =
    [
        "Sofia", "Liam", "Mateo", "Emma", "Noah", "Valentina", "Aiden", "Camila", "Lucas", "Mia",
        "Santiago", "Aria", "Diego", "Zoe", "Ethan", "Isabella", "Leo", "Chloe", "Daniel", "Lucia",
        "Kai", "Amara", "Yuki", "Priya", "Omar", "Freya", "Hugo", "Nia", "Mateus", "Ines",
        "Oliver", "Elena", "Theo", "Maya", "Gabriel", "Ana", "Jonas", "Lea", "Arjun", "Sara",
    ];

    private static readonly string[] Wishes =
    [
        "a red bike with a bell", "una bici para ir a la escuela", "a LEGO castle with a dragon",
        "una muñeca con vestido azul", "a teddy bear named Biscuit", "un peluche de oso polar",
        "a new video game", "una consola para jugar con mi hermano", "a soccer ball", "un balón de fútbol",
        "a big book of space stories", "libros de dinosaurios", "a box of paints and brushes", "crayolas y colores",
        "a small guitar", "un piano de juguete", "a telescope to see the moon", "un microscopio",
        "a wooden train set", "un tren eléctrico", "a remote control car", "carritos de carreras",
        "a robot that can dance", "un robot que hable", "a giant T-Rex", "un dinosaurio que ruja",
        "a 500 piece puzzle", "un rompecabezas del mundo", "a play kitchen", "una cocinita",
        "a surprise!", "something that makes my mom smile", "snow in my city", "a puppy (or a plush puppy)",
    ];

    public static LetterDraft Next(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var cities = CityCatalog.All;
        return new LetterDraft(
            Names[random.Next(Names.Length)],
            cities[random.Next(cities.Count)].Id,
            Wishes[random.Next(Wishes.Length)]);
    }
}

/// <summary>
/// What the public floor shows for a sender. Only the initial of the first name is ever
/// broadcast, so nothing a visitor types can be shown to other visitors.
/// </summary>
public static partial class PublicName
{
    public const int MaxLength = 30;

    public static string From(string firstName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        return $"{char.ToUpperInvariant(firstName.Trim()[0])}.";
    }

    /// <summary>Letters, spaces, hyphens and apostrophes only, starting with a letter.</summary>
    public static bool IsValid(string? firstName) =>
        !string.IsNullOrWhiteSpace(firstName)
        && firstName.Trim().Length <= MaxLength
        && NamePattern().IsMatch(firstName.Trim());

    [GeneratedRegex(@"^\p{L}[\p{L}\p{M}' \-]*$")]
    private static partial Regex NamePattern();
}
