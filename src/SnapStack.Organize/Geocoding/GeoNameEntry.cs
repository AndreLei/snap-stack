namespace SnapStack.Organize.Geocoding;

public readonly record struct GeoNameEntry(
    string City,
    string CountryCode,
    double Latitude,
    double Longitude);
