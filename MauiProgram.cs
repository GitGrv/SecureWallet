using Microsoft.Extensions.Logging;
using SecureWallet.Interfaces;
using SecureWallet.Services;
using SecureWallet.ViewModels;
using SecureWallet.Views;

namespace SecureWallet;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(fonts =>
        {
            fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
        });
#if DEBUG
        builder.Logging.AddDebug();
#endif
#if ANDROID
        builder.Services.AddSingleton<SecureWallet.Platforms.Android.EncryptedCardVaultService>();
        builder.Services.AddSingleton<ICardVaultService>(sp => sp.GetRequiredService<SecureWallet.Platforms.Android.EncryptedCardVaultService>());
        builder.Services.AddSingleton<IDocumentVault>(sp => sp.GetRequiredService<SecureWallet.Platforms.Android.EncryptedCardVaultService>());
#elif IOS
        builder.Services.AddSingleton<ICardVaultService, DummyCardVaultService>();
        builder.Services.AddSingleton<IDocumentVault>(_ => new EncryptedDocumentStore(
            SecureWallet.Platforms.iOS.IosVaultSession.DirectoryPath,
            SecureWallet.Platforms.iOS.IosVaultSession.GetKey));
#else
        builder.Services.AddSingleton<ICardVaultService, DummyCardVaultService>();
        builder.Services.AddSingleton<IDocumentVault, UnavailableDocumentVault>();
#endif
        builder.Services.AddTransient<VaultViewModel>();
        builder.Services.AddTransient<DocumentsViewModel>();
        builder.Services.AddTransient<VaultPage>();
        builder.Services.AddTransient<SecurityPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddSingleton<AppShell>();
        return builder.Build();
    }
}
