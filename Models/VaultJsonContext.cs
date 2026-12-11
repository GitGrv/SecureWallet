using System.Text.Json.Serialization;

namespace SecureWallet.Models;

[JsonSerializable(typeof(VaultCard))]
[JsonSerializable(typeof(VaultDocument))]
internal partial class VaultJsonContext : JsonSerializerContext;
