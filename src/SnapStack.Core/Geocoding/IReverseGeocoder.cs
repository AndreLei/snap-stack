namespace SnapStack.Core.Geocoding;

public interface IReverseGeocoder
{
    (string City, string CountryCode)? Lookup(double latitude, double longitude);
}
