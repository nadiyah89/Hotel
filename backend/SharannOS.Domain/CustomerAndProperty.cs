using System.Text.RegularExpressions;

namespace SharannOS.Domain;

public enum CustomerStatus { Active, Suspended, Closed }

public sealed class Customer
{
    public Guid Id { get; }
    public string FirebaseUid { get; }
    public string PhoneNumber { get; private set; }
    public string DisplayName { get; private set; }
    public CustomerStatus Status { get; private set; } = CustomerStatus.Active;

    public Customer(Guid id, string firebaseUid, string phoneNumber, string displayName)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(firebaseUid)) throw new ArgumentException("Customer ID and Firebase UID are required.");
        Id = id;
        FirebaseUid = firebaseUid.Trim();
        PhoneNumber = ValidPhone(phoneNumber);
        DisplayName = displayName?.Trim() ?? "";
    }

    public void UpdateDisplayName(string displayName)
    {
        if (Status != CustomerStatus.Active) throw new InvalidOperationException("Customer account is not active.");
        DisplayName = displayName?.Trim() ?? "";
    }

    public void UpdateVerifiedPhoneNumber(string verifiedPhoneNumber) => PhoneNumber = ValidPhone(verifiedPhoneNumber);

    public void SetStatus(CustomerStatus status) => Status = Enum.IsDefined(status) ? status : throw new ArgumentException("Invalid customer status.");

    private static string ValidPhone(string value)
    {
        var phone = value?.Trim() ?? "";
        return Regex.IsMatch(phone, @"^\+[1-9]\d{6,14}$") ? phone :
            throw new ArgumentException("Phone number must use E.164 format.");
    }
}

public sealed record PropertyDetails
{
    public Guid PropertyId { get; }
    public string Description { get; }
    public string Address { get; }
    public string City { get; }
    public string CountryCode { get; }
    public string TimeZoneId { get; }

    public PropertyDetails(Guid propertyId, string description, string address, string city, string countryCode, string timeZoneId)
    {
        if (propertyId == Guid.Empty || string.IsNullOrWhiteSpace(address) || string.IsNullOrWhiteSpace(city) ||
            countryCode?.Length != 2 || !countryCode.All(char.IsLetter) ||
            string.IsNullOrWhiteSpace(timeZoneId)) throw new ArgumentException("Valid property details are required.");
        PropertyId = propertyId;
        Description = description?.Trim() ?? "";
        Address = address.Trim();
        City = city.Trim();
        CountryCode = countryCode.ToUpperInvariant();
        TimeZoneId = timeZoneId.Trim();
    }
}

public sealed record PropertyFacility
{
    public Guid Id { get; }
    public Guid PropertyId { get; }
    public string Code { get; }
    public string Name { get; }

    public PropertyFacility(Guid id, Guid propertyId, string code, string name)
    {
        if (id == Guid.Empty || propertyId == Guid.Empty || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Valid facility fields are required.");
        Id = id; PropertyId = propertyId; Code = code.Trim(); Name = name.Trim();
    }
}

public enum PropertyMediaKind { Image, Video }

public sealed record PropertyMedia
{
    public Guid Id { get; }
    public Guid PropertyId { get; }
    public PropertyMediaKind Kind { get; }
    public string Uri { get; }
    public string AltText { get; }
    public int SortOrder { get; }

    public PropertyMedia(Guid id, Guid propertyId, PropertyMediaKind kind, string uri, string altText, int sortOrder)
    {
        if (id == Guid.Empty || propertyId == Guid.Empty || !Enum.IsDefined(kind) ||
            !System.Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || parsed.Scheme != System.Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(altText) || sortOrder < 0) throw new ArgumentException("Valid HTTPS media metadata is required.");
        Id = id; PropertyId = propertyId; Kind = kind; Uri = uri; AltText = altText.Trim(); SortOrder = sortOrder;
    }
}

public enum PropertyPolicyKind { CheckIn, CheckOut, Cancellation, HouseRules }

public sealed record PropertyPolicy
{
    public Guid Id { get; }
    public Guid PropertyId { get; }
    public PropertyPolicyKind Kind { get; }
    public string Text { get; }
    public DateOnly EffectiveFrom { get; }

    public PropertyPolicy(Guid id, Guid propertyId, PropertyPolicyKind kind, string text, DateOnly effectiveFrom)
    {
        if (id == Guid.Empty || propertyId == Guid.Empty || !Enum.IsDefined(kind) ||
            string.IsNullOrWhiteSpace(text) || effectiveFrom == default) throw new ArgumentException("Valid policy fields are required.");
        Id = id; PropertyId = propertyId; Kind = kind; Text = text.Trim(); EffectiveFrom = effectiveFrom;
    }
}
