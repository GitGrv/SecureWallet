namespace SecureWallet.Models;

public sealed class VaultDocument
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string ContentType { get; init; } = "image/jpeg";
    public string OriginalFileName { get; init; } = string.Empty;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsImage => ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsPdf => ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase);
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    [System.Text.Json.Serialization.JsonIgnore]
    public string DateLabel => CreatedAt.ToLocalTime().ToString("dd MMM yyyy  ·  h:mm tt");

    [System.Text.Json.Serialization.JsonIgnore]
    public byte[]? Thumbnail { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasThumbnail => Thumbnail is { Length: > 0 };

    [System.Text.Json.Serialization.JsonIgnore]
    public ImageSource? ThumbnailSource => Thumbnail is { Length: > 0 } bytes
        ? ImageSource.FromStream(() => new MemoryStream(bytes, writable: false))
        : null;

    public void ClearThumbnail()
    {
        if (Thumbnail != null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(Thumbnail);
        Thumbnail = null;
    }
}
