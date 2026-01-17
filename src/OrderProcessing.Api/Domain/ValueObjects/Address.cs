namespace OrderProcessing.Domain.ValueObjects;

public sealed record Address
{
    public string Line1 { get; }
    public string? Line2 { get; }
    public string City { get; }
    public string PostCode { get; }
    public string Country { get; }

    private Address(string line1, string? line2, string city, string postCode, string country)
    {
        Line1 = line1;
        Line2 = line2;
        City = city;
        PostCode = postCode;
        Country = country;
    }

    public static Address Create(string line1, string? line2, string city, string postCode, string country)
    {
        if (string.IsNullOrWhiteSpace(line1))
            throw new ArgumentException("Address line 1 is required", nameof(line1));
        if (string.IsNullOrWhiteSpace(city))
            throw new ArgumentException("City is required", nameof(city));
        if (string.IsNullOrWhiteSpace(postCode))
            throw new ArgumentException("PostCode is required", nameof(postCode));
        if (string.IsNullOrWhiteSpace(country))
            throw new ArgumentException("Country is required", nameof(country));

        return new Address(line1.Trim(), line2?.Trim(), city.Trim(), postCode.Trim().ToUpperInvariant(), country.Trim());
    }

    public override string ToString() => 
        string.IsNullOrEmpty(Line2) 
            ? $"{Line1}, {City}, {PostCode}, {Country}"
            : $"{Line1}, {Line2}, {City}, {PostCode}, {Country}";
}
