using System.Globalization;
using System.Text;

namespace NorthPole.Core.Catalog;

public sealed record ToyCategory(string Key, string Label, string Emoji);

/// <summary>
/// Turns a free-text wish ("una bici roja", "a LEGO castle") into a toy category.
/// Keyword matching in English and Spanish, accent-insensitive, on whole words.
/// </summary>
public static class ToyCatalog
{
    public static readonly ToyCategory Surprise = new("surprise", "Surprise gift", "🎁");

    private static readonly (ToyCategory Category, string[] Keywords)[] Rules =
    [
        (new("bike", "Bicycle", "🚲"), ["bike", "bicycle", "bici", "bicicleta", "scooter", "patineta", "skateboard"]),
        (new("blocks", "Building blocks", "🧱"), ["lego", "legos", "blocks", "bloques", "castle", "castillo"]),
        (new("doll", "Doll", "🪆"), ["doll", "dolls", "muneca", "munecas", "barbie"]),
        (new("plush", "Plush toy", "🧸"), ["teddy", "plush", "peluche", "bear", "oso", "stuffed"]),
        (new("game", "Video game", "🎮"), ["videogame", "videojuego", "console", "consola", "game", "games", "juego", "nintendo", "playstation", "xbox"]),
        (new("ball", "Ball", "⚽"), ["ball", "pelota", "balon", "soccer", "futbol", "football", "basketball", "baseball"]),
        (new("book", "Book", "📚"), ["book", "books", "libro", "libros", "comic", "comics", "story", "cuento"]),
        (new("art", "Art set", "🎨"), ["paint", "paints", "pinturas", "crayons", "crayolas", "colores", "markers", "drawing", "dibujo", "art", "arte"]),
        (new("music", "Instrument", "🎸"), ["guitar", "guitarra", "piano", "drum", "drums", "bateria", "violin", "ukulele", "music", "musica"]),
        (new("science", "Science kit", "🔭"), ["telescope", "telescopio", "microscope", "microscopio", "science", "ciencia", "chemistry", "experiment", "experimentos"]),
        (new("train", "Toy train", "🚂"), ["train", "tren", "trains", "trenes", "railway"]),
        (new("car", "Toy car", "🚗"), ["car", "cars", "carro", "carros", "coche", "coches", "carrito", "truck", "camion", "hotwheels"]),
        (new("robot", "Robot", "🤖"), ["robot", "robots", "drone", "dron"]),
        (new("dino", "Dinosaur", "🦖"), ["dinosaur", "dinosaurs", "dinosaurio", "dinosaurios", "dino", "trex"]),
        (new("puzzle", "Puzzle", "🧩"), ["puzzle", "puzzles", "rompecabezas", "jigsaw"]),
        (new("kitchen", "Play kitchen", "🍳"), ["kitchen", "cocina", "cocinita", "chef"]),
    ];

    public static IReadOnlyList<ToyCategory> All { get; } =
        [.. Rules.Select(r => r.Category), Surprise];

    public static ToyCategory Find(string key) =>
        All.FirstOrDefault(c => c.Key == key) ?? Surprise;

    public static ToyCategory Classify(string wish)
    {
        ArgumentNullException.ThrowIfNull(wish);

        var words = Normalize(wish)
            .Split((char[])[' ', ',', '.', '!', '?', ';', ':', '-', '/', '\'', '"', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet();

        foreach (var (category, keywords) in Rules)
        {
            if (keywords.Any(words.Contains))
            {
                return category;
            }
        }

        return Surprise;
    }

    /// <summary>Lower-case and strip accents, so "Muñeca" and "BALÓN" match "muneca" and "balon".</summary>
    private static string Normalize(string text)
    {
        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
