namespace SecureWallet;

public partial class App : Application
{
    private readonly AppShell _appShell;
    public App(AppShell appShell)
    {
        InitializeComponent();
        _appShell = appShell;
    }
    protected override Window CreateWindow(IActivationState? activationState)
    {
#if IOS
        SecureWallet.Platforms.iOS.PrivacyShield.Install();
        SecureWallet.Platforms.iOS.ExternalDocument.CleanupStale();
        var unlock = new ContentPage { BackgroundColor = Color.FromArgb("#111827") };
        var button = new Button { Text = "Unlock", HorizontalOptions = LayoutOptions.Fill };
        var message = new Label { Text = "Unlock with Face ID or your device passcode.", TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center };
        unlock.Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Padding = 32,
            Spacing = 18,
            Children = { new Label { Text = "SecureWallet is locked", FontSize = 24, TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center }, message, button }
        };
        var window = new Window(unlock);
        button.Clicked += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await SecureWallet.Platforms.iOS.IosVaultSession.UnlockAsync();
                if (SecureWallet.Platforms.iOS.IosVaultSession.IsUnlocked) window.Page = _appShell;
            }
            catch (Exception) { message.Text = "Could not unlock the vault. Check your device passcode and try again."; }
            finally { button.IsEnabled = true; }
        };
        window.Stopped += (_, _) =>
        {
            SecureWallet.Platforms.iOS.IosVaultSession.Lock();
            message.Text = "Unlock with Face ID or your device passcode.";
            window.Page = unlock;
        };
        return window;
#else
        return new Window(_appShell);
#endif
    }
}
