using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Biometric;
using AndroidX.Core.Content;
using SecureWallet.Platforms.Android;
using SecureWallet.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Javax.Crypto;

namespace SecureWallet
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        private LinearLayout? _lockScreen;
        private Dialog? _lockDialog;
        private TextView? _message;
        private global::Android.Widget.Button? _unlock;
        private BiometricPrompt? _prompt;
        private bool _resumed;
        private bool _authenticating;
        private bool _successAwaitingResume;
        private bool _unlocked;
        private EncryptedCardVaultService? _vault;
        private Cipher? _authenticatedCipher;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            ExternalDocument.CleanupStale();
            Window?.SetFlags(WindowManagerFlags.Secure, WindowManagerFlags.Secure);
            _lockScreen = new LinearLayout(this) { Orientation = Orientation.Vertical, Clickable = true, Focusable = true };
            _lockScreen.SetGravity(GravityFlags.Center);
            _lockScreen.SetBackgroundColor(global::Android.Graphics.Color.Rgb(17, 24, 39));
            _lockScreen.SetPadding(48, 48, 48, 48);
            var title = new TextView(this) { Text = "SecureWallet is locked", TextSize = 24, Gravity = GravityFlags.Center };
            title.SetTextColor(global::Android.Graphics.Color.White);
            _message = new TextView(this) { Text = "Unlock with your device credentials or biometrics.", TextSize = 16, Gravity = GravityFlags.Center };
            _message.SetTextColor(global::Android.Graphics.Color.White);
            _unlock = new global::Android.Widget.Button(this) { Text = "Unlock" };
            _unlock.Click += (_, _) => Authenticate();
            _lockScreen.AddView(title);
            _lockScreen.AddView(_message);
            _lockScreen.AddView(_unlock);
            _lockDialog = new Dialog(this, global::Android.Resource.Style.ThemeMaterialNoActionBar);
            _lockDialog.SetCancelable(false);
            _lockDialog.SetContentView(_lockScreen);
            _prompt = new BiometricPrompt(this, ContextCompat.GetMainExecutor(this)!, new AuthenticationCallback(this));
        }

        protected override void OnResume()
        {
            base.OnResume();
            ExternalDocument.Resumed();
            _resumed = true;
            if (!_unlocked && _lockDialog is { IsShowing: false })
            {
                _lockDialog.Show();
                _lockDialog.Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);
                _lockDialog.Window?.SetFlags(WindowManagerFlags.Secure, WindowManagerFlags.Secure);
            }
            if (_successAwaitingResume) { _successAwaitingResume = false; Unlock(); }
            else if (!_unlocked && !_authenticating) Window?.DecorView?.Post(() => Authenticate());
        }

        protected override void OnStop()
        {
            ExternalDocument.Backgrounded();
            _resumed = false;
            _unlocked = false;
            _successAwaitingResume = false;
            VaultSession.SetUnlocked(false);
            _vault?.Lock();
            base.OnStop();
        }

        private void Authenticate()
        {
            if (!_resumed || _authenticating || _unlocked || _prompt == null) return;
            var keyguard = (KeyguardManager?)GetSystemService(KeyguardService);
            if (keyguard?.IsDeviceSecure != true)
            {
                if (_message != null) _message.Text = "Set a device PIN, pattern, or password to unlock the vault.";
                return;
            }
            try
            {
                var info = new BiometricPrompt.PromptInfo.Builder()!
                    .SetTitle("Unlock SecureWallet")!
                    .SetSubtitle("Authenticate to open your vault")!
                    .SetAllowedAuthenticators(BiometricManager.Authenticators.BiometricStrong | BiometricManager.Authenticators.DeviceCredential)!
                    .Build();
                _vault ??= (EncryptedCardVaultService)IPlatformApplication.Current!.Services.GetRequiredService<ICardVaultService>();
                var cipher = _vault.PrepareUnlock();
                _authenticating = true;
                if (_unlock != null) _unlock.Enabled = false;
                _prompt.Authenticate(info, new BiometricPrompt.CryptoObject(cipher));
            }
            catch (Exception)
            {
                _authenticating = false;
                if (_unlock != null) _unlock.Enabled = true;
                if (_message != null) _message.Text = "Authentication unavailable. Try again.";
            }
        }

        private void Unlock()
        {
            if (!_resumed) { _successAwaitingResume = true; return; }
            try
            {
                if (_vault == null || _authenticatedCipher == null) throw new InvalidOperationException("No authenticated vault operation.");
                _vault.CompleteUnlock(_authenticatedCipher);
                _authenticatedCipher.Dispose();
                _authenticatedCipher = null;
                _unlocked = true;
                VaultSession.SetUnlocked(true);
                _lockDialog?.Dismiss();
            }
            catch (Exception)
            {
                _authenticatedCipher?.Dispose();
                _authenticatedCipher = null;
                _vault?.Lock();
                if (_message != null) _message.Text = "Vault could not be unlocked. Existing data was preserved.";
            }
        }

        private sealed class AuthenticationCallback(MainActivity activity) : BiometricPrompt.AuthenticationCallback
        {
            public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult result)
            {
                base.OnAuthenticationSucceeded(result);
                activity._authenticating = false;
                if (activity._unlock != null) activity._unlock.Enabled = true;
                activity._authenticatedCipher = result.CryptoObject?.Cipher;
                activity.Unlock();
            }

            public override void OnAuthenticationError(int errorCode, Java.Lang.ICharSequence errString)
            {
                base.OnAuthenticationError(errorCode, errString);
                activity._authenticating = false;
                if (activity._unlock != null) activity._unlock.Enabled = true;
                if (activity._message != null) activity._message.Text = "Authentication canceled or unavailable. Tap Unlock to try again.";
            }
        }
    }
}
