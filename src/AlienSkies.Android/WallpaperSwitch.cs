using Android.App;
using Android.Content;
using Android.Content.PM;

namespace AlienSkies.Droid;

/// <summary>
/// Knows whether Alien Skies is the wallpaper, remembers which live wallpaper it replaced, and takes it off again.
/// </summary>
/// <remarks>
/// Android won't let an ordinary app read or save the picture somebody had as wallpaper (Android 13+ hands back the
/// phone's default or refuses), so only another live wallpaper can be remembered, by its component name. Android 13
/// itself hides even that. An app can't switch to someone else's live wallpaper either: it can only open the system's
/// page for it, where the user taps "Set wallpaper".
/// </remarks>
internal static class WallpaperSwitch
{
    private const string PrefsName = "wallpaper";
    private const string PreviousKey = "previous_live_wallpaper";

    /// <summary>
    /// Notes the live wallpaper in use, or that there is none, while Alien Skies isn't it. Call whenever the settings
    /// screen shows and just before opening the system's page to set Alien Skies.
    /// </summary>
    public static void RememberCurrent(Context context)
    {
        if (IsOn(context)) return;
        var current = HomeWallpaper(context);
        using var edit = context.GetSharedPreferences(PrefsName, FileCreationMode.Private)!.Edit()!;
        if (current is null) edit.Remove(PreviousKey);
        else edit.PutString(PreviousKey, current.FlattenToString());
        edit.Apply();
    }

    /// <summary>The live wallpaper Alien Skies replaced, with its name, or null if there was none, it is unknown, or it has been uninstalled.</summary>
    public static (ComponentName Component, string Label)? Previous(Context context)
    {
        var saved = context.GetSharedPreferences(PrefsName, FileCreationMode.Private)!.GetString(PreviousKey, null);
        if (saved is null || ComponentName.UnflattenFromString(saved) is not { } component) return null;
        try
        {
            var packages = context.PackageManager!;
#pragma warning disable CA1422 // the replacement overload needs Android 13
            var service = packages.GetServiceInfo(component, default(PackageInfoFlags));
#pragma warning restore CA1422
            return (component, service.LoadLabel(packages)?.ToString() ?? component.PackageName);
        }
        catch (PackageManager.NameNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Whether Alien Skies is the wallpaper on the home screen, the lock screen or both.</summary>
    public static bool IsOn(Context context) =>
        // A running engine is the only sign on Android 13, which doesn't tell apps what the wallpaper is.
        SkyEngine.IsWallpaperRunning || IsOurs(context, HomeWallpaper(context)) || IsOurs(context, LockWallpaper(context));

    /// <summary>
    /// Puts the phone's default wallpaper back wherever Alien Skies is showing. A separate lock-screen wallpaper is
    /// left alone. Returns false if the phone doesn't allow it (a managed phone, say).
    /// </summary>
    public static bool ResetToDefault(Context context)
    {
        var manager = WallpaperManager.GetInstance(context)!;
        if (!manager.IsWallpaperSupported || !manager.IsSetWallpaperAllowed) return false;

        bool onLock = IsOurs(context, LockWallpaper(context));
        bool onHome = IsOurs(context, HomeWallpaper(context)) || !onLock;
        // A negative id means the lock screen has no wallpaper of its own and shows the home screen's.
        bool lockFollowsHome = manager.GetWallpaperId(WallpaperManagerFlags.Lock) < 0;

        var which = !onHome ? WallpaperManagerFlags.Lock
            : onLock || lockFollowsHome ? WallpaperManagerFlags.System | WallpaperManagerFlags.Lock
            : WallpaperManagerFlags.System;
        try
        {
            manager.Clear(which);
            return true;
        }
        catch (Java.IO.IOException)
        {
            return false;
        }
    }

    private static bool IsOurs(Context context, ComponentName? wallpaper) => wallpaper?.PackageName == context.PackageName;

    /// <summary>The home screen's live wallpaper; null for a picture, and always null on Android 13.</summary>
    private static ComponentName? HomeWallpaper(Context context) =>
        WallpaperManager.GetInstance(context)!.WallpaperInfo?.Component;

    /// <summary>The lock screen's own live wallpaper, which only exists since Android 14.</summary>
    private static ComponentName? LockWallpaper(Context context) =>
        OperatingSystem.IsAndroidVersionAtLeast(34)
            ? WallpaperManager.GetInstance(context)!.GetWallpaperInfo(WallpaperManagerFlags.Lock)?.Component
            : null;
}
