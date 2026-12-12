global using Microsoft.Maui.Controls;
using System.Security.Cryptography;
using System.Text;
using SecureWallet.Models;
using SecureWallet.Services;

var folder = Path.Combine(Path.GetTempPath(), "securewallet-test-" + Guid.NewGuid().ToString("N"));
var key = RandomNumberGenerator.GetBytes(32);
var locked = false;
var store = new EncryptedDocumentStore(folder, () => locked ? throw new InvalidOperationException("Locked") : key.ToArray());
try
{
    var doc = new VaultDocument { Name = "PRIVATE-TEST-NAME.pdf", OriginalFileName = "PRIVATE-TEST-NAME.pdf", ContentType = "application/pdf" };
    var bytes = Encoding.UTF8.GetBytes("PRIVATE-TEST-CONTENT");
    await store.SaveAsync(doc, bytes);
    var disk = File.ReadAllBytes(Path.Combine(folder, doc.Id + ".swd"));
    if (Encoding.UTF8.GetString(disk).Contains("PRIVATE-TEST")) throw new Exception("Plaintext leaked");
    if (!(await store.GetImageAsync(doc.Id)).SequenceEqual(bytes)) throw new Exception("Round trip failed");
    await store.RenameAsync(doc, "Renamed.pdf");
    if ((await store.GetDocumentsAsync()).Single().Name != "Renamed.pdf") throw new Exception("Rename failed");
    var second = new VaultDocument { Name = "To delete.txt", ContentType = "text/plain" };
    await store.SaveAsync(second, bytes);
    await store.DeleteAsync(second.Id);
    if ((await store.GetDocumentsAsync()).Count != 1) throw new Exception("Delete failed");
    locked = true;
    try { await store.GetImageAsync(doc.Id); throw new Exception("Locked read succeeded"); } catch (InvalidOperationException) { }
    locked = false;
    disk = File.ReadAllBytes(Path.Combine(folder, doc.Id + ".swd")); disk[^1] ^= 1; File.WriteAllBytes(Path.Combine(folder, doc.Id + ".swd"), disk);
    try { await store.GetImageAsync(doc.Id); throw new Exception("Tampering accepted"); } catch (CryptographicException) { }
    Console.WriteLine("PASS: round trip, encrypted bytes, rename, delete, lock, tamper rejection");
}
finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); CryptographicOperations.ZeroMemory(key); }
namespace Microsoft.Maui.Controls { public class ImageSource { public static ImageSource FromStream(Func<Stream> f) => new(); } }
namespace SecureWallet.Models { [System.Text.Json.Serialization.JsonSerializable(typeof(VaultDocument))] internal partial class VaultJsonContext : System.Text.Json.Serialization.JsonSerializerContext; }
