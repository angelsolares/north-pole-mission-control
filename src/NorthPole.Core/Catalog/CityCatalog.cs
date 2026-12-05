namespace NorthPole.Core.Catalog;

public sealed record City(string Id, string Name, string CountryCode, double Latitude, double Longitude);

/// <summary>
/// A fixed list of world cities. Visitors pick from it instead of typing a place, so the
/// sleigh route always has real coordinates and no free text ever reaches the public floor.
/// </summary>
public static class CityCatalog
{
    public static IReadOnlyList<City> All { get; } =
    [
        // North America
        new("el-paso", "El Paso", "US", 31.76, -106.49),
        new("new-york", "New York", "US", 40.71, -74.01),
        new("los-angeles", "Los Angeles", "US", 34.05, -118.24),
        new("chicago", "Chicago", "US", 41.88, -87.63),
        new("houston", "Houston", "US", 29.76, -95.37),
        new("dallas", "Dallas", "US", 32.78, -96.80),
        new("austin", "Austin", "US", 30.27, -97.74),
        new("san-antonio", "San Antonio", "US", 29.42, -98.49),
        new("phoenix", "Phoenix", "US", 33.45, -112.07),
        new("denver", "Denver", "US", 39.74, -104.99),
        new("seattle", "Seattle", "US", 47.61, -122.33),
        new("san-francisco", "San Francisco", "US", 37.77, -122.42),
        new("san-diego", "San Diego", "US", 32.72, -117.16),
        new("miami", "Miami", "US", 25.76, -80.19),
        new("atlanta", "Atlanta", "US", 33.75, -84.39),
        new("boston", "Boston", "US", 42.36, -71.06),
        new("washington", "Washington, D.C.", "US", 38.91, -77.04),
        new("nashville", "Nashville", "US", 36.16, -86.78),
        new("minneapolis", "Minneapolis", "US", 44.98, -93.27),
        new("anchorage", "Anchorage", "US", 61.22, -149.90),
        new("honolulu", "Honolulu", "US", 21.31, -157.86),
        new("toronto", "Toronto", "CA", 43.65, -79.38),
        new("vancouver", "Vancouver", "CA", 49.28, -123.12),
        new("montreal", "Montreal", "CA", 45.50, -73.57),
        new("mexico-city", "Mexico City", "MX", 19.43, -99.13),
        new("guadalajara", "Guadalajara", "MX", 20.66, -103.35),
        new("monterrey", "Monterrey", "MX", 25.69, -100.32),
        new("ciudad-juarez", "Ciudad Juárez", "MX", 31.69, -106.42),
        new("chihuahua", "Chihuahua", "MX", 28.63, -106.07),
        new("tijuana", "Tijuana", "MX", 32.51, -117.04),
        new("cancun", "Cancún", "MX", 21.16, -86.85),
        new("merida", "Mérida", "MX", 20.97, -89.62),
        new("puebla", "Puebla", "MX", 19.04, -98.21),

        // Central America and the Caribbean
        new("guatemala-city", "Guatemala City", "GT", 14.63, -90.51),
        new("san-salvador", "San Salvador", "SV", 13.69, -89.22),
        new("tegucigalpa", "Tegucigalpa", "HN", 14.07, -87.19),
        new("managua", "Managua", "NI", 12.11, -86.24),
        new("san-jose-cr", "San José", "CR", 9.93, -84.08),
        new("panama-city", "Panama City", "PA", 8.98, -79.52),
        new("havana", "Havana", "CU", 23.11, -82.37),
        new("santo-domingo", "Santo Domingo", "DO", 18.49, -69.93),
        new("san-juan", "San Juan", "PR", 18.47, -66.11),

        // South America
        new("bogota", "Bogotá", "CO", 4.71, -74.07),
        new("medellin", "Medellín", "CO", 6.24, -75.58),
        new("caracas", "Caracas", "VE", 10.48, -66.90),
        new("quito", "Quito", "EC", -0.18, -78.47),
        new("lima", "Lima", "PE", -12.05, -77.04),
        new("la-paz", "La Paz", "BO", -16.49, -68.12),
        new("santiago", "Santiago", "CL", -33.45, -70.67),
        new("buenos-aires", "Buenos Aires", "AR", -34.60, -58.38),
        new("montevideo", "Montevideo", "UY", -34.90, -56.16),
        new("asuncion", "Asunción", "PY", -25.26, -57.58),
        new("sao-paulo", "São Paulo", "BR", -23.55, -46.63),
        new("rio-de-janeiro", "Rio de Janeiro", "BR", -22.91, -43.17),

        // Europe
        new("london", "London", "GB", 51.51, -0.13),
        new("dublin", "Dublin", "IE", 53.35, -6.26),
        new("edinburgh", "Edinburgh", "GB", 55.95, -3.19),
        new("paris", "Paris", "FR", 48.86, 2.35),
        new("madrid", "Madrid", "ES", 40.42, -3.70),
        new("barcelona", "Barcelona", "ES", 41.39, 2.17),
        new("lisbon", "Lisbon", "PT", 38.72, -9.14),
        new("rome", "Rome", "IT", 41.90, 12.50),
        new("milan", "Milan", "IT", 45.46, 9.19),
        new("berlin", "Berlin", "DE", 52.52, 13.40),
        new("munich", "Munich", "DE", 48.14, 11.58),
        new("amsterdam", "Amsterdam", "NL", 52.37, 4.90),
        new("brussels", "Brussels", "BE", 50.85, 4.35),
        new("zurich", "Zurich", "CH", 47.38, 8.54),
        new("vienna", "Vienna", "AT", 48.21, 16.37),
        new("prague", "Prague", "CZ", 50.08, 14.44),
        new("warsaw", "Warsaw", "PL", 52.23, 21.01),
        new("copenhagen", "Copenhagen", "DK", 55.68, 12.57),
        new("stockholm", "Stockholm", "SE", 59.33, 18.07),
        new("oslo", "Oslo", "NO", 59.91, 10.75),
        new("helsinki", "Helsinki", "FI", 60.17, 24.94),
        new("rovaniemi", "Rovaniemi", "FI", 66.50, 25.73),
        new("reykjavik", "Reykjavík", "IS", 64.15, -21.94),
        new("athens", "Athens", "GR", 37.98, 23.73),
        new("istanbul", "Istanbul", "TR", 41.01, 28.98),
        new("kyiv", "Kyiv", "UA", 50.45, 30.52),
        new("bucharest", "Bucharest", "RO", 44.43, 26.10),

        // Africa and the Middle East
        new("cairo", "Cairo", "EG", 30.04, 31.24),
        new("casablanca", "Casablanca", "MA", 33.57, -7.59),
        new("lagos", "Lagos", "NG", 6.52, 3.38),
        new("accra", "Accra", "GH", 5.60, -0.19),
        new("nairobi", "Nairobi", "KE", -1.29, 36.82),
        new("addis-ababa", "Addis Ababa", "ET", 9.03, 38.74),
        new("cape-town", "Cape Town", "ZA", -33.92, 18.42),
        new("johannesburg", "Johannesburg", "ZA", -26.20, 28.05),
        new("dubai", "Dubai", "AE", 25.20, 55.27),
        new("tel-aviv", "Tel Aviv", "IL", 32.09, 34.78),

        // Asia and Oceania
        new("mumbai", "Mumbai", "IN", 19.08, 72.88),
        new("delhi", "Delhi", "IN", 28.61, 77.21),
        new("bangalore", "Bengaluru", "IN", 12.97, 77.59),
        new("singapore", "Singapore", "SG", 1.35, 103.82),
        new("bangkok", "Bangkok", "TH", 13.76, 100.50),
        new("manila", "Manila", "PH", 14.60, 120.98),
        new("jakarta", "Jakarta", "ID", -6.21, 106.85),
        new("hong-kong", "Hong Kong", "HK", 22.32, 114.17),
        new("shanghai", "Shanghai", "CN", 31.23, 121.47),
        new("seoul", "Seoul", "KR", 37.57, 126.98),
        new("tokyo", "Tokyo", "JP", 35.68, 139.69),
        new("osaka", "Osaka", "JP", 34.69, 135.50),
        new("sydney", "Sydney", "AU", -33.87, 151.21),
        new("melbourne", "Melbourne", "AU", -37.81, 144.96),
        new("auckland", "Auckland", "NZ", -36.85, 174.76),
    ];

    private static readonly Dictionary<string, City> ById = All.ToDictionary(c => c.Id);

    public static City? Find(string id) => ById.GetValueOrDefault(id);
}
