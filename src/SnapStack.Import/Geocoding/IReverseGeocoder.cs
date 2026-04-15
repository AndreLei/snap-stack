namespace SnapStack.Import.Geocoding;

public interface IReverseGeocoder
{
    (string City, string CountryCode)? Lookup(double latitude, double longitude);
}
