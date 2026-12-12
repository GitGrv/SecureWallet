using CoreGraphics;
using Foundation;
using UIKit;

namespace SecureWallet.Platforms.iOS;

internal static class PrivacyShield
{
    private const int ShieldTag = 7194268;
    private static NSObject? _willDeactivate;
    private static NSObject? _didActivate;

    public static void Install()
    {
        if (_willDeactivate != null) return;
        _willDeactivate = UIScene.Notifications.ObserveWillDeactivate((_, args) =>
        {
            if (args.Notification.Object is not UIWindowScene scene) return;
            foreach (var window in scene.Windows)
            {
                if (window.ViewWithTag(ShieldTag) != null) continue;
                var cover = new UIView(window.Bounds)
                {
                    Tag = ShieldTag,
                    BackgroundColor = UIColor.FromRGB(17, 24, 39),
                    AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight
                };
                window.AddSubview(cover);
            }
        });
        _didActivate = UIScene.Notifications.ObserveDidActivate((_, args) =>
        {
            if (args.Notification.Object is not UIWindowScene scene) return;
            foreach (var window in scene.Windows) window.ViewWithTag(ShieldTag)?.RemoveFromSuperview();
        });
    }
}
